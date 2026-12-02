using System;
using System.Collections.Generic;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 管理建筑实例 ID 对应的场景对象，所有方法应在 Unity 主线程调用。
    /// 实例登记与占用仍由 BuildingRegistry 管理。
    /// </summary>
    public sealed class BuildingFactory
    {
        private readonly BuildingRegistry buildingRegistry;
        private readonly BuildSurfaceRegistry surfaceRegistry;

        private readonly Dictionary<int, GameObject> objectsByInstance =
            new Dictionary<int, GameObject>();

        private readonly HashSet<int> creatingInstances = new HashSet<int>();

        public BuildingFactory(
            BuildingRegistry buildingRegistry,
            BuildSurfaceRegistry surfaceRegistry)
        {
            if (buildingRegistry == null)
            {
                throw new ArgumentNullException(nameof(buildingRegistry));
            }

            if (surfaceRegistry == null)
            {
                throw new ArgumentNullException(nameof(surfaceRegistry));
            }

            this.buildingRegistry = buildingRegistry;
            this.surfaceRegistry = surfaceRegistry;
        }

        public bool TryGetObject(int instanceID, out GameObject buildingObject)
        {
            if (objectsByInstance.TryGetValue(instanceID, out buildingObject) &&
                buildingObject != null)
            {
                return true;
            }

            // 对象可能已经被外部销毁，移除失效引用。
            objectsByInstance.Remove(instanceID);
            buildingObject = null;
            return false;
        }

        /// <summary>
        /// 为已登记且已预留占用的建筑实例创建对象。
        /// 返回 false 时，由调用方决定是否撤回实例登记与占用。
        /// </summary>
        public bool TryCreate(
            int instanceID,
            BuildingDefinition definition,
            out GameObject buildingObject)
        {
            buildingObject = null;

            if (surfaceRegistry == null ||
                definition == null ||
                !definition.IsValid() ||
                !buildingRegistry.TryGet(instanceID, out BuildingInstanceData instance))
            {
                return false;
            }

            if (!string.Equals(
                    instance.BuildingID,
                    definition.BuildingID,
                    StringComparison.Ordinal) ||
                !definition.SupportsRotation(instance.Rotation))
            {
                return false;
            }

            if (!surfaceRegistry.TryGetDomain(
                    instance.DomainID,
                    out BuildSurfaceDomain domain) ||
                domain.Registry != surfaceRegistry ||
                !HasMatchingOccupancy(domain, instance) ||
                instance.OccupiedCells.Count != definition.Footprint.CellCount)
            {
                return false;
            }

            if (!BuildingPoseUtility.TryCalculate(
                    domain,
                    instance.Origin,
                    instance.Rotation,
                    instance.OccupiedCells,
                    out Pose pose))
            {
                return false;
            }

            if (TryGetObject(instanceID, out _) || !creatingInstances.Add(instanceID))
            {
                return false;
            }

            GameObject createdObject = null;

            try
            {
                createdObject = UnityEngine.Object.Instantiate(
                    definition.Prefab,
                    pose.position,
                    pose.rotation);

                // 预制体的 Awake / OnEnable 可能重入逻辑，创建后再次确认登记和占用。
                if (createdObject == null ||
                    !buildingRegistry.TryGet(
                        instanceID,
                        out BuildingInstanceData currentInstance) ||
                    !ReferenceEquals(currentInstance, instance) ||
                    domain == null ||
                    !domain.isActiveAndEnabled ||
                    !HasMatchingOccupancy(domain, instance))
                {
                    DestroyObject(createdObject);
                    return false;
                }

                objectsByInstance.Add(instanceID, createdObject);
                buildingObject = createdObject;
                return true;
            }
            catch (Exception exception)
            {
                DestroyObject(createdObject);
                Debug.LogException(exception);
                return false;
            }
            finally
            {
                creatingInstances.Remove(instanceID);
            }
        }

        /// <summary>
        /// 仅销毁场景对象，不删除实例记录或释放占用。
        /// 拆除建筑时还应调用 BuildingRegistry.TryRemove。
        /// </summary>
        public bool TryDestroy(int instanceID)
        {
            if (!objectsByInstance.TryGetValue(instanceID, out GameObject buildingObject))
            {
                return false;
            }

            objectsByInstance.Remove(instanceID);
            DestroyObject(buildingObject);
            return true;
        }

        private static bool HasMatchingOccupancy(
            BuildSurfaceDomain domain,
            BuildingInstanceData instance)
        {
            BuildOccupancyGrid occupancy = domain.Occupancy;
            IReadOnlyList<GridCoordinate> coordinates = instance.OccupiedCells;

            if (occupancy == null ||
                coordinates.Count == 0 ||
                !occupancy.TryGetOccupiedCoordinates(
                    instance.InstanceID,
                    out IReadOnlyList<GridCoordinate> reservedCoordinates) ||
                reservedCoordinates.Count != coordinates.Count)
            {
                return false;
            }

            foreach (GridCoordinate coordinate in coordinates)
            {
                if (!occupancy.TryGetOwner(coordinate, out int ownerID) ||
                    ownerID != instance.InstanceID)
                {
                    return false;
                }
            }

            return true;
        }

        private static void DestroyObject(GameObject buildingObject)
        {
            if (buildingObject == null)
            {
                return;
            }

            Exception unbindError = null;
            try
            {
                // 兼容直接销毁场景对象的调用方；世界完整移除时此操作是幂等的。
                BuildingView view = buildingObject.GetComponent<BuildingView>();
                if (view != null) view.Unbind();
            }
            catch (Exception exception) { unbindError = exception; }
            try
            {
                // Destroy 在帧末执行，先停用以立即关闭碰撞和行为。
                if (buildingObject != null) buildingObject.SetActive(false);
            }
            finally
            {
                if (buildingObject != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(buildingObject);
                    else UnityEngine.Object.DestroyImmediate(buildingObject);
                }
            }
            if (unbindError != null) throw new InvalidOperationException("Building view cleanup failed.", unbindError);
        }
    }
}
