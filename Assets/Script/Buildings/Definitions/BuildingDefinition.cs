using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    public enum BuildingRotation
    {
        Degrees0 = 0,
        Degrees90 = 1,
        Degrees180 = 2,
        Degrees270 = 3,
    }

    [Serializable]
    public struct BuildingFootprint
    {
        [SerializeField, Min(1)] private int sizeU;
        [SerializeField, Min(1)] private int sizeV;
        [SerializeField] private Vector2Int anchor;

        public int SizeU => sizeU;
        public int SizeV => sizeV;
        public Vector2Int Anchor => anchor;

        public int CellCount => sizeU * sizeV;

        public bool IsValid =>
            sizeU > 0 && sizeV > 0 && (long)sizeU * sizeV <= int.MaxValue &&
            anchor.x >= 0 && anchor.x < sizeU && anchor.y >= 0 && anchor.y < sizeV;

        public BuildingFootprint(int sizeU, int sizeV, Vector2Int anchor)
        {
            this.sizeU = sizeU;
            this.sizeV = sizeV;
            this.anchor = anchor;
        }

        /// <summary>
        /// 计算建筑内某一格在建造网格坐标系中的实际坐标
        /// </summary>
        /// <param name="origin">建筑锚点对应的网格坐标</param>
        /// <param name="localU">建筑单个网格占地相对锚点的U方向偏移</param>
        /// <param name="localV">建筑单个网格占地相对锚点的U方向偏移</param>
        /// <param name="rotation"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public GridCoordinate GetCoordinate(GridCoordinate origin, int localU, int localV, BuildingRotation rotation)
        {
            Vector2Int relative = new Vector2Int(localU - anchor.x, localV - anchor.y);
            Vector2Int rotated;

            switch (rotation)
            {
                case BuildingRotation.Degrees0:
                    rotated = relative;
                    break;
                case BuildingRotation.Degrees90:
                    rotated = new Vector2Int(-relative.y, relative.x);
                    break;
                case BuildingRotation.Degrees180:
                    rotated = new Vector2Int(-relative.x, -relative.y);
                    break;
                case BuildingRotation.Degrees270:
                    rotated = new Vector2Int(relative.y, -relative.x);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(rotation));
            }

            return origin + new GridCoordinate(rotated.x, rotated.y);
        }

        public void FillCoordinates(GridCoordinate origin, BuildingRotation rotation, List<GridCoordinate> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            if (!IsValid)
            {
                throw new InvalidOperationException("Building footprint is invalid.");
            }

            results.Clear();

            for (int localV = 0; localV < sizeV; localV++)
            {
                for (int localU = 0; localU < sizeU; localU++)
                {
                    results.Add(GetCoordinate(origin, localU, localV, rotation));
                }
            }
        }

    }

    [Flags]
    public enum SurfaceSourceMask
    {
        None = 0,
        Terrain = 1 << 0,
        MeshCollider = 1 << 1,
        All = Terrain | MeshCollider,
    }

    [CreateAssetMenu(fileName = "BuildingDefinition", menuName = "Endfield/Grid Building/Building Definition")]
    public sealed class BuildingDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string buildingID;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField] private BuildingCategory category;

        [Header("Placement")]
        [SerializeField] private GameObject prefab;
        // 保留旧资产的序列化字段，预览已统一使用正式 prefab。
        [SerializeField, HideInInspector] private GameObject previewPrefab;
        [SerializeField] private BuildingFootprint footprint =  new BuildingFootprint(1, 1, Vector2Int.zero);

        [SerializeField] private bool allowRotation = true;
        [SerializeField] private SurfaceSourceMask allowedSurfaceSources = SurfaceSourceMask.All;
        [SerializeField, Min(0f)] private float maximumHeightRange = 0.5f;

        [Header("Region Budget")]
        [Tooltip("建筑消耗的区域协议额度。0 表示不消耗；区域总额由区域系统管理。")]
        [SerializeField, Min(0)] private int protocolCost;

        [Header("Function Modules")]
        [Tooltip("同一建筑内 Module ID 必须唯一；允许多个不同 ID 使用同一种模块配置。")]
        [SerializeField] private List<BuildingModuleEntry> modules = new List<BuildingModuleEntry>();
        
        [NonSerialized] private ReadOnlyCollection<BuildingModuleEntry> modulesView;
        [NonSerialized] private List<BuildingModuleEntry> modulesViewSource;
        
        public string BuildingID => buildingID;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string Description => description;
        public Sprite Icon => icon;
        // Unity 的 Flags Inspector 可能把 Everything 保存为 -1。
        public BuildingCategory Category => category == (BuildingCategory)(-1) ? BuildingCategory.All : category;
        public GameObject Prefab => prefab;
        public GameObject PreviewPrefab => previewPrefab;
        public BuildingFootprint Footprint => footprint;
        public bool AllowRotation => allowRotation;
        public SurfaceSourceMask AllowedSurfaceSources => allowedSurfaceSources;
        public float MaximumHeightRange => maximumHeightRange;
        public int ProtocolCost => protocolCost;

        /// <summary>
        /// 共享的只读功能配置。库存、进度等实例状态不存放在此列表中。
        /// </summary>
        public IReadOnlyList<BuildingModuleEntry> Modules
        {
            get
            {
                if (modules == null)
                {
                    modulesView = null;
                    modulesViewSource = null;
                    return Array.Empty<BuildingModuleEntry>();
                }

                if (modulesView == null || !ReferenceEquals(modulesViewSource, modules))
                {
                    modulesView = modules.AsReadOnly();
                    modulesViewSource = modules;
                }

                return modulesView;
            }
        }

        public bool IsValid()
        {
            return TryValidate(out _);
        }

        /// <summary>
        /// 校验静态配置，不修改资产，也不预留区域额度或创建运行模块。
        /// 空模块列表合法，以兼容现有仅用于放置的建筑资产。
        /// </summary>
        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(buildingID))
            {
                error = "Building ID 不能为空。";
                return false;
            }

            if (prefab == null)
            {
                error = "必须指定正式建筑 Prefab。";
                return false;
            }

            if (!footprint.IsValid)
            {
                error = "占地尺寸必须为正数、格数不能溢出，且锚点必须位于占地内。";
                return false;
            }

            if (category != (BuildingCategory)(-1) &&
                (category & ~BuildingCategory.All) != BuildingCategory.None)
            {
                error = "建筑分类包含未定义的标记。";
                return false;
            }

            if (protocolCost < 0)
            {
                error = "协议消耗不能为负数。";
                return false;
            }

            // 保留旧资产使用 -1 表示全部表面类型的兼容性。
            if ((allowedSurfaceSources & SurfaceSourceMask.All) == SurfaceSourceMask.None)
            {
                error = "至少需要允许一种建造表面。";
                return false;
            }

            if (float.IsNaN(maximumHeightRange) ||
                float.IsInfinity(maximumHeightRange) || maximumHeightRange < 0f)
            {
                error = "最大允许高度差必须为有限的非负数。";
                return false;
            }

            if (modules != null)
            {
                for (int i = 0; i < modules.Count; i++)
                {
                    BuildingModuleEntry entry = modules[i];

                    if (entry == null)
                    {
                        error = $"第 {i + 1} 个功能模块条目为空。";
                        return false;
                    }

                    if (!entry.TryValidate(out string moduleError))
                    {
                        error = $"第 {i + 1} 个功能模块：{moduleError}";
                        return false;
                    }

                    // 模块通常只有少量条目，避免每次悬停校验分配临时集合。
                    for (int previous = 0; previous < i; previous++)
                    {
                        if (string.Equals(modules[previous].ModuleID, entry.ModuleID,
                                StringComparison.Ordinal))
                        {
                            error = $"功能模块 ID 重复：{entry.ModuleID}。";
                            return false;
                        }
                    }
                }
            }

            if (modules != null)
            {
                foreach (BuildingModuleEntry entry in modules)
                {
                    if (!entry.Definition.TryValidateForBuilding(this, entry.ModuleID, out string dependencyError))
                    {
                        error = $"模块 {entry.ModuleID} 的依赖无效：{dependencyError}";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        public bool TryGetModule(string moduleID, out BuildingModuleEntry entry)
        {
            if (!string.IsNullOrWhiteSpace(moduleID) && modules != null)
            {
                foreach (BuildingModuleEntry candidate in modules)
                {
                    if (candidate != null &&
                        string.Equals(candidate.ModuleID, moduleID, StringComparison.Ordinal))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            entry = null;
            return false;
        }

        private void OnValidate()
        {
            // Inspector 修改列表后，下一次访问重新获取只读视图。
            modulesView = null;
            modulesViewSource = null;
        }

        public bool SupportsRotation(BuildingRotation rotation)
        {
            return (int)rotation >= 0 && (int)rotation <= 3 &&
                (allowRotation || rotation == BuildingRotation.Degrees0);
        }

        public bool SupportsSurface(BuildSurfacePatch patch)
        {
            if (patch == null)
            {
                return false;
            }

            SurfaceSourceMask sourceMask = patch.SurfaceType == SurfaceSourceType.Terrain ? SurfaceSourceMask.Terrain : SurfaceSourceMask.MeshCollider;

            return (allowedSurfaceSources & sourceMask) != 0;
        }
    }
}
