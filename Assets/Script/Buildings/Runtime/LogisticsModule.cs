using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endfield.Buildings
{
    public sealed class WarehouseDock
    {
        public string ID { get; }
        public Vector3 Position { get; }
        public Vector3 Direction { get; }
        public float Width { get; }
        internal WarehouseDock(WarehouseConnection c)
        { ID = c.NodeName; Position = c.LocalPosition; Direction = c.OutwardDirection; Width = c.AttachmentWidth; }
    }

    /// <summary>端口、过滤器、仓库绑定及传送带的独立状态。由世界物流服务统一推进。</summary>
    public sealed class LogisticsModule : BuildingModule
    {
        public const int ConveyorInputPerMinute = 30;
        public const double ConveyorIntervalSeconds = 60.0 / ConveyorInputPerMinute;
        private readonly Dictionary<string, string> filters = new Dictionary<string, string>(StringComparer.Ordinal);
        private double inputElapsed, travelElapsed;
        public IReadOnlyList<ItemPortDefinition> Ports { get; }
        public IReadOnlyList<WarehouseDock> Docks { get; }
        public bool IsConveyor { get; }
        public bool IsWarehouse { get; }
        public WarehouseAccessRole WarehouseRole { get; }
        public string RequiredBaselineID { get; }
        public string StorageModuleID { get; }
        public int BoundWarehouseInstanceID { get; internal set; }
        public string BoundDockID { get; internal set; }
        public string BindingStatus { get; internal set; } = "未连接仓库";
        public Pose Pose { get; internal set; }
        public long ReceivedUnits { get; private set; }
        public long SentUnits { get; private set; }
        public double TravelProgress01 => Math.Min(1, travelElapsed / ConveyorIntervalSeconds);
        public bool InputReady => !IsConveyor || inputElapsed + 1e-9 >= ConveyorIntervalSeconds;
        public bool OutputReady => !IsConveyor || travelElapsed + 1e-9 >= ConveyorIntervalSeconds;

        public LogisticsModule(string id, LogisticsModuleDefinition definition) : base(id)
        {
            IsConveyor = definition.IsConveyor;
            var ports = new List<ItemPortDefinition>();
            var docks = new List<WarehouseDock>();
            foreach (var p in definition.Ports) ports.Add(p.Copy());
            var access = definition.WarehouseAccess;
            IsWarehouse = access != null;
            if (IsWarehouse)
            {
                WarehouseRole = access.Role;
                RequiredBaselineID = access.RequiredBaseline == null ? null : access.RequiredBaseline.BuildingID;
                StorageModuleID = access.StorageModuleID;
                foreach (var c in access.Connections)
                    if (c.Kind == WarehouseConnectionKind.WarehouseAttachment) docks.Add(new WarehouseDock(c));
                    else ports.Add(new ItemPortDefinition(c.NodeName,
                        c.Kind == WarehouseConnectionKind.ConveyorInput ? ItemPortDirection.Input : ItemPortDirection.Output,
                        c.LocalPosition, c.OutwardDirection, null));
            }
            Ports = ports.AsReadOnly(); Docks = docks.AsReadOnly();
        }

        public string GetFilter(string portID)
        {
            if (filters.TryGetValue(portID, out var value)) return value;
            foreach (var p in Ports) if (p.PortID == portID) return p.FilterItemID;
            return null;
        }

        public bool TrySetFilter(string portID, string itemID)
        {
            if (!IsInitialized || IsDisposed || !Owner.IsReady || (itemID != null && (itemID.Length == 0 || itemID != itemID.Trim()))) return false;
            foreach (var p in Ports)
                if (p.PortID == portID) { filters[portID] = itemID; return true; }
            return false;
        }

        internal void Advance(double delta)
        {
            if (IsDisposed || Owner == null || !Owner.IsEnabled) return;
            inputElapsed = Math.Min(ConveyorIntervalSeconds, inputElapsed + delta);
            travelElapsed = Math.Min(ConveyorIntervalSeconds, travelElapsed + delta);
        }
        internal void Received() { ReceivedUnits++; if (IsConveyor) { inputElapsed = 0; travelElapsed = 0; } }
        internal void Sent() { SentUnits++; }
        internal Vector3 Position(Vector3 local) => Pose.position + Pose.rotation * local;
        internal Vector3 Direction(Vector3 local) => Pose.rotation * local;
    }
}
