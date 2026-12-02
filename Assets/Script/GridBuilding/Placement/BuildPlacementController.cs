using System;
using Endfield.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 协调输入、预览、校验、实例登记和建筑生成。
    /// 一个运行世界中使用同一个控制器管理所有 Domain。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildPlacementController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BuildSurfaceRegistry surfaceRegistry;
        [SerializeField] private BuildSurfacePointer pointer;
        [SerializeField] private BuildPlacementPreview preview;
        [SerializeField] private BuildingWorld buildingWorld;
        [SerializeField] private BuildModeController buildMode;

        [Header("Placement")]
        [SerializeField] private BuildingDefinition initialDefinition;
        [SerializeField] private bool continuousPlacement = true;

        private readonly BuildPlacementValidator validator = new BuildPlacementValidator();

        // 完整占地无法计算姿态时，用锚点格显示红色预览。
        private readonly GridCoordinate[] fallbackCoordinates = new GridCoordinate[1];

        private bool isCommitting;
        private int placementStartedFrame = -1;

        public BuildingWorldService World => buildingWorld != null ? buildingWorld.Service : null;
        public BuildingRegistry Registry => World?.Registry;
        public BuildingFactory Factory => World?.Factory;

        public BuildingDefinition SelectedDefinition { get; private set; }
        public BuildingRotation Rotation { get; private set; }

        public bool IsPlacing => SelectedDefinition != null;
        private bool CanProcessBuildInput => buildMode == null || buildMode.CanProcessBuildInput;
        public bool HasCandidate { get; private set; }
        public bool CanPlace { get; private set; }
        public PlacementValidationResult ValidationResult { get; private set; }

        public event Action<BuildingInstanceData, GameObject> BuildingPlaced;
        public event Action<BuildingDefinition> SelectionChanged;

        private void Awake()
        {
            if (surfaceRegistry == null || pointer == null || preview == null)
            {
                Debug.LogError(
                    "Build placement controller requires a surface registry, " +
                    "pointer and preview.",
                    this);

                enabled = false;
                return;
            }

            // 兼容已有场景：同一表面注册器上的控制器共享场景世界。
            if (buildingWorld == null)
            {
                buildingWorld = surfaceRegistry.GetComponent<BuildingWorld>();
                if (buildingWorld == null) buildingWorld = surfaceRegistry.gameObject.AddComponent<BuildingWorld>();
            }
            buildingWorld.Initialize(surfaceRegistry);
        }

        private void OnEnable()
        {
            if (Registry == null || pointer == null)
            {
                return;
            }

            pointer.HoverUpdated += HandleHover;
            pointer.HoverExited += ClearCandidate;
            pointer.ConfirmRequested += HandleConfirm;
            pointer.CancelRequested += CancelPlacement;
        }

        private void Start()
        {
            if (initialDefinition != null)
            {
                BeginPlacement(initialDefinition);
            }
        }

        private void Update()
        {
            if (!Application.isFocused ||
                !CanProcessBuildInput ||
                !IsPlacing ||
                isCommitting ||
                pointer == null ||
                !pointer.isActiveAndEnabled)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CancelPlacement();
                return;
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                RotateNext();
            }
        }

        private void OnDisable()
        {
            if (pointer != null)
            {
                pointer.HoverUpdated -= HandleHover;
                pointer.HoverExited -= ClearCandidate;
                pointer.ConfirmRequested -= HandleConfirm;
                pointer.CancelRequested -= CancelPlacement;
            }

            EndPlacement();
        }

        public bool BeginPlacement(BuildingDefinition definition)
        {
            if (!isActiveAndEnabled ||
                !CanProcessBuildInput ||
                isCommitting ||
                Registry == null ||
                definition == null ||
                !definition.IsValid())
            {
                return false;
            }

            EndPlacement();

            if (!preview.Prepare(definition))
            {
                return false;
            }

            SelectedDefinition = definition;
            Rotation = BuildingRotation.Degrees0;
            placementStartedFrame = Time.frameCount;

            RefreshFromPointer();
            SelectionChanged?.Invoke(SelectedDefinition);
            return true;
        }

        public void CancelPlacement()
        {
            if (!isCommitting)
            {
                EndPlacement();
            }
        }

        public void RotateNext()
        {
            if (!isActiveAndEnabled ||
                !CanProcessBuildInput ||
                !IsPlacing ||
                isCommitting ||
                !SelectedDefinition.AllowRotation)
            {
                return;
            }

            Rotation = (BuildingRotation)(((int)Rotation + 1) % 4);
            RefreshFromPointer();
        }

        public bool TryPlace(BuildSurfaceHit hit)
        {
            if (!isActiveAndEnabled || !CanProcessBuildInput || !IsPlacing || isCommitting)
            {
                return false;
            }

            BuildingDefinition definition = SelectedDefinition;
            BuildingRotation rotation = Rotation;

            // 确认时重新校验，不直接使用预览阶段的结果。
            PlacementValidationResult validation =
                ValidateCandidate(hit, definition, rotation);

            if (!validation.IsValid ||
                !BuildingPoseUtility.TryCalculate(
                    hit.domain,
                    hit.coordinate,
                    rotation,
                    validation.OccupiedCoordinates,
                    out _))
            {
                RefreshPreview(hit);
                return false;
            }

            BuildingInstanceData instance = null;
            GameObject buildingObject = null;
            bool created = false;

            isCommitting = true;

            try
            {
                created = World.TryCreate(hit, definition, rotation,
                    out BuildingRuntime runtime, out buildingObject, out string error);
                if (created)
                {
                    instance = runtime.Instance;
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogWarning(error, this);
                }
            }
            finally
            {
                // 世界服务负责事务回滚，控制器只恢复输入和预览状态。
                isCommitting = false;

                if (created &&
                    !continuousPlacement &&
                    SelectedDefinition == definition)
                {
                    EndPlacement();
                }
                else
                {
                    RefreshFromPointer();
                }
            }

            // 在事务完成后通知其他系统。
            if (created)
            {
                BuildingPlaced?.Invoke(instance, buildingObject);
            }

            return created;
        }

        public bool TryDemolish(int instanceID)
        {
            if (isCommitting ||
                World == null ||
                !World.TryRemove(instanceID))
            {
                return false;
            }

            RefreshFromPointer();
            return true;
        }

        private void HandleHover(BuildSurfaceHit hit)
        {
            if (!isCommitting)
            {
                RefreshPreview(hit);
            }
        }

        private void HandleConfirm(BuildSurfaceHit hit)
        {
            // 快捷键选设备和左键恰好同帧时，只开始预览，避免立即误放置。
            if (placementStartedFrame != Time.frameCount) TryPlace(hit);
        }

        private PlacementValidationResult ValidateCandidate(
            BuildSurfaceHit hit,
            BuildingDefinition definition,
            BuildingRotation rotation)
        {
            BuildSurfaceDomain domain = hit.domain;

            if (domain == null ||
                domain.Registry != surfaceRegistry ||
                domain.Occupancy == null)
            {
                return PlacementValidationResult.Failure(
                    PlacementFailureReason.InvalidSurface,
                    hit.coordinate,
                    Array.Empty<GridCoordinate>());
            }

            return World == null ? validator.Validate(hit, definition, rotation, domain.Occupancy) :
                World.ValidatePlacement(hit, definition, rotation);
        }

        private void RefreshFromPointer()
        {
            if (isActiveAndEnabled &&
                IsPlacing &&
                pointer != null &&
                pointer.isActiveAndEnabled &&
                pointer.HasSelection)
            {
                RefreshPreview(pointer.currentHit);
            }
            else
            {
                ClearCandidate();
            }
        }

        private void RefreshPreview(BuildSurfaceHit hit)
        {
            if (!isActiveAndEnabled || !IsPlacing)
            {
                ClearCandidate();
                return;
            }

            HasCandidate = true;
            ValidationResult = ValidateCandidate(hit, SelectedDefinition, Rotation);

            bool hasFullPose = BuildingPoseUtility.TryCalculate(
                hit.domain,
                hit.coordinate,
                Rotation,
                ValidationResult.OccupiedCoordinates,
                out Pose pose);

            CanPlace = ValidationResult.IsValid && hasFullPose;

            if (!hasFullPose)
            {
                // 越界或部分单元缺失时，保留锚点上的红色预览。
                fallbackCoordinates[0] = hit.coordinate;

                if (!BuildingPoseUtility.TryCalculate(
                        hit.domain,
                        hit.coordinate,
                        Rotation,
                        fallbackCoordinates,
                        out pose))
                {
                    preview.Hide();
                    return;
                }
            }

            preview.Show(pose, CanPlace);
        }

        private void ClearCandidate()
        {
            HasCandidate = false;
            CanPlace = false;
            ValidationResult = default;

            if (preview != null)
            {
                preview.Hide();
            }
        }

        private void EndPlacement()
        {
            bool hadSelection = SelectedDefinition != null;
            SelectedDefinition = null;
            Rotation = BuildingRotation.Degrees0;

            ClearCandidate();

            if (preview != null)
            {
                preview.Clear();
            }
            if (hadSelection) SelectionChanged?.Invoke(null);
        }
    }
}
