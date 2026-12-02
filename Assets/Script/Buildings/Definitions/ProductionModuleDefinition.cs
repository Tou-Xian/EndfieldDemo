using System;
using System.Collections.Generic;
using Endfield.Production;
using UnityEngine;

namespace Endfield.Buildings
{
    [CreateAssetMenu(fileName = "ProductionModule", menuName = "Endfield/Grid Building/Modules/Production")]
    public sealed class ProductionModuleDefinition : BuildingModuleDefinition
    {
        [SerializeField] private string inputInventoryModuleID = "input";
        [SerializeField] private string outputInventoryModuleID = "output";
        [Tooltip("可为空；配置后由外部供电系统明确授予生产许可。")]
        [SerializeField] private string powerConsumerModuleID;
        [SerializeField] private List<RecipeDefinition> recipes = new List<RecipeDefinition>();
        [Tooltip("可选。配置后校验配方已登记，且原料和产物都存在于物品目录中。")]
        [SerializeField] private RecipeCatalog recipeCatalog;
        [SerializeField] private string initialRecipeID;
        [SerializeField] private bool autoStart = true;

        public string InputInventoryModuleID => inputInventoryModuleID;
        public string OutputInventoryModuleID => outputInventoryModuleID;
        public string PowerConsumerModuleID => powerConsumerModuleID;
        public string InitialRecipeID => initialRecipeID;
        public bool AutoStart => autoStart;
        public RecipeCatalog RecipeCatalog => recipeCatalog;

        public override bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(inputInventoryModuleID) || string.IsNullOrWhiteSpace(outputInventoryModuleID))
            { error = "生产模块必须指定输入和输出库存 Module ID。"; return false; }
            if (recipes == null || recipes.Count == 0)
            { error = "生产模块至少需要一个配方。"; return false; }
            if (recipeCatalog != null && !recipeCatalog.TryValidate(out error)) return false;
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RecipeDefinition recipe in recipes)
            {
                if (recipe == null) { error = "配方引用不能为空。"; return false; }
                if (!recipe.TryValidate(out error)) return false;
                if (recipe.RequiresResourcePoint)
                { error = "资源点输入配方必须通过矿机模块绑定资源点。"; return false; }
                if (recipeCatalog != null && (!recipeCatalog.TryGetRecipe(recipe.RecipeID, out RecipeDefinition registered) || registered != recipe))
                { error = "设备配方未登记到配方目录：" + recipe.RecipeID; return false; }
                if (!ids.Add(recipe.RecipeID)) { error = "配方 ID 重复：" + recipe.RecipeID; return false; }
            }
            if (!string.IsNullOrEmpty(initialRecipeID) && !ids.Contains(initialRecipeID))
            { error = "初始配方不在支持列表中。"; return false; }
            error = null;
            return true;
        }

        public override bool TryValidateForBuilding(BuildingDefinition building, string moduleID, out string error)
        {
            if (!TryValidate(out error)) return false;
            if (!IsDependency<InventoryModuleDefinition>(building, inputInventoryModuleID) ||
                !IsDependency<InventoryModuleDefinition>(building, outputInventoryModuleID))
            { error = "生产模块输入或输出必须指向当前建筑的库存模块。"; return false; }
            building.TryGetModule(outputInventoryModuleID, out BuildingModuleEntry outputEntry);
            InventoryModuleDefinition outputDefinition = (InventoryModuleDefinition)outputEntry.Definition;
            if (!outputDefinition.TryValidate(out error)) return false;
            ItemInventory emptyOutput = new ItemInventory(outputDefinition.SlotCount, outputDefinition.MaximumItemsPerSlot);
            foreach (ProductionRecipe recipe in CreateRecipeSnapshots())
                if (!emptyOutput.CanInsertAll(recipe.Outputs))
                { error = "输出库存无法容纳配方的一个完整批次：" + recipe.RecipeID; return false; }
            if (!string.IsNullOrEmpty(powerConsumerModuleID))
            {
                if (!IsDependency<PowerConsumerModuleDefinition>(building, powerConsumerModuleID))
                { error = "生产模块的供电引用必须指向当前建筑的耗电模块。"; return false; }
                foreach (BuildingModuleEntry entry in building.Modules)
                {
                    if (entry.ModuleID != moduleID && entry.Definition is ProductionModuleDefinition other &&
                        string.Equals(other.PowerConsumerModuleID, powerConsumerModuleID, StringComparison.Ordinal))
                    { error = "多个生产模块需要分别绑定耗电模块，避免覆盖工作请求。"; return false; }
                }
            }
            error = null;
            return true;
        }

        public ProductionRecipe[] CreateRecipeSnapshots()
        {
            if (!TryValidate(out string error)) throw new InvalidOperationException(error);
            ProductionRecipe[] snapshots = new ProductionRecipe[recipes.Count];
            for (int i = 0; i < snapshots.Length; i++)
                if (!recipes[i].TryCreateRecipe(out snapshots[i], out error)) throw new InvalidOperationException(error);
            return snapshots;
        }

        private static bool IsDependency<T>(BuildingDefinition building, string id) where T : BuildingModuleDefinition
            => building != null && building.TryGetModule(id, out BuildingModuleEntry entry) && entry.Definition is T;
    }
}
