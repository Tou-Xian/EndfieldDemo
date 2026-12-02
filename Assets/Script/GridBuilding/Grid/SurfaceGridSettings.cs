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
        [SerializeField, Min(0.01f)] private float cellSize = 1f;
        [SerializeField, Min(1)] private int chunkSize = 32;
        [SerializeField, Min(0f)] private float maximumHeightRange = 0.5f;
        [SerializeField, Range(0f, 90f)] private float maximumSlopeAngle = 30f;

        public float CellSize => cellSize;
        public int ChunkSize => chunkSize;
        public float MaximumHeightRange => maximumHeightRange;
        public float MaximumSlopeAngle => maximumSlopeAngle;
        

        public SurfaceGridSettings()
        {
            
        }
        
        public SurfaceGridSettings(float cellSize, int chunkSize, float maximumHeightRange, float maximumSlopeAngle)
        {
            this.cellSize = Mathf.Max(0.01f, cellSize);
            this.chunkSize = Mathf.Max(1, chunkSize);
            this.maximumHeightRange = Mathf.Max(0f, maximumHeightRange);
            this.maximumSlopeAngle = Mathf.Clamp(maximumSlopeAngle, 0f, 90f);
        }
        
        public bool IsValid()
        {
            return cellSize > 0f &&
                   chunkSize > 0 &&
                   maximumHeightRange >= 0f &&
                   maximumSlopeAngle >= 0f &&
                   maximumSlopeAngle <= 90f;
        }
    }
}