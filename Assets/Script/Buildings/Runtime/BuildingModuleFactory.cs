using System;
using System.Collections.Generic;

namespace Endfield.Buildings
{
    /// <summary>显式注册配置类型对应的运行模块构造器；未知类型拒绝创建。</summary>
    public sealed class BuildingModuleFactory
    {
        private readonly Dictionary<Type, Func<BuildingModuleEntry, IBuildingModule>> creators =
            new Dictionary<Type, Func<BuildingModuleEntry, IBuildingModule>>();

        public BuildingModuleFactory()
        {
            Register<InventoryModuleDefinition>((id, definition) =>
                new InventoryModule(id, definition.SlotCount, definition.MaximumItemsPerSlot));
            Register<PowerConsumerModuleDefinition>((id, definition) =>
                new PowerConsumerModule(id, definition.IdlePowerWatts, definition.WorkingPowerWatts,
                    definition.Priority));
            Register<ProductionModuleDefinition>((id, definition) => new ProductionModule(id, definition));
            Register<MiningModuleDefinition>((id, definition) => new MiningModule(id, definition));
            Register<LogisticsModuleDefinition>((id, definition) => new LogisticsModule(id, definition));
        }

        public void Register<T>(Func<string, T, IBuildingModule> creator) where T : BuildingModuleDefinition
        {
            if (creator == null)
            {
                throw new ArgumentNullException(nameof(creator));
            }

            creators.Add(typeof(T), entry => creator(entry.ModuleID, (T)entry.Definition));
        }

        public bool TryCreate(BuildingModuleEntry entry, out IBuildingModule module, out string error)
        {
            module = null;
            if (entry == null)
            {
                error = "Module entry is missing.";
                return false;
            }

            if (!entry.TryValidate(out error))
            {
                return false;
            }

            if (!creators.TryGetValue(entry.Definition.GetType(), out Func<BuildingModuleEntry, IBuildingModule> creator))
            {
                error = $"No runtime creator registered for {entry.Definition.GetType().Name}.";
                return false;
            }

            try
            {
                IBuildingModule candidate = creator(entry);
                if (candidate == null || candidate.IsInitialized || candidate.IsDisposed ||
                    candidate.Owner != null ||
                    !string.Equals(candidate.ModuleID, entry.ModuleID, StringComparison.Ordinal))
                {
                    // 不清理不符合契约的对象，以免破坏错误返回的其他建筑模块。
                    error = $"Creator for {entry.ModuleID} must return a fresh module with the matching ID.";
                    return false;
                }

                module = candidate;
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = $"Creating module {entry.ModuleID} failed: {exception.Message}";
                return false;
            }
        }
    }
}
