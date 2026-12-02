using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endfield.Buildings
{
    public enum ItemPortDirection { Input, Output }

    [Serializable]
    public sealed class ItemPortDefinition
    {
        [SerializeField] private string portID;
        [SerializeField] private ItemPortDirection direction;
        [SerializeField] private Vector3 localPosition;
        [SerializeField] private Vector3 outwardDirection;
        [SerializeField] private string inventoryModuleID;
        [SerializeField] private string recipeModuleID;
        [SerializeField] private string filterItemID;
        [SerializeField, Min(1)] private int bufferedBatches = 2;
        public string PortID => portID;
        public ItemPortDirection Direction => direction;
        public Vector3 LocalPosition => localPosition;
        public Vector3 OutwardDirection => outwardDirection;
        public string InventoryModuleID => inventoryModuleID;
        public string RecipeModuleID => recipeModuleID;
        public string FilterItemID => filterItemID;
        public int BufferedBatches => bufferedBatches;

        public ItemPortDefinition(string id, ItemPortDirection direction, Vector3 position, Vector3 outward,
            string inventoryID, string recipeID = null, string filter = null, int bufferedBatches = 2)
        {
            portID = id; this.direction = direction; localPosition = position; outwardDirection = outward;
            inventoryModuleID = inventoryID; recipeModuleID = recipeID; filterItemID = filter;
            this.bufferedBatches = bufferedBatches;
        }

        internal ItemPortDefinition Copy() => new ItemPortDefinition(portID, direction, localPosition,
            outwardDirection, inventoryModuleID, recipeModuleID, filterItemID, bufferedBatches);

        internal bool IsValid => !string.IsNullOrWhiteSpace(portID) && Enum.IsDefined(typeof(ItemPortDirection), direction) &&
            Finite(localPosition) && Finite(outwardDirection) && Mathf.Abs(outwardDirection.sqrMagnitude - 1) < .001f &&
            Mathf.Abs(outwardDirection.y) < .001f && bufferedBatches > 0;
        internal static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    [CreateAssetMenu(fileName = "LogisticsModule", menuName = "Endfield/Grid Building/Modules/Logistics")]
    public sealed class LogisticsModuleDefinition : BuildingModuleDefinition
    {
        [SerializeField] private List<ItemPortDefinition> ports = new List<ItemPortDefinition>();
        [SerializeField] private bool isConveyor;
        [Tooltip("仓库存取口直接使用基线库存，不创建副本。接口从此配置生成。")]
        [SerializeField] private WarehouseAccessDefinition warehouseAccess;
        public IReadOnlyList<ItemPortDefinition> Ports => ports == null ? Array.Empty<ItemPortDefinition>() : ports.AsReadOnly();
        public bool IsConveyor => isConveyor;
        public WarehouseAccessDefinition WarehouseAccess => warehouseAccess;

        public override bool TryValidate(out string error)
        {
            error = null;
            if (ports == null || (ports.Count == 0 && warehouseAccess == null))
            { error = "物流模块需要端口或仓库接口配置。"; return false; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in ports)
                if (p == null || !p.IsValid || !ids.Add(p.PortID) || string.IsNullOrWhiteSpace(p.InventoryModuleID))
                { error = "物流端口的 ID、位置、方向或库存引用无效。"; return false; }
            if (warehouseAccess != null)
            {
                // 不调用 WarehouseAccess.TryValidate，避免其建筑校验递归回到本模块。
                if (isConveyor || ports.Count != 0 || warehouseAccess.Building == null ||
                    !Enum.IsDefined(typeof(WarehouseAccessRole), warehouseAccess.Role) ||
                    string.IsNullOrWhiteSpace(warehouseAccess.StorageModuleID) ||
                    (warehouseAccess.RequiresBaseline && warehouseAccess.RequiredBaseline == null))
                { error = "仓库接口配置无效，或与普通端口重复配置。"; return false; }
                if (!warehouseAccess.TryValidateStructure(out error)) return false;
            }
            if (isConveyor && (ports.Count != 2 || ports[0].Direction == ports[1].Direction ||
                ports[0].InventoryModuleID != ports[1].InventoryModuleID))
            { error = "直线传送带需要共用单物品缓冲的一个入口与一个出口。"; return false; }
            return true;
        }

        public override bool TryValidateForBuilding(BuildingDefinition building, string moduleID, out string error)
        {
            if (!TryValidate(out error)) return false;
            foreach (var entry in building.Modules)
                if (entry.ModuleID != moduleID && entry.Definition is LogisticsModuleDefinition)
                { error = "每座建筑只允许一个物流模块。"; return false; }
            foreach (var p in ports)
            {
                if (!building.TryGetModule(p.InventoryModuleID, out var entry) || !(entry.Definition is InventoryModuleDefinition inv))
                { error = "物流端口必须引用当前建筑的库存模块。"; return false; }
                if (isConveyor && (inv.SlotCount != 1 || inv.MaximumItemsPerSlot != 1))
                { error = "传送带缓冲必须为一格、一个物品。"; return false; }
                if (!string.IsNullOrEmpty(p.RecipeModuleID) &&
                    (!building.TryGetModule(p.RecipeModuleID, out var recipe) ||
                     !(recipe.Definition is ProductionModuleDefinition production) ||
                     production.InputInventoryModuleID != p.InventoryModuleID || p.Direction != ItemPortDirection.Input))
                { error = "配方过滤端口必须引用对应的生产输入库存。"; return false; }
            }
            if (warehouseAccess != null && warehouseAccess.Building != building)
            { error = "仓库物流配置必须属于当前建筑。"; return false; }
            if (warehouseAccess != null && !warehouseAccess.RequiresBaseline &&
                (!building.TryGetModule(warehouseAccess.StorageModuleID, out var storage) || !(storage.Definition is InventoryModuleDefinition)))
            { error = "仓库基线缺少 storage 库存模块。"; return false; }
            return true;
        }
    }
}
