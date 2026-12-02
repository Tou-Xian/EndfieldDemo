namespace Endfield.Buildings
{
    /// <summary>每座建筑独立持有库存；容量在创建时从共享配置复制。</summary>
    public sealed class InventoryModule : BuildingModule
    {
        public ItemInventory Inventory { get; }

        public InventoryModule(string moduleID, int slotCount, int maximumItemsPerSlot)
            : base(moduleID)
        {
            Inventory = new ItemInventory(slotCount, maximumItemsPerSlot);
        }

        protected override void OnDispose()
        {
            Inventory.Dispose();
        }
    }
}
