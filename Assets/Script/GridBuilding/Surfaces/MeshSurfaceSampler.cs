using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// Mesh采样器
    /// </summary>
    public sealed class MeshSurfaceSampler : IBuildSurfaceSampler
    {
        private readonly MeshCollider meshCollider;
        private readonly float rayStartHeight;
        private readonly float rayDistance;


        public MeshSurfaceSampler(MeshCollider meshCollider, float rayStartHeight = 100f, float rayDistance = 500f)
        {
            this.meshCollider = meshCollider;
            this.rayStartHeight = Mathf.Max(0.01f, rayStartHeight);
            this.rayDistance = Mathf.Max(0.01f, rayDistance);
        }

        public SurfaceSample Sample(Vector3 worldPosition)
        {
            if (meshCollider == null || !meshCollider.enabled || !meshCollider.gameObject.activeInHierarchy ||
                meshCollider.sharedMesh == null)
            {
                return SurfaceSample.Invalid;
            }
            
            Vector3 rayOrigin = worldPosition + Vector3.up * rayStartHeight;
            
            Ray ray = new Ray(rayOrigin,  Vector3.down);
            
            // 直接对目标 MeshCollider 进行采样，
            // 不会被其他重叠表面抢先命中。
            if (!meshCollider.Raycast(ray, out RaycastHit hit, rayDistance))
            {
                return SurfaceSample.Invalid;
            }

            return SurfaceSample.FromHit(hit);
        }
    }
}
