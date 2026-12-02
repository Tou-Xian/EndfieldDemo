using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Endfield.Production;
using UnityEngine;

namespace Endfield.Buildings
{
    public sealed class LogisticsConnection
    {
        public LogisticsModule Source { get; }
        public ItemPortDefinition Output { get; }
        public LogisticsModule Target { get; }
        public ItemPortDefinition Input { get; }
        internal LogisticsConnection(LogisticsModule source, ItemPortDefinition output, LogisticsModule target, ItemPortDefinition input)
        { Source = source; Output = output; Target = target; Input = input; }
    }

    /// <summary>主线程物流；拓扑只在建筑增删时重建，运行阶段不依赖场景模型。</summary>
    public sealed class LogisticsService
    {
        private readonly SortedDictionary<int, LogisticsModule> modules = new SortedDictionary<int, LogisticsModule>();
        private readonly List<LogisticsConnection> connections = new List<LogisticsConnection>();
        private readonly Dictionary<string, long> recovered = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<ItemInventory, int> itemCursors = new Dictionary<ItemInventory, int>();
        private int cursor;
        private bool advancing;
        public IReadOnlyList<LogisticsConnection> Connections { get; }
        public IReadOnlyDictionary<int, LogisticsModule> Modules { get; }
        public IReadOnlyDictionary<string, long> RecoveredItems { get; }
        public long TransferredUnits { get; private set; }
        public LogisticsService()
        {
            Connections = connections.AsReadOnly();
            Modules = new ReadOnlyDictionary<int, LogisticsModule>(modules);
            RecoveredItems = new ReadOnlyDictionary<string, long>(recovered);
        }

        internal void Register(BuildingRuntime runtime, Pose pose)
        {
            foreach (var entry in runtime.Modules)
                if (entry.Value is LogisticsModule module)
                { module.Pose = pose; modules.Add(runtime.InstanceID, module); break; }
            RebuildConnections();
        }

        internal void Unregister(BuildingRuntime runtime, bool recover)
        {
            if (runtime == null) return;
            modules.Remove(runtime.InstanceID);
            var processes = new HashSet<ProductionProcess>();
            foreach (var pair in runtime.Modules)
            {
                if (pair.Value is InventoryModule inventory)
                {
                    itemCursors.Remove(inventory.Inventory);
                    if (recover) foreach (var stack in inventory.Inventory.Slots) Recover(stack);
                }
                if (recover && pair.Value is IRecipeProductionModule producer && producer.Process != null &&
                    processes.Add(producer.Process))
                    foreach (var stack in producer.Process.HasPendingOutputs ? producer.Process.PendingOutputs : producer.Process.CommittedInputs) Recover(stack);
            }
            RebuildConnections();
        }

        private void Recover(ItemStack stack)
        {
            if (stack.IsEmpty) return;
            recovered.TryGetValue(stack.ItemID, out long count);
            recovered[stack.ItemID] = checked(count + stack.Quantity);
        }

        public bool TryCollectRecovered(ItemInventory destination, string itemID, int quantity)
        {
            if (advancing || destination == null || quantity <= 0 || itemID == null ||
                !recovered.TryGetValue(itemID, out long count) || count < quantity || !destination.TryInsert(itemID, quantity)) return false;
            if (count == quantity) recovered.Remove(itemID); else recovered[itemID] = count - quantity;
            return true;
        }

        public bool TryGetInventory(int buildingID, string portID, out ItemInventory inventory)
        {
            inventory = null;
            if (!modules.TryGetValue(buildingID, out var module)) return false;
            foreach (var p in module.Ports) if (p.PortID == portID) return Resolve(module, p, out inventory);
            return false;
        }

