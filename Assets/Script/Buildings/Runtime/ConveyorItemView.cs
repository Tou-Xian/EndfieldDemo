using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>单物品缓冲的可视化；显示不参与库存与运输决策。</summary>
    public sealed class ConveyorItemView : MonoBehaviour, IBuildingViewBinding
    {
        [SerializeField] private Material itemMaterial;
        private LogisticsModule logistics;
        private ItemInventory buffer;
        private GameObject marker;
        private Vector3 start, end;
        public void OnBuildingBound(BuildingView view)
        {
            OnBuildingUnbound();
            if (!view.TryGetModule("logistics", out logistics) || !logistics.IsConveyor ||
                !view.TryGetModule("buffer", out InventoryModule inventory)) return;
            buffer = inventory.Inventory;
            foreach (var p in logistics.Ports)
                if (p.Direction == ItemPortDirection.Input) start = p.LocalPosition; else end = p.LocalPosition;
            marker = GameObject.CreatePrimitive(PrimitiveType.Cube); marker.name = "Transported Item";
            marker.transform.SetParent(transform, false); marker.transform.localScale = Vector3.one * .16f;
            var collider = marker.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
            if (itemMaterial != null) marker.GetComponent<Renderer>().sharedMaterial = itemMaterial;
            marker.SetActive(false);
        }
        private void Update()
        {
            if (marker == null || buffer == null || logistics == null || logistics.IsDisposed) return;
            bool occupied = !buffer.Slots[0].IsEmpty; marker.SetActive(occupied);
            if (occupied) marker.transform.localPosition = Vector3.Lerp(start, end, (float)logistics.TravelProgress01) + Vector3.up * .10f;
        }
        public void OnBuildingUnbound()
        {
            if (marker != null) { if (Application.isPlaying) Destroy(marker); else DestroyImmediate(marker); }
            marker = null; buffer = null; logistics = null;
        }
    }
}
