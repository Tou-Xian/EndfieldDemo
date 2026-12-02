using System;
using Endfield.Resources;
using Endfield.Production;
using System.Collections.Generic;

namespace Endfield.Buildings
{
    public enum MiningState
    {
        Unavailable, Working, Paused, WaitingForResource, ResourceDisabled,
        OutputFull, WaitingForPower, Disposed
    }

    /// <summary>管理资源点输入绑定；生产计时和成品交付复用通用配方过程。</summary>
    public sealed class MiningModule : BuildingModule, IBuildingTickModule, IRecipeResourceInput, IRecipeProductionModule
    {
        private readonly string resourceID, outputItemID, outputID, powerID;
        private readonly int quantity;
        private ResourcePointRegistry resources;
        private ResourcePointInstanceData point;
        private InventoryModule output;
        private PowerConsumerModule power;
        private bool powerAvailable;

        public bool CollectionEnabled { get; private set; }
        public ProductionRecipe Recipe { get; }
        public IReadOnlyList<ProductionRecipe> Recipes { get; }
        public ProductionProcess Process { get; private set; }
        public double ProgressSeconds => Process?.ElapsedSeconds ?? 0;
        public double Progress01 => Process?.Progress01 ?? 0;
        public long TotalCollected => Process == null ? 0 : Process.CompletedBatches > long.MaxValue / quantity
            ? long.MaxValue : Process.CompletedBatches * quantity;
        public bool ProductionEnabled => CollectionEnabled;
        public string OutputItemID => outputItemID;
        public ResourcePointInstanceData ResourcePoint => IsBound ? point : null;
        private bool IsBound => Owner != null && resources != null && resources.Contains(point) &&
            point.BoundBuildingInstanceID == Owner.InstanceID;
        private bool CanChange => IsInitialized && !IsDisposed && Owner != null && Owner.IsReady;

        public MiningState State => IsDisposed ? MiningState.Disposed :
            !CanChange || output == null || output.Inventory.IsDisposed ? MiningState.Unavailable :
            !Owner.IsEnabled || !CollectionEnabled ? MiningState.Paused :
            !IsBound ? MiningState.WaitingForResource :
            !point.IsEnabled ? MiningState.ResourceDisabled :
            !string.IsNullOrEmpty(powerID) && !powerAvailable ? MiningState.WaitingForPower :
            Process.HasPendingOutputs && !output.Inventory.CanInsertAll(Recipe.Outputs) ? MiningState.OutputFull : MiningState.Working;

        ProductionState IRecipeProductionModule.State => IsDisposed ? ProductionState.Disposed :
            State == MiningState.Unavailable ? ProductionState.Unavailable :
            State == MiningState.Paused ? ProductionState.Paused :
            State == MiningState.WaitingForResource || State == MiningState.ResourceDisabled ? ProductionState.WaitingForResource :
            State == MiningState.WaitingForPower ? ProductionState.WaitingForPower :
            State == MiningState.OutputFull ? ProductionState.OutputBlocked : Process.State;

        bool IRecipeResourceInput.IsAvailable(string requiredResourceID) => CanChange && IsBound && point.IsEnabled &&
            string.Equals(point.ResourceID, requiredResourceID, StringComparison.Ordinal);

        public MiningModule(string moduleID, MiningModuleDefinition definition) : base(moduleID)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!definition.TryValidate(out string error)) throw new ArgumentException(error, nameof(definition));
            Recipe = definition.CreateRecipeSnapshot();
            Recipes = Array.AsReadOnly(new[] { Recipe });
            resourceID = Recipe.ResourceInputID;
            outputItemID = Recipe.Outputs[0].ItemID;
            outputID = definition.OutputInventoryModuleID;
            powerID = definition.PowerConsumerModuleID;
            quantity = Recipe.Outputs[0].Quantity;
            CollectionEnabled = definition.AutoStart;
        }

        protected override void OnInitialize()
        {
            resources = Owner.ResourcePoints;
            if (resources == null || !Owner.TryGetModule(outputID, out output))
                throw new InvalidOperationException("Mining resource registry or output inventory is unavailable.");
            if (!string.IsNullOrEmpty(powerID) && !Owner.TryGetModule(powerID, out power))
                throw new InvalidOperationException("Mining power consumer is unavailable.");
            if (!Acquire()) throw new InvalidOperationException("Mining requires an enabled, matching, unoccupied resource point at its anchor cell.");
            Process = new ProductionProcess(null, output.Inventory, this);
            if (!Process.TrySelectRecipe(Recipe, out string error)) throw new InvalidOperationException(error);
        }

        private bool Acquire() => resources.TryAcquire(Owner.Instance.DomainID, Owner.Instance.Origin,
            resourceID, outputItemID, Owner.InstanceID, out point);

        public bool TrySetCollectionEnabled(bool enabled)
        {
            if (!CanChange) return false;
            CollectionEnabled = enabled;
            RefreshPowerRequest();
            return true;
        }

        public bool TrySetProductionEnabled(bool enabled) => TrySetCollectionEnabled(enabled);

        public bool TrySelectRecipe(string recipeID, out string error)
        {
            if (!CanChange) { error = "矿机运行模块不可用。"; return false; }
            if (!string.Equals(recipeID, Recipe.RecipeID, StringComparison.Ordinal))
            { error = "矿机仅支持其资源点采集配方。"; return false; }
            bool changed = Process.TrySelectRecipe(Recipe, out error);
            if (changed) RefreshPowerRequest();
            return changed;
        }

        public bool TrySetPowerAvailable(bool available)
        {
            if (!CanChange || power == null) return false;
            powerAvailable = available;
            RefreshPowerRequest();
            return true;
        }

        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds < 0 || double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds))
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            if (!CanChange || deltaSeconds == 0) return;
            if (!IsBound)
            {
                point?.TryUnbind(Owner.InstanceID);
                point = null;
                Acquire();
            }
            Process.Advance(deltaSeconds, Owner.IsEnabled && CollectionEnabled,
                string.IsNullOrEmpty(powerID) || powerAvailable);
            RefreshPowerRequest();
        }

        private void RefreshPowerRequest() => power?.TrySetWorking(State == MiningState.Working);

        protected override void OnDispose()
        {
            power?.TrySetWorking(false);
            if (point != null && Owner != null) point.TryUnbind(Owner.InstanceID);
            point = null;
            Process?.Dispose();
        }
    }
}
