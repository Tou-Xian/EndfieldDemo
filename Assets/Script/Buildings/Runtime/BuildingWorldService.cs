using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Endfield.GridBuilding;
using Endfield.Resources;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 世界内建筑创建、查询和移除的统一入口。所有操作在 Unity 主线程执行。
    /// 创建失败时同时清理模型、模块、实例登记和网格占用。
    /// </summary>
    public sealed class BuildingWorldService : IDisposable
    {
        private readonly BuildSurfaceRegistry surfaceRegistry;
        private readonly BuildingModuleFactory moduleFactory;
        private readonly BuildPlacementValidator validator = new BuildPlacementValidator();
        private readonly Dictionary<int, BuildingRuntime> runtimes = new Dictionary<int, BuildingRuntime>();
        private readonly Dictionary<int, BuildingView> views = new Dictionary<int, BuildingView>();
        private bool isMutating;
        private readonly FixedStepSimulation simulation;

        public BuildingRegistry Registry { get; }
        public BuildingFactory Factory { get; }
        public BuildingModuleFactory ModuleFactory => moduleFactory;
        public BuildSurfaceRegistry SurfaceRegistry => surfaceRegistry;
        public ResourcePointRegistry ResourcePoints { get; } = new ResourcePointRegistry();
        public LogisticsService Logistics { get; } = new LogisticsService();
        public IReadOnlyDictionary<int, BuildingRuntime> Runtimes { get; }
        public bool IsDisposed { get; private set; }
        public string LastCleanupError { get; private set; }
        public string LastSimulationError { get; private set; }
        public double SimulationStepSeconds => simulation.StepSeconds;
        public double PendingSimulationSeconds => simulation.PendingSeconds;
        public long SimulationTickCount => simulation.TickCount;

        public BuildingWorldService(BuildSurfaceRegistry surfaceRegistry, BuildingModuleFactory moduleFactory = null,
            double simulationStepSeconds = 0.1, int maximumSimulationStepsPerAdvance = 8)
        {
            if (surfaceRegistry == null)
            {
                throw new ArgumentNullException(nameof(surfaceRegistry));
            }

            this.surfaceRegistry = surfaceRegistry;
            simulation = new FixedStepSimulation(simulationStepSeconds, maximumSimulationStepsPerAdvance);
            this.moduleFactory = moduleFactory ?? new BuildingModuleFactory();
            Registry = new BuildingRegistry();
            Factory = new BuildingFactory(Registry, surfaceRegistry);
            Runtimes = new ReadOnlyDictionary<int, BuildingRuntime>(runtimes);
        }

        public bool TryGetRuntime(int instanceID, out BuildingRuntime runtime)
        {
            runtime = null;
            if (!IsDisposed && runtimes.TryGetValue(instanceID, out BuildingRuntime found) && !found.IsDisposed)
            {
                runtime = found;
                return true;
            }
            return false;
        }

        public bool TryGetView(int instanceID, out BuildingView view)
        {
            view = null;
            if (!TryGetRuntime(instanceID, out BuildingRuntime runtime) ||
                !views.TryGetValue(instanceID, out BuildingView found)) return false;
            if (found == null || !found.IsBound || !ReferenceEquals(found.Runtime, runtime) ||
                !ReferenceEquals(found.World, this)) return false;
            view = found;
            return true;
        }

        public bool TryCreate(BuildSurfaceHit hit, BuildingDefinition definition, BuildingRotation rotation,
            out BuildingRuntime runtime, out GameObject buildingObject, out string error,
            bool createSceneObject = true)
        {
            runtime = null;
            buildingObject = null;
            error = null;
            if (IsDisposed || isMutating || surfaceRegistry == null || hit.domain == null ||
                hit.domain.Registry != surfaceRegistry)
            {
                error = "Building world is unavailable or the surface belongs to a different world.";
                return false;
            }

            isMutating = true;
            BuildingInstanceData instance = null;
            BuildingRuntime candidate = null;
            BuildingView candidateView = null;
            bool committed = false;
            try
            {
                PlacementValidationResult validation = ValidatePlacement(hit, definition, rotation);
                if (!validation.IsValid)
                {
                    error = "Placement failed: " + validation.FailureReason;
                    return false;
                }

                if (!BuildingPoseUtility.TryCalculate(hit.domain, hit.coordinate, rotation,
                        validation.OccupiedCoordinates, out Pose pose))
                {
                    error = "Building pose could not be calculated.";
                    return false;
                }

                if (!Registry.TryRegister(hit.domain, definition, hit.coordinate, rotation,
                        validation.OccupiedCoordinates, out instance, out _))
                {
                    error = "Building registration or occupancy reservation failed.";
                    return false;
                }

                if (!BuildingRuntime.TryCreate(instance, definition, moduleFactory, out candidate, out error, ResourcePoints))
                {
                    return false;
                }

                if (IsDisposed)
                {
                    error = "Building world was disposed during module initialization.";
                    return false;
                }

                if (createSceneObject)
                {
                    if (!Factory.TryCreate(instance.InstanceID, definition, out buildingObject))
                    {
                        error = "Building scene object creation failed.";
                        return false;
                    }

                    candidateView = buildingObject.GetComponent<BuildingView>();
                    if (candidateView == null) candidateView = buildingObject.AddComponent<BuildingView>();
                    if (IsDisposed || candidateView == null || !candidateView.TryBind(this, candidate, out error))
                    {
                        if (string.IsNullOrEmpty(error)) error = "Building view binding failed or the world became unavailable.";
                        return false;
                    }
                }

                // 构造器或 Prefab 回调可能修改底层登记，再次检查提交条件。
                if (IsDisposed || !Registry.TryGet(instance.InstanceID, out BuildingInstanceData current) ||
                    !ReferenceEquals(current, instance) || candidate.IsDisposed ||
                    hit.domain == null || !hit.domain.isActiveAndEnabled ||
                    !HasMatchingOccupancy(hit.domain, instance) ||
                    (createSceneObject && (buildingObject == null || candidateView == null ||
                        !candidateView.IsBound || !ReferenceEquals(candidateView.Runtime, candidate) ||
                        !ReferenceEquals(candidateView.World, this) ||
                        !Factory.TryGetObject(instance.InstanceID, out GameObject currentObject) ||
                        currentObject != buildingObject)))
                {
                    error = "Building state changed before creation could commit.";
                    return false;
                }

                runtimes.Add(instance.InstanceID, candidate);
                if (createSceneObject) views.Add(instance.InstanceID, candidateView);
                Logistics.Register(candidate, pose);
                runtime = candidate;
                committed = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "Building creation failed: " + exception.Message;
                return false;
            }
            finally
            {
                if (!committed)
                {
                    if (instance != null)
                    {
                        if (candidate != null) Cleanup(() => Logistics.Unregister(candidate, false));
                        runtimes.Remove(instance.InstanceID);
                        views.Remove(instance.InstanceID);
                    }
                    if (!ReferenceEquals(candidateView, null)) Cleanup(candidateView.Unbind);
                    if (candidate != null) Cleanup(candidate.Dispose);
                    if (instance != null) Cleanup(() => Factory.TryDestroy(instance.InstanceID));
                    if (instance != null) Cleanup(() => Registry.TryRemove(instance.InstanceID, out _));
                    buildingObject = null;
                }
                FinishMutation();
            }
        }

        /// <summary>Shared resource-aware validation used by both previews and committed placement.</summary>
        public PlacementValidationResult ValidatePlacement(BuildSurfaceHit hit, BuildingDefinition definition, BuildingRotation rotation)
        {
            if (IsDisposed || hit.domain == null || hit.domain.Registry != surfaceRegistry)
                return PlacementValidationResult.Failure(PlacementFailureReason.InvalidSurface, hit.coordinate, Array.Empty<GridCoordinate>());
            PlacementValidationResult result = validator.Validate(hit, definition, rotation, hit.domain.Occupancy);
            if (!result.IsValid) return result;
            foreach (BuildingModuleEntry entry in definition.Modules)
            {
                if (!(entry.Definition is MiningModuleDefinition mining)) continue;
                ResourcePointAvailability state = ResourcePoints.Evaluate(hit.domain.DomainID, hit.coordinate,
                    mining.Resource.ResourceID, mining.Resource.OutputItemID, out _);
                if (state == ResourcePointAvailability.Available) continue;
                PlacementFailureReason failure = state == ResourcePointAvailability.Missing ? PlacementFailureReason.MissingResourcePoint :
                    state == ResourcePointAvailability.WrongResource ? PlacementFailureReason.ResourceTypeMismatch :
                    state == ResourcePointAvailability.Disabled ? PlacementFailureReason.ResourceDisabled : PlacementFailureReason.ResourceOccupied;
                return PlacementValidationResult.Failure(failure, hit.coordinate, result.OccupiedCoordinates);
            }
            return result;
        }

        /// <summary>移除物流连接并回收库存和在制品，再清理模块、模型、登记和占用。</summary>
        public bool TryRemove(int instanceID)
        {
            if (IsDisposed || isMutating ||
                (!Registry.TryGet(instanceID, out _) && !runtimes.ContainsKey(instanceID)))
            {
                return false;
            }

            isMutating = true;
            try
            {
                RemoveCore(instanceID);
                return true;
            }
            finally
            {
                FinishMutation();
            }
        }

        public bool TrySetEnabled(int instanceID, bool enabled)
        {
            return !IsDisposed && !isMutating && runtimes.ContainsKey(instanceID) &&
                Registry.TrySetState(instanceID, enabled ? BuildingInstanceState.Active : BuildingInstanceState.Disabled);
        }

        /// <summary>统一推进功能模块；模拟期间禁止创建、移除和递归推进。</summary>
        public int AdvanceSimulation(double elapsedSeconds)
        {
            if (IsDisposed || isMutating) return 0;
            isMutating = true;
            LastSimulationError = null;
            try
            {
                return simulation.Advance(elapsedSeconds, delta =>
                {
                    try { Logistics.Advance(delta); }
                    catch (Exception exception) { LastSimulationError = "Logistics: " + exception; }
                    foreach (KeyValuePair<int, BuildingRuntime> entry in runtimes)
                    {
                        if (IsDisposed) return;
                        try { entry.Value.Tick(delta); }
                        catch (Exception exception)
                        {
                            string error = $"Building {entry.Key}: {exception}";
                            LastSimulationError = string.IsNullOrEmpty(LastSimulationError)
                                ? error : LastSimulationError + " | " + error;
                        }
                    }
                });
            }
            finally { FinishMutation(); }
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            // Prefab / 模块回调中的世界销毁推迟到当前事务退出；创建检查会阻止提交。
            if (!isMutating) DisposeAll();
        }

        private void FinishMutation()
        {
            isMutating = false;
            if (IsDisposed) DisposeAll();
        }

        private void DisposeAll()
        {
            isMutating = true;
            try
            {
                HashSet<int> ids = new HashSet<int>(runtimes.Keys);
                foreach (BuildingInstanceData instance in Registry.Instances) ids.Add(instance.InstanceID);
                foreach (int instanceID in ids) RemoveCore(instanceID);
            }
            finally
            {
                runtimes.Clear();
                views.Clear();
                ResourcePoints.Clear();
                isMutating = false;
            }
        }

        private void RemoveCore(int instanceID)
        {
            runtimes.TryGetValue(instanceID, out BuildingRuntime runtime);
            if (runtime != null) Cleanup(() => Logistics.Unregister(runtime, !IsDisposed));
            runtimes.Remove(instanceID);
            if (views.TryGetValue(instanceID, out BuildingView view))
            {
                views.Remove(instanceID);
                // 非激活模型可能没有收到 Unity OnDestroy，保留的托管入口仍需清理。
                if (!ReferenceEquals(view, null)) Cleanup(view.Unbind);
            }
            if (runtime != null) Cleanup(runtime.Dispose);
            Cleanup(() => Factory.TryDestroy(instanceID));
            Cleanup(() => Registry.TryRemove(instanceID, out _));
        }

        private static bool HasMatchingOccupancy(BuildSurfaceDomain domain, BuildingInstanceData instance)
        {
            if (!domain.Occupancy.TryGetOccupiedCoordinates(instance.InstanceID, out var reserved) ||
                reserved.Count != instance.OccupiedCells.Count)
            {
                return false;
            }

            foreach (GridCoordinate coordinate in instance.OccupiedCells)
            {
                if (!domain.Occupancy.TryGetOwner(coordinate, out int owner) || owner != instance.InstanceID)
                    return false;
            }
            return true;
        }

        private void Cleanup(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                // 继续清理登记与占用，单个扩展模块的清理异常不会阻断其余步骤。
                LastCleanupError = string.IsNullOrEmpty(LastCleanupError)
                    ? exception.Message
                    : LastCleanupError + " | " + exception.Message;
            }
        }
    }
}
