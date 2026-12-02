using System;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>世界服务的场景所有者。控制器开关不影响建筑运行数据。</summary>
    [DisallowMultipleComponent]
    public sealed class BuildingWorld : MonoBehaviour
    {
        [SerializeField] private BuildSurfaceRegistry surfaceRegistry;
        [SerializeField] private bool automaticSimulation = true;
        public BuildingWorldService Service { get; private set; }
        public bool AutomaticSimulation { get => automaticSimulation; set => automaticSimulation = value; }

        public void Initialize(BuildSurfaceRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException(nameof(registry));
            if (Service != null)
            {
                if (surfaceRegistry != registry)
                {
                    throw new InvalidOperationException("This building world uses a different surface registry.");
                }
                return;
            }

            surfaceRegistry = registry;
            Service = new BuildingWorldService(registry);
        }

        private void Awake()
        {
            if (surfaceRegistry != null) Initialize(surfaceRegistry);
        }

        private void Update()
        {
            if (automaticSimulation && Time.deltaTime > 0f) Service?.AdvanceSimulation(Time.deltaTime);
        }

        private void OnDestroy()
        {
            Service?.Dispose();
        }
    }
}
