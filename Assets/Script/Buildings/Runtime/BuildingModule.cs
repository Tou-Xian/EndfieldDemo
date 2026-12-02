using System;

namespace Endfield.Buildings
{
    /// <summary>公共模块生命周期。初始化失败的模块同样会收到 Dispose。</summary>
    public abstract class BuildingModule : IBuildingModule
    {
        public string ModuleID { get; }
        public BuildingRuntime Owner { get; private set; }
        public bool IsInitialized { get; private set; }
        public bool IsDisposed { get; private set; }

        protected BuildingModule(string moduleID)
        {
            if (string.IsNullOrWhiteSpace(moduleID))
            {
                throw new ArgumentException("Module ID cannot be empty.", nameof(moduleID));
            }

            ModuleID = moduleID;
        }

        public void Initialize(BuildingRuntime owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (IsDisposed || Owner != null)
            {
                throw new InvalidOperationException("A module can only be initialized once.");
            }

            if (!owner.TryGetModule(ModuleID, out IBuildingModule registered) || !ReferenceEquals(registered, this))
            {
                throw new InvalidOperationException("The module must belong to the runtime before initialization.");
            }

            Owner = owner;
            OnInitialize();
            if (IsDisposed)
            {
                throw new InvalidOperationException("The module was disposed during initialization.");
            }
            IsInitialized = true;
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            IsDisposed = true;
            IsInitialized = false;
            try
            {
                OnDispose();
            }
            finally
            {
                Owner = null;
            }
        }

        protected virtual void OnInitialize() { }
        protected virtual void OnDispose() { }
    }
}
