using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Endfield.Resources;

namespace Endfield.Buildings
{
    /// <summary>每座建筑的逻辑容器，不依赖 GameObject 的显示或启用状态。</summary>
    public sealed class BuildingRuntime : IDisposable
    {
        private readonly Dictionary<string, IBuildingModule> modulesByID =
            new Dictionary<string, IBuildingModule>(StringComparer.Ordinal);
        private readonly List<IBuildingModule> initializationOrder = new List<IBuildingModule>();
        private bool isTicking;

        public BuildingInstanceData Instance { get; }
        public BuildingDefinition Definition { get; }
        public ResourcePointRegistry ResourcePoints { get; }
        public int InstanceID => Instance.InstanceID;
        public IReadOnlyDictionary<string, IBuildingModule> Modules { get; }
        public bool IsReady { get; private set; }
        public bool IsDisposed { get; private set; }
        public bool IsEnabled => IsReady && !IsDisposed && Instance.State == BuildingInstanceState.Active;

        private BuildingRuntime(BuildingInstanceData instance, BuildingDefinition definition, ResourcePointRegistry resourcePoints)
        {
            Instance = instance;
            Definition = definition;
            ResourcePoints = resourcePoints;
            Modules = new ReadOnlyDictionary<string, IBuildingModule>(modulesByID);
        }

        public static bool TryCreate(BuildingInstanceData instance, BuildingDefinition definition,
            BuildingModuleFactory factory, out BuildingRuntime runtime, out string error, ResourcePointRegistry resourcePoints = null)
        {
            runtime = null;
            error = null;
            if (instance == null || definition == null || factory == null)
            {
                error = "Building instance, definition and module factory are required.";
                return false;
            }

            if (!definition.TryValidate(out error))
            {
                return false;
            }

            if (!string.Equals(instance.BuildingID, definition.BuildingID, StringComparison.Ordinal) ||
                !definition.SupportsRotation(instance.Rotation) ||
                instance.OccupiedCells.Count != definition.Footprint.CellCount)
            {
                error = "Building instance does not match the definition.";
                return false;
            }

            BuildingRuntime candidate = new BuildingRuntime(instance, definition, resourcePoints);
            try
            {
                // 先创建全部模块，再初始化，使依赖查询不受配置列表顺序限制。
                foreach (BuildingModuleEntry entry in definition.Modules)
                {
                    if (!factory.TryCreate(entry, out IBuildingModule module, out string moduleError))
                    {
                        throw new InvalidOperationException(moduleError);
                    }

                    candidate.initializationOrder.Add(module);
                    candidate.modulesByID.Add(entry.ModuleID, module);
                }

                foreach (IBuildingModule module in candidate.initializationOrder)
                {
                    module.Initialize(candidate);
                    if (candidate.IsDisposed || module.IsDisposed || !module.IsInitialized ||
                        !ReferenceEquals(module.Owner, candidate))
                    {
                        throw new InvalidOperationException("Module initialization did not complete.");
                    }
                }

                candidate.IsReady = true;
                runtime = candidate;
                return true;
            }
            catch (Exception exception)
            {
                error = "Building runtime initialization failed: " + exception.Message;
                try
                {
                    candidate.Dispose();
                }
                catch (Exception cleanupException)
                {
                    error += " Cleanup: " + cleanupException.Message;
                }
                return false;
            }
        }

        public bool TryGetModule(string moduleID, out IBuildingModule module)
        {
            module = null;
            return !IsDisposed && !string.IsNullOrWhiteSpace(moduleID) &&
                modulesByID.TryGetValue(moduleID, out module);
        }

        public bool TryGetModule<T>(string moduleID, out T module) where T : class, IBuildingModule
        {
            module = null;
            if (!TryGetModule(moduleID, out IBuildingModule found))
            {
                return false;
            }

            module = found as T;
            return module != null;
        }

        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds < 0 || double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            if (!IsEnabled || isTicking || deltaSeconds == 0) return;
            isTicking = true;
            List<Exception> errors = null;
            try
            {
                for (int i = 0; i < initializationOrder.Count && IsEnabled; i++)
                {
                    IBuildingModule module = initializationOrder[i];
                    if (module.IsDisposed || !(module is IBuildingTickModule tickModule)) continue;
                    try { tickModule.Tick(deltaSeconds); }
                    catch (Exception exception)
                    {
                        if (errors == null) errors = new List<Exception>();
                        errors.Add(new InvalidOperationException("Module tick failed: " + module.ModuleID, exception));
                    }
                }
            }
            finally { isTicking = false; }
            if (errors != null) throw new AggregateException("Building simulation failed.", errors);
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            IsDisposed = true;
            IsReady = false;
            List<Exception> errors = null;
            for (int i = initializationOrder.Count - 1; i >= 0; i--)
            {
                try
                {
                    initializationOrder[i].Dispose();
                }
                catch (Exception exception)
                {
                    if (errors == null) errors = new List<Exception>();
                    errors.Add(exception);
                }
            }

            initializationOrder.Clear();
            modulesByID.Clear();
            if (errors != null)
            {
                throw new AggregateException("Some building modules failed to clean up.", errors);
            }
        }
    }
}
