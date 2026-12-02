using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>正式 Prefab 上的静态仓库接口配置入口，不执行物品传输。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BuildingView))]
    public sealed class WarehouseAccessView : MonoBehaviour
    {
        [SerializeField] private WarehouseAccessDefinition configuration;
        public WarehouseAccessDefinition Configuration => configuration;
    }
}