        private bool Resolve(LogisticsModule module, ItemPortDefinition port, out ItemInventory inventory)
        {
            inventory = null;
            if (module.IsDisposed || module.Owner == null || !module.Owner.IsEnabled) return false;
            BuildingRuntime owner = module.Owner;
            string inventoryID = port.InventoryModuleID;
            if (module.IsWarehouse)
            {
                if (!modules.TryGetValue(module.BoundWarehouseInstanceID, out var baseline) ||
                    baseline.IsDisposed || baseline.Owner == null || !baseline.Owner.IsEnabled) return false;
                owner = baseline.Owner; inventoryID = module.StorageModuleID;
            }
            if (!owner.TryGetModule(inventoryID, out InventoryModule storage) || storage.Inventory.IsDisposed) return false;
            inventory = storage.Inventory; return true;
        }

        public void RebuildConnections()
        {
            if (advancing) throw new InvalidOperationException("Cannot change logistics topology during a tick.");
            connections.Clear();
            var claimed = new Dictionary<string, List<LogisticsModule>>(StringComparer.Ordinal);
            var candidates = new Dictionary<LogisticsModule, List<KeyValuePair<LogisticsModule, WarehouseDock>>>();
            foreach (var entry in modules)
            {
                var access = entry.Value;
                access.BoundWarehouseInstanceID = 0; access.BoundDockID = null;
                if (access.IsDisposed || access.Owner == null) continue;
                if (!access.IsWarehouse) continue;
                if (access.WarehouseRole == WarehouseAccessRole.Baseline)
                { access.BoundWarehouseInstanceID = entry.Key; access.BindingStatus = "仓库基线"; continue; }
                var matches = new List<KeyValuePair<LogisticsModule, WarehouseDock>>();
                candidates.Add(access, matches);
                foreach (var other in modules.Values)
                {
                    if (other.IsDisposed || other.Owner == null || !other.IsWarehouse || other.WarehouseRole != WarehouseAccessRole.Baseline ||
                        other.Owner.Definition.BuildingID != access.RequiredBaselineID || !SameDomain(access, other)) continue;
                    foreach (var a in access.Docks) foreach (var b in other.Docks)
                        if (Mathf.Abs(a.Width - b.Width) < .001f &&
                            Matches(access, a.Position, a.Direction, other, b.Position, b.Direction))
                        {
                            matches.Add(new KeyValuePair<LogisticsModule, WarehouseDock>(other, b));
                            string key = other.Owner.InstanceID + ":" + b.ID;
                            if (!claimed.TryGetValue(key, out var list)) claimed.Add(key, list = new List<LogisticsModule>());
                            list.Add(access);
                        }
                }
            }
            foreach (var entry in candidates)
            {
                var access = entry.Key; var matches = entry.Value;
                access.BindingStatus = matches.Count == 0 ? "未连接仓库" : "仓库接口连接冲突";
                if (matches.Count != 1) continue;
                var match = matches[0]; string key = match.Key.Owner.InstanceID + ":" + match.Value.ID;
                if (claimed[key].Count != 1) continue;
                access.BoundWarehouseInstanceID = match.Key.Owner.InstanceID;
                access.BoundDockID = match.Value.ID; access.BindingStatus = "已连接仓库";
            }
            var possible = new List<LogisticsConnection>();
            var counts = new Dictionary<ItemPortDefinition, int>();
            foreach (var a in modules.Values) foreach (var output in a.Ports)
            {
                if (a.IsDisposed || a.Owner == null || output.Direction != ItemPortDirection.Output) continue;
                foreach (var b in modules.Values)
                {
                    if (b.IsDisposed || b.Owner == null || a == b || !SameDomain(a, b)) continue;
                    foreach (var input in b.Ports)
                        if (input.Direction == ItemPortDirection.Input &&
                            Matches(a, output.LocalPosition, output.OutwardDirection, b, input.LocalPosition, input.OutwardDirection))
                        {
                            possible.Add(new LogisticsConnection(a, output, b, input));
                            counts.TryGetValue(output, out int n); counts[output] = n + 1;
                            counts.TryGetValue(input, out n); counts[input] = n + 1;
                        }
                }
            }
            foreach (var c in possible) if (counts[c.Output] == 1 && counts[c.Input] == 1) connections.Add(c);
            cursor = connections.Count == 0 ? 0 : cursor % connections.Count;
        }

