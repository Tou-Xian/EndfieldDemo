using System;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.GridBuilding
{   /// <summary>
    /// 建造表面的网格单元
    /// 汇总了网格的四个顶点和中心点的采样结果
    /// 同时可以根据高度差与倾斜角判断网格化和建造合法性
    /// </summary>
    [Serializable]
    public struct SurfaceCell
    {
        public GridCoordinate gridCoordinate;

        public SurfaceSample minU_MinV;
        public SurfaceSample maxU_MaxV;
        public SurfaceSample minU_MaxV;
        public SurfaceSample maxU_MinV;
        public SurfaceSample center;
        
        public Vector3 averageNormal;
        
        public float maxHeight;
        public float minHeight;
        
        /// <summary>
        /// 表面是否可用
        /// </summary>
        public bool surfaceValid;
        /// <summary>
        /// 是否可建造
        /// </summary>
        public bool buildable;

        public float HeightRange => maxHeight - minHeight;
        
        public SurfaceCell(GridCoordinate gridCoordinate, SurfaceSample minUMinV, SurfaceSample maxUMinV, SurfaceSample maxUMaxV, SurfaceSample minUMaxV,
            SurfaceSample center, float maximumHeightRange, float maximumSlopeAngle) : this()
        {
            this.gridCoordinate = gridCoordinate;
            minU_MinV = minUMinV;
            maxU_MaxV = maxUMaxV;
            minU_MaxV = minUMaxV;
            maxU_MinV = maxUMinV;
            this.center = center;
            
            surfaceValid = minU_MinV.valid && 
                           maxU_MinV.valid &&
                           minU_MaxV.valid &&
                           maxU_MaxV.valid &&
                           center.valid;

            if (!surfaceValid)
            {
                averageNormal = Vector3.up;
                minHeight = 0f;
                maxHeight = 0f;
                buildable = false;
                return;
            }
            
            minHeight = Mathf.Min(minU_MaxV.height, minU_MinV.height, maxU_MaxV.height, maxU_MinV.height, center.height);
            maxHeight = Mathf.Max(minU_MaxV.height, minU_MinV.height, maxU_MaxV.height, maxU_MinV.height, center.height);
            
            averageNormal = (minU_MaxV.normal + minU_MinV.normal + maxU_MaxV.normal + maxU_MinV.normal).normalized;

            bool heigetAllowed = maxHeight - minHeight <= maximumHeightRange;
            
            bool slopeAllowed = IsSlopeAllowed(minU_MaxV, maximumSlopeAngle) &&
                                IsSlopeAllowed(minU_MinV, maximumSlopeAngle) &&
                                IsSlopeAllowed(maxU_MinV, maximumSlopeAngle) &&
                                IsSlopeAllowed(maxU_MaxV, maximumSlopeAngle) &&
                                IsSlopeAllowed(center, maximumSlopeAngle);
            
            buildable = heigetAllowed && slopeAllowed;
        }

        private static bool IsSlopeAllowed(SurfaceSample sample, float maximumSlopeAngle)
        {
            float slopeAngle = Vector3.Angle(sample.normal, Vector3.up);
            
            return slopeAngle <= maximumSlopeAngle;
        }
        
    }
}
