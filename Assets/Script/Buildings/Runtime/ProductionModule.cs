using System;
using System.Collections.Generic;
using Endfield.Production;

namespace Endfield.Buildings
{
    /// <summary>生产功能适配层：绑定同建筑库存和用电模块，持有独立生产过程。</summary>
    public sealed class ProductionModule : BuildingModule, IBuildingTickModule, IRecipeProductionModule
    {
        private readonly string inputID, outputID, powerID, initialRecipeID;
        private readonly Dictionary<string, ProductionRecipe> recipes = new Dictionary<string, ProductionRecipe>(StringComparer.Ordinal);
        private PowerConsumerModule power;
        private bool powerAvailable;

        public IReadOnlyList<ProductionRecipe> Recipes { get; }
        public ProductionProcess Process { get; private set; }
        public bool ProductionEnabled { get; private set; }
        public bool IsPowerAvailable => string.IsNullOrEmpty(powerID) || powerAvailable;
        public ProductionState State => IsDisposed ? ProductionState.Disposed :
            !IsInitialized ? ProductionState.Unavailable :
            !Owner.IsEnabled || !ProductionEnabled ? ProductionState.Paused :
            !IsPowerAvailable ? ProductionState.WaitingForPower : Process.State;

        public ProductionModule(string moduleID, ProductionModuleDefinition definition) : base(moduleID)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            ProductionRecipe[] snapshots = definition.CreateRecipeSnapshots();
            foreach (ProductionRecipe recipe in snapshots) recipes.Add(recipe.RecipeID, recipe);
            Recipes = Array.AsReadOnly(snapshots);
            inputID = definition.InputInventoryModuleID;
            outputID = definition.OutputInventoryModuleID;
            powerID = definition.PowerConsumerModuleID;
            initialRecipeID = definition.InitialRecipeID;
            ProductionEnabled = definition.AutoStart;
        }

        protected override void OnInitialize()
        {
            if (!Owner.TryGetModule(inputID, out InventoryModule input) ||
                !Owner.TryGetModule(outputID, out InventoryModule output))
                throw new InvalidOperationException("Production inventory dependency is missing or has the wrong type.");
            if (!string.IsNullOrEmpty(powerID) && !Owner.TryGetModule(powerID, out power))
                throw new InvalidOperationException("Production power dependency is missing or has the wrong type.");
            Process = new ProductionProcess(input.Inventory, output.Inventory);
            if (!string.IsNullOrEmpty(initialRecipeID)) Process.TrySelectRecipe(recipes[initialRecipeID]);
        }

        public bool TrySelectRecipe(string recipeID) => TrySelectRecipe(recipeID, out _);

        public bool TrySelectRecipe(string recipeID, out string error)
        {
            if (!CanChange()) { error = "生产模块不可用。"; return false; }
            ProductionRecipe recipe = null;
            if (recipeID != null && !recipes.TryGetValue(recipeID, out recipe))
            { error = "设备不支持该配方：" + recipeID; return false; }
            bool changed = Process.TrySelectRecipe(recipe, out error);
            if (changed) RefreshPowerRequest();
            return changed;
        }

        public bool TrySetProductionEnabled(bool enabled)
        {
            if (!CanChange()) return false;
            ProductionEnabled = enabled;
            RefreshPowerRequest();
            return true;
        }

        /// <summary>外部供电服务的接入口；默认无供电许可，不执行电网分配。</summary>
        public bool TrySetPowerAvailable(bool available)
        {
            if (!CanChange() || power == null) return false;
            powerAvailable = available;
            return true;
        }

        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds < 0 || double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            if (!CanChange() || deltaSeconds == 0) return;
            Process.Advance(deltaSeconds, Owner.IsEnabled && ProductionEnabled, IsPowerAvailable);
            RefreshPowerRequest();
        }

        protected override void OnDispose()
        {
            power?.TrySetWorking(false);
            Process?.Dispose();
        }

        private bool CanChange() => IsInitialized && !IsDisposed && Owner.IsReady;
        private void RefreshPowerRequest() => power?.TrySetWorking(
            Owner.IsEnabled && ProductionEnabled && Process.WantsToWork);
    }
}