        private static bool SameDomain(LogisticsModule a, LogisticsModule b) =>
            a.Owner.Instance.DomainID == b.Owner.Instance.DomainID;
        private static bool Matches(LogisticsModule a, Vector3 pa, Vector3 da, LogisticsModule b, Vector3 pb, Vector3 db) =>
            (a.Position(pa) - b.Position(pb)).sqrMagnitude <= .06f * .06f &&
            Vector3.Dot(a.Direction(da), b.Direction(db)) < -.999f;

        internal void Advance(double delta)
        {
            if (advancing) throw new InvalidOperationException("Recursive logistics simulation.");
            advancing = true;
            try
            {
                foreach (var m in modules.Values) m.Advance(delta);
                // 每个实际库存共用起始额度；新收到的物品本步不能再次转发。
                var budget = new Dictionary<ItemInventory, Dictionary<string, long>>();
                foreach (var c in connections)
                    if (Resolve(c.Source, c.Output, out var inv) && !budget.ContainsKey(inv))
                    {
                        var counts = new Dictionary<string, long>(StringComparer.Ordinal); budget.Add(inv, counts);
                        foreach (var s in inv.Slots) if (!s.IsEmpty)
                        { counts.TryGetValue(s.ItemID, out long n); counts[s.ItemID] = n + s.Quantity; }
                    }
                var used = new HashSet<LogisticsConnection>();
                // 多轮只为先排空下游再填上游，避免建筑创建顺序降低满载吞吐。
                for (int pass = 0; pass < connections.Count; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < connections.Count; j++)
                    {
                        var c = connections[(cursor + j) % connections.Count];
                        if (used.Contains(c) || !c.Source.OutputReady || !c.Target.InputReady ||
                            !Resolve(c.Source, c.Output, out var source) || !Resolve(c.Target, c.Input, out var target) ||
                            ReferenceEquals(source, target) || !budget.TryGetValue(source, out var available)) continue;
                        itemCursors.TryGetValue(source, out int start);
                        for (int i = 0; i < source.SlotCount; i++)
                        {
                            int slot = (start + i) % source.SlotCount; var item = source.Slots[slot];
                            if (item.IsEmpty || !available.TryGetValue(item.ItemID, out long count) || count <= 0 ||
                                !Allows(c.Source, c.Output, item.ItemID) || !Allows(c.Target, c.Input, item.ItemID) ||
                                !source.TryTransferTo(target, item.ItemID, 1)) continue;
                            available[item.ItemID] = count - 1; itemCursors[source] = (slot + 1) % source.SlotCount;
                            c.Source.Sent(); c.Target.Received(); TransferredUnits++;
                            used.Add(c); moved = true; break;
                        }
                    }
                    if (!moved) break;
                }
                if (connections.Count > 0) cursor = (cursor + 1) % connections.Count;
            }
            finally { advancing = false; }
        }

        private static bool Allows(LogisticsModule module, ItemPortDefinition port, string itemID)
        {
            string filter = module.GetFilter(port.PortID);
            if (!string.IsNullOrEmpty(filter) && !string.Equals(filter, itemID, StringComparison.Ordinal)) return false;
            if (port.Direction != ItemPortDirection.Input || string.IsNullOrEmpty(port.RecipeModuleID)) return true;
            if (!module.Owner.TryGetModule(port.RecipeModuleID, out ProductionModule producer) || producer.Process.Recipe == null) return false;
            foreach (var input in producer.Process.Recipe.Inputs)
                if (input.ItemID == itemID)
                    return producer.Process.Input.GetCount(itemID) < (long)input.Quantity * port.BufferedBatches;
            return false;
        }
    }
}
