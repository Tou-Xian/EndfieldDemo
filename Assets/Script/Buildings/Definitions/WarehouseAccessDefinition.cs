using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endfield.Buildings
{
    public enum WarehouseAccessRole { Baseline, Pickup, Deposit }
    public enum WarehouseConnectionKind { WarehouseAttachment, ConveyorInput, ConveyorOutput }

    [Serializable]
    public sealed class WarehouseConnection
    {
        [SerializeField] private string nodeName;
        [SerializeField] private WarehouseConnectionKind kind;
        [SerializeField] private Vector3 localPosition;
        [SerializeField] private Vector3 outwardDirection = Vector3.forward;
        [SerializeField, Min(0)] private float attachmentWidth;

        public string NodeName => nodeName;
        public WarehouseConnectionKind Kind => kind;
        public Vector3 LocalPosition => localPosition;
        public Vector3 OutwardDirection => outwardDirection;
        public float AttachmentWidth => attachmentWidth;
    }

    /// <summary>仓库静态接口数据；LogisticsModule 使用它匹配拼接面并绑定基线库存。</summary>
    [CreateAssetMenu(fileName = "WarehouseAccess", menuName = "Endfield/Grid Building/Warehouse Access")]
    public sealed class WarehouseAccessDefinition : ScriptableObject
    {
        [SerializeField] private WarehouseAccessRole role;
        [SerializeField] private BuildingDefinition building;
        [Tooltip("存取口必须匹配此类型的基线；基线自身留空。运行时由物流服务执行绑定。")]
        [SerializeField] private BuildingDefinition requiredBaseline;
        [Tooltip("基线持有的仓储模块 ID；存取口不创建独立库存。")]
        [SerializeField] private string storageModuleID = "storage";
        [SerializeField] private List<WarehouseConnection> connections = new List<WarehouseConnection>();

        public WarehouseAccessRole Role => role;
        public BuildingDefinition Building => building;
        public BuildingDefinition RequiredBaseline => requiredBaseline;
        public string StorageModuleID => storageModuleID;
        public IReadOnlyList<WarehouseConnection> Connections => connections.AsReadOnly();
        public bool RequiresBaseline => role != WarehouseAccessRole.Baseline;

        public bool TryValidate(out string error)
        {
            if (!Enum.IsDefined(typeof(WarehouseAccessRole), role) || building == null || !building.TryValidate(out error))
            { error = "仓库角色或建筑配置无效。"; return false; }
            return TryValidateStructure(out error);
        }

        // 建筑物流模块校验时使用，避免 Building -> Logistics -> WarehouseAccess -> Building 递归。
        public bool TryValidateStructure(out string error)
        {
            if (!Enum.IsDefined(typeof(WarehouseAccessRole), role) || building == null)
            { error = "仓库角色或建筑引用无效。"; return false; }
            BuildingDefinition owner = RequiresBaseline ? requiredBaseline : building;
            if (owner == null || owner == (RequiresBaseline ? building : null) ||
                !owner.TryGetModule(storageModuleID, out BuildingModuleEntry entry) ||
                !(entry.Definition is InventoryModuleDefinition))
            { error = "必须指定持有有效仓储模块的基线。"; return false; }
            if (!RequiresBaseline && requiredBaseline != null)
            { error = "基线不应依赖其他基线。"; return false; }
            int docks = 0, inputs = 0, outputs = 0;
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (connections == null) { error = "接口列表为空。"; return false; }
            foreach (WarehouseConnection connection in connections)
            {
                if (connection == null || string.IsNullOrWhiteSpace(connection.NodeName) || !names.Add(connection.NodeName) ||
                    !Enum.IsDefined(typeof(WarehouseConnectionKind), connection.Kind) ||
                    !Finite(connection.LocalPosition) || !Finite(connection.OutwardDirection) ||
                    Mathf.Abs(connection.OutwardDirection.sqrMagnitude - 1) > .001f ||
                    Mathf.Abs(connection.OutwardDirection.y) > .001f ||
                    Mathf.Abs(connection.LocalPosition.y - .555f) > .003f)
                { error = "接口名称、位置、高度或方向无效。"; return false; }
                if (connection.Kind == WarehouseConnectionKind.WarehouseAttachment)
                {
                    docks++;
                    if (float.IsNaN(connection.AttachmentWidth) || float.IsInfinity(connection.AttachmentWidth) ||
                        Mathf.Abs(connection.AttachmentWidth - 3) > .001f)
                    { error = "仓库拼接面宽度必须为 3 米。"; return false; }
                }
                else if (connection.Kind == WarehouseConnectionKind.ConveyorInput) inputs++;
                else outputs++;
            }
            bool valid = role == WarehouseAccessRole.Baseline ? docks == 4 && inputs == 0 && outputs == 0 :
                docks == 1 && (role == WarehouseAccessRole.Pickup ? inputs == 0 && outputs == 1 : inputs == 1 && outputs == 0);
            error = valid ? null : "接口数量或进出方向与仓库角色不符。";
            return valid;
        }

        private static bool Finite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
            !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }
}
