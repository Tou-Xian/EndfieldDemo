using System;
using Endfield.Resources;
using Endfield.Production;
using UnityEngine;

namespace Endfield.Buildings
{
    [CreateAssetMenu(fileName = "MiningModule", menuName = "Endfield/Grid Building/Modules/Mining")]
    public sealed class MiningModuleDefinition : BuildingModuleDefinition
    {
        [SerializeField] private RecipeDefinition recipe;
        [SerializeField] private RecipeCatalog recipeCatalog;
        // 保留旧资产字段；新设备通过独立配方配置资源、周期和产量。
        [SerializeField, HideInInspector] private ResourceDefinition resource;
        [SerializeField] private string outputInventoryModuleID = "output";
        [SerializeField, HideInInspector, Min(.001f)] private float durationSeconds = 2f;
        [SerializeField, HideInInspector, Min(1)] private int quantityPerCycle = 1;
        [SerializeField] private bool autoStart = true;
        [Tooltip("Optional. A configured power consumer requires an explicit external power grant.")]
        [SerializeField] private string powerConsumerModuleID;

        public RecipeDefinition Recipe => recipe;
        public RecipeCatalog RecipeCatalog => recipeCatalog;
        public ResourceDefinition Resource => recipe != null ? recipe.ResourceInput : resource;
        public string OutputInventoryModuleID => outputInventoryModuleID;
        public float DurationSeconds => recipe != null ? recipe.DurationSeconds : durationSeconds;
        public int QuantityPerCycle => recipe != null && recipe.TryCreateRecipe(out ProductionRecipe snapshot, out _)
            ? snapshot.Outputs[0].Quantity : quantityPerCycle;
        public bool AutoStart => autoStart;
        public string PowerConsumerModuleID => powerConsumerModuleID;

        public override bool TryValidate(out string error)
        {
            if (recipe != null)
            {
                if (!recipe.TryCreateRecipe(out ProductionRecipe snapshot, out error)) return false;
                if (!snapshot.RequiresResourcePoint || snapshot.Inputs.Count != 0 || snapshot.Outputs.Count != 1)
                { error = "矿机配方必须包含资源点输入、一个矿物输出且不消耗库存物品。"; return false; }
                if (recipeCatalog != null)
                {
                    if (!recipeCatalog.TryValidate(out error)) return false;
                    if (!recipeCatalog.TryGetRecipe(recipe.RecipeID, out RecipeDefinition registered) || registered != recipe)
                    { error = "采集配方未登记到配方目录。"; return false; }
                }
            }
            if (Resource == null) { error = "Mining requires a resource input recipe or a legacy resource definition."; return false; }
            if (!Resource.TryValidate(out error)) return false;
            if (string.IsNullOrWhiteSpace(outputInventoryModuleID))
            { error = "Mining requires an output inventory module ID."; return false; }
            if (float.IsNaN(DurationSeconds) || float.IsInfinity(DurationSeconds) || DurationSeconds < .001f || QuantityPerCycle <= 0)
            { error = "Mining duration and yield must be finite positive values."; return false; }
            error = null;
            return true;
        }

        public ProductionRecipe CreateRecipeSnapshot()
        {
            if (!TryValidate(out string error)) throw new InvalidOperationException(error);
            if (recipe != null)
            {
                if (!recipe.TryCreateRecipe(out ProductionRecipe snapshot, out error)) throw new InvalidOperationException(error);
                return snapshot;
            }
            return new ProductionRecipe("mine_" + resource.ResourceID, durationSeconds,
                Array.Empty<ItemStack>(), new[] { new ItemStack(resource.OutputItemID, quantityPerCycle) },
                resource.ResourceID, resource.DisplayName + "采集", resource.DisplayName);
        }

        public override bool TryValidateForBuilding(BuildingDefinition building, string moduleID, out string error)
        {
            if (!building.TryGetModule(outputInventoryModuleID, out BuildingModuleEntry output) ||
                !(output.Definition is InventoryModuleDefinition inventory))
            { error = "Mining output must refer to an inventory on this building."; return false; }
            if ((long)inventory.SlotCount * inventory.MaximumItemsPerSlot < QuantityPerCycle)
            { error = "One mining batch must fit in the output inventory."; return false; }
            if (!string.IsNullOrEmpty(powerConsumerModuleID) &&
                (!building.TryGetModule(powerConsumerModuleID, out BuildingModuleEntry power) ||
                 !(power.Definition is PowerConsumerModuleDefinition)))
            { error = "Mining power must refer to a power consumer on this building."; return false; }
            foreach (BuildingModuleEntry entry in building.Modules)
            {
                if (entry.ModuleID == moduleID) continue;
                if (entry.Definition is MiningModuleDefinition)
                { error = "One building may only have one mining module."; return false; }
                if (!string.IsNullOrEmpty(powerConsumerModuleID) && entry.Definition is ProductionModuleDefinition production &&
                    string.Equals(production.PowerConsumerModuleID, powerConsumerModuleID, StringComparison.Ordinal))
                { error = "Mining and production require separate power consumers."; return false; }
            }
            error = null;
            return true;
        }
    }
}
