using System;

namespace Endfield.Buildings
{
    /// <summary>不可变物品数量。default 表示空槽，交易请求必须为非空数量。</summary>
    public readonly struct ItemStack
    {
        public string ItemID { get; }
        public int Quantity { get; }
        public bool IsEmpty => Quantity == 0;

        public ItemStack(string itemID, int quantity)
        {
            if (string.IsNullOrWhiteSpace(itemID))
            {
                throw new ArgumentException("Item ID cannot be empty.", nameof(itemID));
            }

            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity));
            }

            ItemID = itemID;
            Quantity = quantity;
        }
    }
}
