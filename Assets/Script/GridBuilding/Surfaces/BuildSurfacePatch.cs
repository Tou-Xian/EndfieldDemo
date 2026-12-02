using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Serialization;
using Debug = UnityEngine.Debug;

namespace Endfield.GridBuilding
{
    public enum SurfaceSourceType
    {
        Terrain,
        MeshCollider,
    }
    
    [DisallowMultipleComponent]
    public sealed class BuildSurfacePatch : MonoBehaviour
    {
        [SerializeField, HideInInspector] private string patchID;
        [SerializeField] private int priority;
        [SerializeField] private BuildSurfaceDomain domain;
        [SerializeField] private SurfaceSourceType surfaceType;
        
        [SerializeField] private Terrain targetTerrain;
        [SerializeField] private MeshCollider targetMeshCollider;
        
        [SerializeField] private GridCoordinateBounds patchBounds = new GridCoordinateBounds(new GridCoordinate(0, 0), 1, 1);
        
        [SerializeField] private bool generateOnStart = true;
        
        public string PatchID => patchID;
        public int Priority => priority;
        public int RunTimeOwnerID => GetInstanceID();
        public BuildSurfaceDomain Domain => domain;
        public SurfaceSourceType SurfaceType => surfaceType;
        public GridCoordinateBounds PatchBounds => patchBounds;
        
        private SurfaceGrid generatedGrid;
        private GridCoordinateBounds generatedBounds;
        public bool IsGenerated => generatedGrid != null && domain != null && ReferenceEquals(generatedGrid, domain.Grid);

        public Collider SourceCollider
        {
            get
            {
                switch(surfaceType)
                {   
                    case SurfaceSourceType.Terrain:
                        return targetTerrain != null ? targetTerrain.GetComponent<TerrainCollider>() : null;

                    case SurfaceSourceType.MeshCollider:
                        return targetMeshCollider;

                    default:
                        return null;
                }
            }
        }
        private BuildSurfaceRegistry registeredRegistry;
        private Collider registeredCollider;

        private void OnEnable()
        {
            if (domain == null || domain.Registry == null)
            {
                return;
            }

            BuildSurfaceRegistry targetRegistry = domain.Registry;
            Collider sourceCollider = SourceCollider;

            if (targetRegistry.RegisterPatch(this))
            {
                registeredRegistry = targetRegistry;
                registeredCollider = sourceCollider;
            }
        }
        
        private void Start()
        {
            if (generateOnStart)
            {
                RebuildPatch();
            }
        }
        
        private void OnDisable()
        {
            if (registeredRegistry != null)
            {
                registeredRegistry.UnregisterPatch(
                    this,
                    registeredCollider);
            }

            registeredRegistry = null;
            registeredCollider = null;
        }

        public void RebuildPatch()
        {
            if (domain == null)
            {
                Debug.LogError($"Surface patch '{name}' has no domain.", this);
                return;
            }

            if (!domain.HasGrid)
            {
                Debug.LogError($"Domain '{domain.name}' has not initialized its grid.", this);
                return;
            }

            if (!patchBounds.IsValid)
            {
                Debug.LogError($"Surface patch '{name}' has invalid bounds.", this);
                return;
            }

            if (!domain.Bounds.Contains(patchBounds) || !patchBounds.IsValid)
            {
                Debug.LogError($"Surface patch '{name}' is outside domain bounds.", this);
                return;
            }
            
            IBuildSurfaceSampler sampler = CreateSampler();

            if (sampler == null)
            {
                Debug.LogError($"Surface patch '{name}' has no valid sampler.", this);
                return;
            }
            
            ClearGeneratedCells();
            
            SurfaceGrid targetGrid = domain.Grid;
            SurfaceGridGenerator generator = new SurfaceGridGenerator(sampler);
            int generateCount = generator.GenerateInto(targetGrid, patchBounds, RunTimeOwnerID, priority);

            if (generateCount <= 0)
            {
                return;
            }
            
            generatedGrid = targetGrid;
            generatedBounds = patchBounds;
        }
        
        public void ClearGeneratedCells()
        {
            if (generatedGrid == null)
            {
                return;
            }

            if (generatedGrid.Bounds.Contains(generatedBounds))
            {
                generatedGrid.RemoveCellsOwnedBy(
                    RunTimeOwnerID,
                    generatedBounds);
            }

            generatedGrid = null;
            generatedBounds = default;
        }

        private IBuildSurfaceSampler CreateSampler()
        {
            switch (surfaceType)
            {
                case SurfaceSourceType.Terrain:
                    return targetTerrain == null ? null : new TerrainSurfaceSampler(targetTerrain);

                case SurfaceSourceType.MeshCollider:
                    return targetMeshCollider == null ? null : new MeshSurfaceSampler(targetMeshCollider);

                default:
                    return null;
            }
        }

        private void EnsurePatchID()
        {
            if (string.IsNullOrWhiteSpace(patchID))
            {
                patchID = Guid.NewGuid().ToString("N");
            }
        }
        
        #if UNITY_EDITOR
        private void OnValidate()
        {
            EnsurePatchID();

            if (targetTerrain != null)
            {
                surfaceType = SurfaceSourceType.Terrain;
            }
            else if (targetMeshCollider != null)
            {
                surfaceType = SurfaceSourceType.MeshCollider;
            }
        }

        private void Reset()
        {
            targetTerrain = GetComponent<Terrain>();
            targetMeshCollider = GetComponent<MeshCollider>();

            if (targetTerrain != null)
            {
                surfaceType = SurfaceSourceType.Terrain;
            }
            else if (targetMeshCollider != null)
            {
                surfaceType = SurfaceSourceType.MeshCollider;
            }

            EnsurePatchID();
        }
        #endif
    }
}
