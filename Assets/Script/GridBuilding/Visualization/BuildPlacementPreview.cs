using Endfield.Buildings;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 从正式设备预制体生成纯显示副本，仅替换副本材质，不修改原始资源。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildPlacementPreview : MonoBehaviour
    {
        [SerializeField] private Material validMaterial;
        [SerializeField] private Material invalidMaterial;

        private GameObject previewRoot;
        private Renderer[] previewRenderers;
        private Material appliedMaterial;

        public bool Prepare(BuildingDefinition definition)
        {
            Clear();

            if (!isActiveAndEnabled ||
                definition == null ||
                definition.Prefab == null ||
                validMaterial == null ||
                invalidMaterial == null)
            {
                Debug.LogError(
                    "Building preview requires a visual prefab " +
                    "and valid/invalid materials.",
                    this);

                return false;
            }

            GameObject prefab = definition.Prefab;

            if (prefab.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                Debug.LogError(
                    $"Building prefab '{prefab.name}' must contain renderers.",
                    prefab);

                return false;
            }

            // 先保持父节点停用，准备完成前不显示预览。
            previewRoot = new GameObject("Building Placement Preview");
            previewRoot.SetActive(false);

            GameObject visual = Instantiate(prefab, previewRoot.transform, false);
            // 父节点保持停用，Awake/OnEnable 尚未执行。在激活前移除行为及物理组件。
            // 仅对临时副本使用立即销毁，避免 Destroy 延迟到帧末导致脚本提前运行。
            foreach (Joint joint in visual.GetComponentsInChildren<Joint>(true))
                DestroyImmediate(joint);
            // 先移除依赖 BuildingView 的视图，再移除其余脚本。
            foreach (WarehouseAccessView access in visual.GetComponentsInChildren<WarehouseAccessView>(true))
                DestroyImmediate(access);
            MonoBehaviour[] scripts = visual.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--)
                if (scripts[i] != null) DestroyImmediate(scripts[i]);
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(collider);
            foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
                DestroyImmediate(body);
            foreach (Behaviour behaviour in visual.GetComponentsInChildren<Behaviour>(true))
                behaviour.enabled = false;
            foreach (ParticleSystem particles in visual.GetComponentsInChildren<ParticleSystem>(true))
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.SetActive(true);

            previewRenderers = visual.GetComponentsInChildren<Renderer>(true);
            return true;
        }

        public void Show(Pose pose, bool canPlace)
        {
            if (!isActiveAndEnabled || previewRoot == null)
            {
                return;
            }

            previewRoot.transform.SetPositionAndRotation(
                pose.position,
                pose.rotation);

            Material targetMaterial = canPlace ? validMaterial : invalidMaterial;

            // 状态不变时不重复分配材质数组。
            if (appliedMaterial != targetMaterial)
            {
                foreach (Renderer previewRenderer in previewRenderers)
                {
                    if (previewRenderer == null)
                    {
                        continue;
                    }

                    Material[] materials = previewRenderer.sharedMaterials;

                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = targetMaterial;
                    }

                    previewRenderer.sharedMaterials = materials;
                }

                appliedMaterial = targetMaterial;
            }

            previewRoot.SetActive(true);
        }

        public void Hide()
        {
            if (previewRoot != null)
            {
                previewRoot.SetActive(false);
            }
        }

        public void Clear()
        {
            if (previewRoot != null)
            {
                previewRoot.SetActive(false);
                if (Application.isPlaying) Destroy(previewRoot);
                else DestroyImmediate(previewRoot);
            }

            previewRoot = null;
            previewRenderers = null;
            appliedMaterial = null;
        }

        private void OnDisable()
        {
            Hide();
        }

        private void OnDestroy()
        {
            Clear();
        }
    }
}
