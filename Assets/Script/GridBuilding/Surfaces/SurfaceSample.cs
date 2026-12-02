using System;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 网格采样的统一返回
    /// </summary>
    [Serializable]
    public struct SurfaceSample
    {
        public Vector3 point;           //世界空间命中位置
        public Vector3 normal;          //表面法线
        
        public float height;            //世界Y高度
        public int triangleIndex;       //MeshColliider三角面索引
        public bool valid;              //当前采样是否有效
        
        public SurfaceSample(Vector3  point, Vector3 normal, float height, int triangleIndex, bool valid)
        {
            this.point = point;
            this.normal = normal;
            this.height = height;
            this.triangleIndex = triangleIndex;
            this.valid = valid;
        }

        public static SurfaceSample Invalid
        {
            get
            {
                return new SurfaceSample(Vector3.zero, Vector3.up, 0f, -1, false);
            }
        }
        
        public static SurfaceSample FromHit(RaycastHit hit)
        {
            return new SurfaceSample(hit.point, hit.normal, hit.point.y, hit.triangleIndex, true);
        }
    }
}
