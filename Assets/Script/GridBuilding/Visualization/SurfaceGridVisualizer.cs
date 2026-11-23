using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 网格表面可视化
    /// </summary>
    public class SurfaceGridVisualizer : MonoBehaviour
    {
        [Header("Display")]
        [SerializeField] private bool drawGrid = true;
        [SerializeField] private bool drawCenter = true;
        [SerializeField] private bool drawNormals = true;

        [SerializeField, Min(0.01f)] private float normalLength = 0.5f;
        
        [SerializeField, Min(0.001f)] private float centerPointSize = 0.08f;
        
        [Header("Colors")]
        [SerializeField] private Color buildableColor = new Color(0.1f, 1f, 0.2f, 0.85f);
        [SerializeField] private Color unbuildableColor = new Color(1f, 0.15f, 0.1f, 0.85f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.5f, 0.05f, 0.85f);
        [SerializeField] private Color normalColor = Color.cyan;

        private SurfaceGrid grid;
        public SurfaceGrid Grid => grid;

        public void Initialize(SurfaceGrid grid)
        {
            this.grid = grid;
        }

        public void Clear()
        {
            grid = null;
        }

        public void OnDrawGizmosSelected()
        {
            if (!drawGrid || grid == null)
            {
                return;
            }

            DrawGrid();
        }

        private void DrawGrid()
        {
            GridCoordinateBounds bounds = grid.Bounds;
            GridCoordinate maximumExclusive = bounds.MaximumExclusive;

            for (int y = bounds.minimum.y;
                 y < maximumExclusive.y;
                 y++)
            {
                for (int x = bounds.minimum.x;
                     x < maximumExclusive.x;
                     x++)
                {
                    GridCoordinate coordinate = new GridCoordinate(x, y);

                    if (!grid.TryGetCell(coordinate, out SurfaceCell cell))
                    {
                        continue;
                    }

                    DrawCell(cell);
                }
            }
        }

        private void DrawCell(SurfaceCell cell)
        {
            if (!cell.surfaceValid)
            {
                Gizmos.color = invalidColor;
                DrawValidSamplePoints(cell);
                return;
            }
            
            Gizmos.color = cell.buildable ? buildableColor : unbuildableColor;
            
            DrawCellOutLine(cell);

            if (drawCenter)
            {
                DrawCenter(cell);
            }

            if (drawNormals)
            {
                DrawNormal(cell);
            }
        }

        private void DrawCellOutLine(SurfaceCell cell)
        {
            Vector3 minUMinV = cell.minU_MinV.point;
            Vector3 maxUMinV = cell.maxU_MinV.point;
            Vector3 minUMaxV = cell.minU_MaxV.point;
            Vector3 maxUMaxV = cell.maxU_MaxV.point;
            
            Gizmos.DrawLine(minUMinV, maxUMinV);
            Gizmos.DrawLine(minUMaxV, maxUMaxV);
            Gizmos.DrawLine(maxUMinV, maxUMaxV);
            Gizmos.DrawLine(maxUMaxV, minUMaxV);
        }

        private void DrawCenter(SurfaceCell cell)
        {
            Vector3 center = cell.center.point;
            
            Gizmos.DrawSphere(center, centerPointSize);
        }

        private void DrawNormal(SurfaceCell cell)
        {
            Vector3 center = cell.center.point;
            Vector3 normal = cell.averageNormal.normalized;
            
            Gizmos.color = normalColor;
            Gizmos.DrawLine(center, center + normal * normalLength);
        }

        private void DrawValidSamplePoints(SurfaceCell cell)
        {
            DrawSamplePoint(cell.minU_MinV);
            DrawSamplePoint(cell.maxU_MinV);
            DrawSamplePoint(cell.minU_MaxV);
            DrawSamplePoint(cell.maxU_MaxV);
        }

        private void DrawSamplePoint(SurfaceSample sample)
        {
            if (!sample.valid)
            {
                return;
            }
            
            Gizmos.DrawSphere(sample.point, 0.04f);
        }
    }
}
