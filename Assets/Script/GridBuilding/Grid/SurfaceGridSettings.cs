using System;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 网格生成的相关参数
    /// </summary>
    [Serializable]
    public class SurfaceGridSettings
    {
        [SerializeField, Min(0.01f)]
        private float cellSize = 1f;
        
        [SerializeField, Min(1)]
        private int cellCountU = 1;
        
        [SerializeField, Min(1)]
        private int cellCountV = 1;
        
        [SerializeField, Min(0f)]
        private float maximumHeightRange = 0.5f;
        
        [SerializeField, Range(0f, 90f)]
        private float maximumSlopeAngle = 30f;

        public float CellSize => cellSize;
        public int CellCountU => cellCountU;
        public int CellCountV => cellCountV;
        public float MaximumHeightRange => maximumHeightRange;
        public float MaximumSlopeAngle => maximumSlopeAngle;
        
        public float GridSizeU => cellSize * cellCountU;
        public float GridSizeV => cellSize *  cellCountV;
        public int CellCount => cellCountU * cellCountV;

        public SurfaceGridSettings()
        {
            
        }
        
        public SurfaceGridSettings(float cellSize, int cellCountU, int cellCountV, float maximumHeightRange, float maximumSlopeAngle)
        {
            this.cellSize = Mathf.Max(0.01f, cellSize);
            this.cellCountU = Mathf.Max(1, cellCountU);
            this.cellCountV = Mathf.Max(1, cellCountV);
            this.maximumHeightRange = Mathf.Max(0f, maximumHeightRange);
            this.maximumSlopeAngle = Mathf.Clamp(maximumSlopeAngle, 0f, 90f);
        }
        
        public bool IsValid()
        {
            return cellSize > 0f &&
                   cellCountU > 0 &&
                   cellCountV > 0 &&
                   maximumHeightRange >= 0f &&
                   maximumSlopeAngle >= 0f &&
                   maximumSlopeAngle <= 90f;
        }
    }
}