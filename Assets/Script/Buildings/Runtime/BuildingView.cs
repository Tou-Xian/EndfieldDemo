using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>场景建筑到运行模块的桥接入口；逻辑生命周期由世界服务持有。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Endfield/Buildings/Building View")]
    public sealed class BuildingView : MonoBehaviour
    {
        private readonly BuildingBindingSession binding = new BuildingBindingSession();
        private BuildingRuntime runtime;
        private BuildingWorldService world;
        private bool destroyed;

        public bool IsBound => this != null && !destroyed && binding.IsBound && IsRuntimeAvailable;
        public bool IsBinding => binding.IsBinding;
        public BuildingRuntime Runtime => IsRuntimeAvailable ? runtime : null;
        public BuildingWorldService World => world;
        public int InstanceID => Runtime?.InstanceID ?? 0;
        public BuildingDefinition Definition => Runtime?.Definition;
        public string LastBindingError { get; private set; }

        // 清理回调期间世界可能已销毁，但模块尚未释放，允许回调读取依赖并解除订阅。
        private bool IsRuntimeAvailable => (this != null || binding.IsUnbinding) &&
            runtime != null && runtime.IsReady && !runtime.IsDisposed;

        public bool TryGetModule(string moduleID, out IBuildingModule module)
        {
            module = null;
            return IsRuntimeAvailable && runtime.TryGetModule(moduleID, out module);
        }

        public bool TryGetModule<T>(string moduleID, out T module) where T : class, IBuildingModule
        {
            module = null;
            return IsRuntimeAvailable && runtime.TryGetModule(moduleID, out module);
        }

        internal bool TryBind(BuildingWorldService owner, BuildingRuntime target, out string error)
        {
            error = null;
            if (this == null || destroyed || owner == null || owner.IsDisposed || target == null ||
                !target.IsReady || target.IsDisposed || binding.IsBinding || binding.IsUnbinding)
            { error = "Building view, world or runtime is unavailable or busy."; return false; }
            if (binding.IsBound)
            {
                if (ReferenceEquals(world, owner) && ReferenceEquals(runtime, target)) return true;
                error = "This building view is already bound to another runtime.";
                return false;
            }

            world = owner;
            runtime = target;
            LastBindingError = null;
            bool success = false;
            try
            {
                List<BuildingBindingStep> steps = new List<BuildingBindingStep>();
                foreach (MonoBehaviour component in GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null || !(component is IBuildingViewBinding listener) ||
                        component.GetComponentInParent<BuildingView>(true) != this) continue;
                    steps.Add(new BuildingBindingStep(
                        () => listener.OnBuildingBound(this), listener.OnBuildingUnbound));
                }
                success = binding.TryBind(steps,
                    () => this != null && !destroyed && !owner.IsDisposed && IsRuntimeAvailable, out error);
                return success;
            }
            catch (Exception exception)
            {
                error = "Building view binding failed: " + exception.Message;
                return false;
            }
            finally
            {
                if (!success)
                {
                    LastBindingError = error;
                    try { binding.Unbind(); }
                    catch (Exception exception) { LastBindingError += " Cleanup: " + exception.Message; }
                    runtime = null;
                    world = null;
                    error = LastBindingError;
                }
            }
        }

        internal void Unbind()
        {
            if (binding.IsBinding) { binding.Unbind(); return; }
            if (binding.IsUnbinding) return;
            try { binding.Unbind(); }
            catch (Exception exception) { LastBindingError = exception.Message; throw; }
            finally { runtime = null; world = null; }
        }

        private void OnDestroy()
        {
            destroyed = true;
            try { Unbind(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
