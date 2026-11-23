using System;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 一个逻辑连续的网格空间
    /// 多个 Terrain 或 MeshCollider 可以共享同一个 Domain
    /// </summary>
    [DisallowMultipleComponent]
    public class BuildSurfaceDomain : MonoBehaviour
    {
        [Header("Registration")]
        [SerializeField] private BuildSurfaceRegistry registry;
        
        [Header("Identity")]
        [SerializeField, HideInInspector] private string domainID;

        [Header("Grid Space")] 
        [SerializeField] private Transform gridOrigin;
        [SerializeField] private SurfaceGridSettings gridSettings =  new SurfaceGridSettings();
        [SerializeField] private GridCoordinateBounds bounds = new GridCoordinateBounds(new GridCoordinate(0, 0), 1, 1);
        [SerializeField] private bool initializeOnAwake = true;
        
        private SurfaceGrid grid;
        private BuildOccupancyGrid occupancy;
        
        public BuildSurfaceRegistry Registry => registry;
        public string DomainID => domainID;
        public SurfaceGrid Grid => grid;
        public BuildOccupancyGrid Occupancy => occupancy;
        
        public bool HasGrid => grid != null;
        public GridCoordinateBounds Bounds => bounds;
        public SurfaceGridSettings GridSettings => gridSettings;
        
        public Vector3 Origin => gridOrigin != null ? gridOrigin.position : transform.position;
        public Vector3 AxisU => gridOrigin != null ? gridOrigin.right : transform.right;
        public Vector3 AxisV => gridOrigin != null ? gridOrigin.forward : transform.forward;
        
        private void Awake()
        {
            EnsureDomainId();

            if (initializeOnAwake)
            {
                InitializeGrid();
            }
        }
        
        private void OnEnable()
        {
            if (registry != null)
            {
                registry.Register(this);
            }
        }
        
        private void OnDisable()
        {
            if (registry != null)
            {
                registry.Unregister(this);
            }
        }

        public void InitializeGrid()
        {
            if (occupancy == null)
            {
                occupancy = new BuildOccupancyGrid(this);
            }
            
            if (gridSettings == null)
            {
                grid = null;
                Debug.LogError($"Build surface domain '{name}' has no grid settings.", this);
                return;
            }

            if (!gridSettings.IsValid())
            {
                grid = null;
                Debug.LogError($"Build surface domain '{name}' has invalid grid settings.", this);
                return;
            }
            
            if (!bounds.IsValid)
            {
                grid = null;
                Debug.LogError($"Build surface domain '{name}' has invalid bounds.", this);
                return;
            }

            try
            {
                grid = new SurfaceGrid(Origin, AxisU, AxisV, gridSettings, bounds);
            }
            catch (Exception exception)
            {
                grid = null;
                Debug.LogException(exception, this);
            }
        }
        
        public bool Contains(GridCoordinate coordinate)
        {
            return bounds.Contains(coordinate);
        }
        
        public bool TryGetCell(GridCoordinate coordinate, out SurfaceCell cell)
        {
            if (grid == null)
            {
                cell = default;
                return false;
            }

            return grid.TryGetCell(coordinate, out cell);
        }

        public bool TryGetCell(Vector3 worldPosition, out SurfaceCell cell)
        {
            cell = default;

            if (grid == null)
            {
                return false;
            }

            if (!GridHelper.TryWorldToCoordinate(grid, worldPosition, out GridCoordinate coordinate))
            {
                return false;
            }

            return grid.TryGetCell(coordinate, out cell);
        }

        private void EnsureDomainId()
        {
            if (string.IsNullOrWhiteSpace(domainID))
            {
                domainID = Guid.NewGuid().ToString("N");
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            EnsureDomainId();

            if (gridOrigin == null)
            {
                gridOrigin = transform;
            }
        }

        private void Reset()
        {
            gridOrigin = transform;
            EnsureDomainId();
        }
#endif
    }
}
