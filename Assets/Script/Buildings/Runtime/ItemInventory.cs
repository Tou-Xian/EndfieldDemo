using System;
using System.Collections.Generic;

namespace Endfield.Buildings
{
    /// <summary>
    /// 纯 C# 槽位库存。交易在独立快照上规划，全部成功才提交。
    /// 所有访问应在同一逻辑线程执行；关闭后保留只读内容，拒绝新交易。
    /// </summary>
    public sealed class ItemInventory : IDisposable
    {
        private readonly ItemStack[] slots;
        private readonly IReadOnlyList<ItemStack> slotsView;

        public int SlotCount => slots.Length;
        public int MaximumItemsPerSlot { get; }
        public bool IsDisposed { get; private set; }
        public IReadOnlyList<ItemStack> Slots => slotsView;

        public ItemInventory(int slotCount, int maximumItemsPerSlot)
        {
            if (slotCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(slotCount));
            }

            if (maximumItemsPerSlot <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumItemsPerSlot));
            }

            slots = new ItemStack[slotCount];
            slotsView = Array.AsReadOnly(slots);
            MaximumItemsPerSlot = maximumItemsPerSlot;
        }

        public long GetCount(string itemID)
        {
            long count = 0;

            foreach (ItemStack stack in slots)
            {
                if (!stack.IsEmpty && string.Equals(stack.ItemID, itemID, StringComparison.Ordinal))
                {
                    count += stack.Quantity;
                }
            }

            return count;
        }

        /// <summary>Capacity for this item across matching and empty slots, without modifying storage.</summary>
        public long GetInsertCapacity(string itemID)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(itemID)) return 0;
            long capacity = 0;
            foreach (ItemStack stack in slots)
                if (stack.IsEmpty) capacity += MaximumItemsPerSlot;
                else if (string.Equals(stack.ItemID, itemID, StringComparison.Ordinal))
                    capacity += MaximumItemsPerSlot - stack.Quantity;
            return capacity;
        }

        public IReadOnlyList<ItemStack> GetSnapshot()
        {
            return Array.AsReadOnly((ItemStack[])slots.Clone());
        }

        public bool TryInsert(string itemID, int quantity)
        {
            return IsRequestValid(itemID, quantity) &&
                TryInsertAll(new[] { new ItemStack(itemID, quantity) });
        }

        public bool TryTake(string itemID, int quantity)
        {
            return IsRequestValid(itemID, quantity) &&
                TryTakeAll(new[] { new ItemStack(itemID, quantity) });
        }

        public bool CanInsertAll(IReadOnlyList<ItemStack> items)
        {
            return TryPlan(items, true, out _);
        }

        public bool CanTakeAll(IReadOnlyList<ItemStack> items)
        {
            return TryPlan(items, false, out _);
        }

        public bool TryInsertAll(IReadOnlyList<ItemStack> items)
        {
            if (!TryPlan(items, true, out ItemStack[] planned))
            {
                return false;
            }

            Array.Copy(planned, slots, slots.Length);
            return true;
        }

        public bool TryTakeAll(IReadOnlyList<ItemStack> items)
        {
            if (!TryPlan(items, false, out ItemStack[] planned))
            {
                return false;
            }

            Array.Copy(planned, slots, slots.Length);
            return true;
        }

        public bool TryTransferTo(ItemInventory destination, string itemID, int quantity)
        {
            return IsRequestValid(itemID, quantity) &&
                TryTransferTo(destination, new[] { new ItemStack(itemID, quantity) });
        }

        /// <summary>源库存扣除和目标库存插入一次提交，失败时两边均保持原状。</summary>
        public bool TryTransferTo(ItemInventory destination, IReadOnlyList<ItemStack> items)
        {
            if (destination == null || ReferenceEquals(destination, this) ||
                !TryPlan(items, false, out ItemStack[] sourcePlan) ||
                !destination.TryPlan(items, true, out ItemStack[] destinationPlan))
            {
                return false;
            }

            // 规划与提交之间不调用外部代码，两个库存按同一逻辑线程原子修改。
            Array.Copy(sourcePlan, slots, slots.Length);
            Array.Copy(destinationPlan, destination.slots, destination.slots.Length);
            return true;
        }

        public void Dispose()
        {
            IsDisposed = true;
        }

        private bool TryPlan(IReadOnlyList<ItemStack> items, bool insert, out ItemStack[] planned)
        {
            planned = null;

            if (IsDisposed || items == null)
            {
                return false;
            }

            ItemStack[] candidate = (ItemStack[])slots.Clone();

            foreach (ItemStack item in items)
            {
                if (!IsRequestValid(item.ItemID, item.Quantity) ||
                    !(insert ? Insert(candidate, item) : Take(candidate, item)))
                {
                    return false;
                }
            }

            planned = candidate;
            return true;
        }

        private bool Insert(ItemStack[] candidate, ItemStack item)
        {
            int remaining = item.Quantity;

            // 先补满同类物品，再使用空槽，保持稳定的槽位顺序。
            for (int pass = 0; pass < 2 && remaining > 0; pass++)
            {
                for (int i = 0; i < candidate.Length && remaining > 0; i++)
                {
                    ItemStack stack = candidate[i];
                    if (pass == 0 ? stack.IsEmpty ||
                            !string.Equals(stack.ItemID, item.ItemID, StringComparison.Ordinal)
                        : !stack.IsEmpty)
                    {
                        continue;
                    }

                    int moved = Math.Min(remaining, MaximumItemsPerSlot - stack.Quantity);
                    if (moved > 0)
                    {
                        candidate[i] = new ItemStack(item.ItemID, stack.Quantity + moved);
                        remaining -= moved;
                    }
                }
            }

            return remaining == 0;
        }

        private static bool Take(ItemStack[] candidate, ItemStack item)
        {
            int remaining = item.Quantity;

            for (int i = 0; i < candidate.Length && remaining > 0; i++)
            {
                ItemStack stack = candidate[i];
                if (stack.IsEmpty || !string.Equals(stack.ItemID, item.ItemID, StringComparison.Ordinal))
                {
                    continue;
                }

                int moved = Math.Min(remaining, stack.Quantity);
                candidate[i] = moved == stack.Quantity
                    ? default
                    : new ItemStack(stack.ItemID, stack.Quantity - moved);
                remaining -= moved;
            }

            return remaining == 0;
        }

        private static bool IsRequestValid(string itemID, int quantity)
        {
            return !string.IsNullOrWhiteSpace(itemID) && quantity > 0;
        }
    }
}
