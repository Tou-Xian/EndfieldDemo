using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Endfield.GridBuilding
{
    public enum BuildControlMode
    {
        CameraMovement,
        BuildingPlacement
    }

    /// <summary>统一管理建造模式、鼠标状态及建造输入的启停。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    public sealed class BuildModeController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BuildSurfacePointer buildPointer;
        [SerializeField] private BuildPlacementController placementController;

        [Header("Mode")]
        [SerializeField] private BuildControlMode initialMode = BuildControlMode.CameraMovement;

        private bool ownsInput;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private int modeChangedFrame = -1;

        public BuildControlMode Mode { get; private set; }
        public bool IsBuildingMode => ownsInput && isActiveAndEnabled &&
            Mode == BuildControlMode.BuildingPlacement;
        public bool ModeChangedThisFrame => modeChangedFrame == Time.frameCount;
        public bool CanProcessBuildInput => IsBuildingMode && !ModeChangedThisFrame;

        public event Action<BuildControlMode> ModeChanged;

        private void Awake()
        {
            if (buildPointer == null || placementController == null)
            {
                Debug.LogError("Build mode requires a build pointer and placement controller.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            ownsInput = true;
            ApplyMode(initialMode);
        }

        private void Update()
        {
            if (!ownsInput) return;

            Keyboard keyboard = Keyboard.current;
            if (Application.isFocused && keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                ToggleMode();

            // 模式切换时立即停用，下一帧才重新接受选格和放置输入。
            buildPointer.enabled = CanProcessBuildInput;
        }

        public void ToggleMode()
        {
            SetBuildingMode(!IsBuildingMode);
        }

        public void SetBuildingMode(bool building)
        {
            if (!ownsInput || !isActiveAndEnabled) return;

            BuildControlMode next = building
                ? BuildControlMode.BuildingPlacement
                : BuildControlMode.CameraMovement;
            if (Mode != next) ApplyMode(next);
        }

        private void ApplyMode(BuildControlMode mode)
        {
            Mode = mode;
            modeChangedFrame = Time.frameCount;
            buildPointer.enabled = false;

            if (Mode != BuildControlMode.BuildingPlacement)
                placementController.CancelPlacement();

            UpdateCursor();
            ModeChanged?.Invoke(Mode);
        }

        private void UpdateCursor()
        {
            bool capture = Application.isFocused && !IsBuildingMode;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (ownsInput) UpdateCursor();
        }

        private void OnDisable()
        {
            if (!ownsInput) return;

            ownsInput = false;
            Mode = BuildControlMode.CameraMovement;
            modeChangedFrame = Time.frameCount;
            if (buildPointer != null) buildPointer.enabled = false;
            if (placementController != null) placementController.CancelPlacement();
            ModeChanged?.Invoke(Mode);

            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }
    }
}
