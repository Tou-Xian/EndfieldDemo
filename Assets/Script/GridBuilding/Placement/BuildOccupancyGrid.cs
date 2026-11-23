using System;
using System.Collections.Generic;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// Domain内的建筑占用数据
    /// </summary>
    public sealed class BuildOccupancyGrid : IBuildOccupancyProvider
    {
        private readonly BuildSurfaceDomain domain;
        
        private readonly Dictionary<GridCoordinate, int> owners =  new Dictionary<GridCoordinate, int>();
        private readonly Dictionary<int, IReadOnlyList<GridCoordinate>> coordinatesByInstance  =  new Dictionary<int, IReadOnlyList<GridCoordinate>>();
        
        public BuildSurfaceDomain Domain => domain;
        public int OccupiedCellCount => owners.Count;
        public int BuildingCount => coordinatesByInstance.Count;

        public BuildOccupancyGrid(BuildSurfaceDomain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            this.domain = domain;
        }

        public bool IsOccupied(GridCoordinate coordinate)
        {
            return owners.ContainsKey(coordinate);
        }

        public bool IsOccupied(BuildSurfaceDomain queryDomain, GridCoordinate coordinate)
        {
            if (queryDomain != domain)
            {
                throw new ArgumentException("The occupancy grid belongs to another domain.", nameof(queryDomain));
            }

            return IsOccupied(coordinate);
        }
        
        public bool TryGetOwner(GridCoordinate coordinate, out int buildingInstanceID)
        {
            return owners.TryGetValue(coordinate, out buildingInstanceID);
        }
        
        public bool TryGetOccupiedCoordinates(int buildingInstanceID, out IReadOnlyList<GridCoordinate> coordinates)
        {
            return coordinatesByInstance.TryGetValue(buildingInstanceID, out coordinates);
        }

        /// <summary>
        /// 一次性预留全部占地。
        /// 正常返回 false 时不会修改任何占用数据。
        /// </summary>
        public bool TryReserve(int buildingInstanceID, IReadOnlyList<GridCoordinate> coordinates, out GridCoordinate failedCoordinate)
        {
            if (buildingInstanceID <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(buildingInstanceID), "Building instance ID must be positive.");
            }
            
            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }
            
            failedCoordinate = default;
            
            if (domain == null || !domain.isActiveAndEnabled || !domain.HasGrid || coordinates.Count == 0 ||
                coordinatesByInstance.ContainsKey(buildingInstanceID))
            {
                return false;
            }

            SurfaceGrid grid = domain.Grid;
            
            GridCoordinate[] snapshot = new GridCoordinate[coordinates.Count];
            HashSet<GridCoordinate> uniqueCoordinates = new HashSet<GridCoordinate>();
            
            // 检查全部坐标，此阶段不写入占用。
            for (int i = 0; i < coordinates.Count; i++)
            {
                GridCoordinate coordinate = coordinates[i];

                if (!grid.Contains(coordinate) || !uniqueCoordinates.Add(coordinate) || owners.ContainsKey(coordinate))
                {
                    failedCoordinate = coordinate;
                    return false;
                }

                snapshot[i] = coordinate;
            }
            
            // 保存独立的只读快照，避免调用方修改原列表。
            IReadOnlyList<GridCoordinate> reservedCoordinates = Array.AsReadOnly(snapshot);
            
            // 全部检查通过后统一提交。
            coordinatesByInstance.Add(buildingInstanceID, reservedCoordinates);

            foreach (GridCoordinate coordinate in snapshot)
            {
                owners.Add(coordinate, buildingInstanceID);
            }

            return true;
        }
        
        /// <summary>
        /// 释放一个建筑实例的全部占用。
        /// 不依赖当前地形网格是否仍然存在。
        /// </summary>
        public bool Release(int buildingInstanceID)
        {
            if (buildingInstanceID <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(buildingInstanceID));
            }

            if (!coordinatesByInstance.TryGetValue(buildingInstanceID, out IReadOnlyList<GridCoordinate> coordinates))
            {
                return false;
            }

            foreach (GridCoordinate coordinate in coordinates)
            {
                if (owners.TryGetValue(coordinate, out int ownerID) && ownerID == buildingInstanceID)
                {
                    owners.Remove(coordinate);
                }
            }

            coordinatesByInstance.Remove(buildingInstanceID);
            return true;
        }
    }
}