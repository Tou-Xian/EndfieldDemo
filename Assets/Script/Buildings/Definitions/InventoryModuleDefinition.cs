using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 库存固定参数；此资产不保存实际物品或数量。
    /// </summary>
    [CreateAssetMenu(fileName = "InventoryModule", menuName = "Endfield/Grid Building/Modules/Inventory")]
    public sealed class InventoryModuleDefinition : BuildingModuleDefinition
    {
        [SerializeField, Min(1)] private int slotCount = 16;
        [Tooltip("每格物品数量上限。接入物品定义后，还应受物品自身堆叠上限限制。")]
        [SerializeField, Min(1)] private int maximumItemsPerSlot = 100;

        public int SlotCount => slotCount;
        public int MaximumItemsPerSlot => maximumItemsPerSlot;

        public override bool TryValidate(out string error)
        {
            if (slotCount <= 0 || maximumItemsPerSlot <= 0)
            {
                error = "库存槽位数和每格数量上限必须为正数。";
                return false;
            }

            error = null;
            return true;
        }
    }
}
