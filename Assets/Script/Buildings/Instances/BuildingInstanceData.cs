using System;
using System.Collections.Generic;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    public enum BuildingInstanceState
    {
        Active = 0,
        Disabled = 1,
    }
    
    [Serializable]
    public sealed class BuildingInstanceData
    {
        [SerializeField] private int instanceID;
        [SerializeField] private string buildingID;
        [SerializeField] private string domainID;
        [SerializeField] private GridCoordinate origin;
        [SerializeField] private BuildingRotation rotation;
        [SerializeField] private BuildingInstanceState state;
        [SerializeField] private List<GridCoordinate> occupiedCells;

        [NonSerialized] private IReadOnlyList<GridCoordinate> occupiedCellsView;
        
        public int InstanceID => instanceID;
        public string BuildingID => buildingID;
        public string DomainID => domainID;
        public GridCoordinate Origin => origin;
        public BuildingRotation Rotation => rotation;
        public BuildingInstanceState State => state;

        public IReadOnlyList<GridCoordinate> OccupiedCells
        {
            get
            {
                if (occupiedCells == null)
                {
                    occupiedCells = new List<GridCoordinate>();
                }

                if (occupiedCellsView == null)
                {
                    occupiedCellsView = occupiedCells.AsReadOnly();
                }
                
                return occupiedCellsView;
            }
        }

        internal BuildingInstanceData(int instanceID, string buildingID, string domainID, GridCoordinate origin,
            BuildingRotation rotation, IReadOnlyList<GridCoordinate> coordinates)
        {
            if (instanceID <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(instanceID));
            }

            if (string.IsNullOrWhiteSpace(buildingID))
            {
                throw new ArgumentException("Building ID cannot be empty.", nameof(buildingID));
            }

            if (string.IsNullOrWhiteSpace(domainID))
            {
                throw new ArgumentException("Domain ID cannot be empty.", nameof(domainID));
            }

            if (coordinates == null || coordinates.Count == 0)
            {
                throw new ArgumentException("Occupied coordinates cannot be empty.", nameof(coordinates));
            }

            HashSet<GridCoordinate> uniqueCoordinates = new HashSet<GridCoordinate>();
            occupiedCells = new List<GridCoordinate>(coordinates.Count);

            foreach (GridCoordinate coord in coordinates)
            {
                if (!uniqueCoordinates.Add(coord))
                {
                    throw new ArgumentException("Occupied coordinates cannot contain duplicates.", nameof(coordinates));
                }
                
                occupiedCells.Add(coord);
            }
            
            this.instanceID = instanceID;
            this.buildingID = buildingID;
            this.domainID = domainID;
            this.origin = origin;
            this.rotation = rotation;
            this.state = BuildingInstanceState.Active;
            
            this.occupiedCellsView = occupiedCells.AsReadOnly();
        }

        internal void SetState(BuildingInstanceState newState)
        {
            state = newState;
        }
    }
}
