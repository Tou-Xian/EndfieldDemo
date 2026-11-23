using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endfield.GridBuilding
{
    [DisallowMultipleComponent]
    public sealed class BuildSurfaceRegistry : MonoBehaviour
    {
        private readonly Dictionary<string, BuildSurfaceDomain> domains = new Dictionary<string, BuildSurfaceDomain>(StringComparer.Ordinal);
        private readonly Dictionary<Collider, List<BuildSurfacePatch>> patchesByCollider = new Dictionary<Collider, List<BuildSurfacePatch>>();
        
        public int DomainCount => domains.Count;
        
        public IEnumerable<BuildSurfaceDomain> Domains => domains.Values;

        public bool Register(BuildSurfaceDomain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            string domainID = domain.DomainID;

            if (string.IsNullOrWhiteSpace(domainID))
            {
                Debug.LogError($"Build surface domain '{domain.name}' " + "does not have a valid DomainID.", domain);
                return false;
            }

            if (domains.TryGetValue(domainID, out BuildSurfaceDomain registeredDomain))
            {
                if (registeredDomain == domain)
                {
                    return true;
                }

                if (registeredDomain == null)
                {
                    domains[domainID] = domain;
                    return true;
                }
                
                Debug.LogError($"Duplicate build surface DomainID '{domainID}'. " +
                               $"Domains '{registeredDomain.name}' and " +
                               $"'{domain.name}' use the same ID.", domain);

                return false;
            }
            
            domains.Add(domainID, domain);
            return true;
        }

        public bool Unregister(BuildSurfaceDomain domain)
        {
            if (domain == null || string.IsNullOrWhiteSpace(domain.DomainID))
            {
                return false;
            }

            if (!domains.TryGetValue(domain.DomainID, out BuildSurfaceDomain registeredDomain))
            {
                return false;
            }
            
            // 防止具有重复 ID 的对象移除另一个 Domain。
            if (registeredDomain != domain)
            {
                return false;
            }

            return domains.Remove(domain.DomainID);
        }

        public bool RegisterPatch(BuildSurfacePatch patch)
        {
            if (patch == null)
            {
                throw new ArgumentNullException(nameof(patch));
            }

            if (patch.Domain == null || patch.Domain.Registry != this)
            {
                Debug.LogError($"Surface patch '{patch.name}' does not belong " + "to a domain managed by this registry.", patch);
                return false;
            }
            
            Collider sourceCollider = patch.SourceCollider;

            if (sourceCollider == null)
            {
                Debug.LogError($"Surface patch '{patch.name}' has no source collider.", patch);
                return false;
            }

            if (!patchesByCollider.TryGetValue(sourceCollider, out List<BuildSurfacePatch> patches))
            {
                patches = new List<BuildSurfacePatch>();
                patchesByCollider.Add(sourceCollider, patches);
            }

            if (!patches.Contains(patch))
            {
                patches.Add(patch);
            }
            
            return true;
        }

        public bool UnregisterPatch(BuildSurfacePatch patch, Collider registeredCollider)
        {
            if (ReferenceEquals(patch, null) || ReferenceEquals(registeredCollider, null))
            {
                return false;
            }

            if (!patchesByCollider.TryGetValue(registeredCollider, out List<BuildSurfacePatch> patches))
            {
                return false;
            }
            
            bool removed = patches.Remove(patch);

            if (patches.Count == 0)
            {
                patchesByCollider.Remove(registeredCollider);
            }
            
            return removed;
        }

        /// <summary>
        /// 根据单元的 owner 查询当前提供网格数据的 Patch。
        /// </summary>
        public bool TryGetCellPatch(
            BuildSurfaceDomain domain,
            GridCoordinate coordinate,
            out BuildSurfacePatch cellPatch)
        {
            cellPatch = null;

            if (domain == null || !domain.isActiveAndEnabled || !domain.HasGrid ||
                !TryGetDomain(domain.DomainID, out BuildSurfaceDomain registeredDomain) ||
                registeredDomain != domain || !domain.Grid.Contains(coordinate))
            {
                return false;
            }

            SurfaceGrid grid = domain.Grid;
            GridChunkCoordinate chunkCoordinate =
                GridChunkCoordinate.FromCell(coordinate, grid.ChunkSize);

            if (!grid.TryGetChunk(chunkCoordinate, out SurfaceGridChunk chunk) ||
                !chunk.TryGetOwner(
                    chunkCoordinate.ToLocalCoordinate(coordinate, grid.ChunkSize),
                    out int ownerID,
                    out _))
            {
                return false;
            }

            foreach (List<BuildSurfacePatch> patches in patchesByCollider.Values)
            {
                foreach (BuildSurfacePatch patch in patches)
                {
                    if (patch != null && patch.isActiveAndEnabled && patch.IsGenerated &&
                        patch.Domain == domain && patch.RunTimeOwnerID == ownerID)
                    {
                        cellPatch = patch;
                        return true;
                    }
                }
            }

            return false;
        }

        public bool TryResolveHit(RaycastHit hit, out BuildSurfaceHit surfaceHit)
        {
            surfaceHit = default;

            if (hit.collider == null || !patchesByCollider.TryGetValue(hit.collider, out List<BuildSurfacePatch> patches))
            {
                return false;
            }
            
            bool founded = false;
            BuildSurfaceHit candidate = default;

            foreach (BuildSurfacePatch patch in patches)
            {
                if (patch == null || !patch.isActiveAndEnabled || !patch.IsGenerated || patch.SourceCollider != hit.collider)
                {
                    continue;
                }
                
                BuildSurfaceDomain domain = patch.Domain;

                if (domain == null || !domain.isActiveAndEnabled ||
                    !TryGetDomain(domain.DomainID, out BuildSurfaceDomain registeredDomain) ||
                    domain != registeredDomain)
                {
                    continue;
                }
                
                SurfaceGrid grid = domain.Grid;

                if (!GridHelper.TryWorldToCoordinate(grid, hit.point, out GridCoordinate coordinate))
                {
                    continue;
                }
                
                GridChunkCoordinate chunkCoordinate = GridChunkCoordinate.FromCell(coordinate, grid.ChunkSize);

                if (!grid.TryGetChunk(chunkCoordinate, out SurfaceGridChunk chunk))
                {
                    continue;
                }

                GridCoordinate localCoordinate = chunkCoordinate.ToLocalCoordinate(coordinate, grid.ChunkSize);
                
                // 确认单元确实由当前命中的 Patch 提供。
                if (!chunk.TryGetOwner(localCoordinate, out int ownerID, out _) 
                    || ownerID != patch.RunTimeOwnerID || !chunk.TryGetCell(localCoordinate, out SurfaceCell cell))
                {
                    continue;
                }
                
                // 同一个物理位置若匹配多个 Domain，返回失败，
                // 避免根据注册顺序任意选择。
                if (founded)
                {
                    return false;
                }

                candidate = new BuildSurfaceHit(domain, patch, coordinate, cell, hit);

                founded = true;
            }
            
            surfaceHit = candidate;
            return founded;
        }
        
        
        public bool TryGetDomain(string domainID, out BuildSurfaceDomain domain)
        {
            domain = null;

            if (string.IsNullOrWhiteSpace(domainID))
            {
                return false;
            }

            if (!domains.TryGetValue(domainID, out domain))
            {
                return false;
            }

            if (domain != null)
            {
                return true;
            }

            domains.Remove(domainID);
            return false;
        }
        
        public bool TryGetCell(string domainID, GridCoordinate coordinate, out SurfaceCell cell)
        {
            cell = default;
            return TryGetDomain(domainID, out BuildSurfaceDomain domain) && domain.TryGetCell(coordinate, out cell);
        }

        public bool TryGetCell(string domainID, Vector3 worldPosition, out SurfaceCell cell)
        {
            cell = default;
            return TryGetDomain(domainID, out BuildSurfaceDomain domain) && domain.TryGetCell(worldPosition, out cell);
        }

        /// <summary>
        /// 获取世界位置投影后覆盖该位置的所有 Domain。
        /// 该结果可能包含地面、平台和屋顶等多个候选项。
        /// </summary>
        public int GetDomainCandidates(Vector3 worldPosition, List<BuildSurfaceDomain> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();

            foreach (BuildSurfaceDomain domain in domains.Values)
            {
                if (domain == null || !domain.HasGrid)
                {
                    continue;
                }

                if (GridHelper.TryWorldToCoordinate(domain.Grid, worldPosition, out _))
                {
                    results.Add(domain);
                }
            }

            return results.Count;
        }
    }
}
