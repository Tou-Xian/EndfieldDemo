using UnityEngine;
using UnityEngine.Serialization;

namespace Endfield.GridBuilding
{
    [DisallowMultipleComponent]
    public sealed class BuildSurfaceSelector : MonoBehaviour
    {
        [SerializeField] private BuildSurfaceRegistry registry;
        
        [SerializeField] private Camera selectionCamera;
        
        [SerializeField] private LayerMask selectionMask = ~0;
        
        [SerializeField, Min(0.01f)] private float maximumDistance = 1000f;

        /// <summary>
        /// 根据屏幕位置选择建造表面
        /// </summary>
        /// <returns></returns>
        public bool TrySelect(Vector2 screenPosition, out BuildSurfaceHit surfaceHit)
        {
            surfaceHit = default;

            if (selectionCamera == null)
            {
                return false;
            }
            
            Ray ray = selectionCamera.ScreenPointToRay(new Vector3(screenPosition.x, screenPosition.y, 0f));
            return TrySelect(ray, out surfaceHit);
        }

        /// <summary>
        /// 根据射线选择建造表面
        /// </summary>
        /// <param name="ray"></param>
        /// <param name="surfaceHit"></param>
        /// <returns></returns>
        public bool TrySelect(Ray ray, out BuildSurfaceHit surfaceHit)
        {
            surfaceHit = default;

            if (registry == null || maximumDistance <= 0f)
            {
                return false;
            }

            if (!Physics.Raycast(ray, out RaycastHit physicsHit, maximumDistance, selectionMask,
                    QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            
            return registry.TryResolveHit(physicsHit, out surfaceHit);
        }
    }
}