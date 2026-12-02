using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 读取鼠标输入，更新当前指向的建造平面
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildSurfacePointer : MonoBehaviour
    {
        [SerializeField] private BuildSurfaceSelector selector;
        [SerializeField] private bool blockWhenPointerOverUI = true;

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private PointerEventData uiPointer;
        private EventSystem uiEventSystem;
        
        public bool HasSelection { get; private set; }  
        public BuildSurfaceHit currentHit { get; private set; }
        
        public event Action<BuildSurfaceHit> HoverUpdated;              // 每帧成功查询到表面时触发，供预览更新位置
        public event Action HoverExited;                                // 从有选择变为无选择时触发
        public event Action<BuildSurfaceHit> ConfirmRequested;          // 左键按下时，提交当前选择
        public event Action CancelRequested;                            // 右键按下时，发出取消请求


        private void LateUpdate()
        {
            Mouse mouse = Mouse.current;

            if (!Application.isFocused || mouse == null || selector == null || !selector.isActiveAndEnabled)
            {
                ClearSelection();
                return;
            }
            
            Vector2 screenPosition = mouse.position.ReadValue();
            
            Rect screenBounds = new Rect(0f, 0f, Screen.width, Screen.height);

            if (!screenBounds.Contains(screenPosition))
            {
                ClearSelection();
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                ClearSelection();
                CancelRequested?.Invoke();
                return;
            }

            if (blockWhenPointerOverUI && IsPointerOverUI(screenPosition))
            {
                ClearSelection();
                return;
            }
            
            if (!selector.TrySelect(screenPosition, out BuildSurfaceHit hit))
            {
                ClearSelection();
                return;
            }
            
            currentHit = hit;
            HasSelection = true;
            
            HoverUpdated?.Invoke(hit);
            
            // 悬停事件的监听者可能已经关闭建造输入。
            if (isActiveAndEnabled && mouse.leftButton.wasPressedThisFrame)
            {
                ConfirmRequested?.Invoke(hit);
            }
        }

        private void OnDisable()
        {
            ClearSelection();
        }

        /// <summary>按实际屏幕坐标检查 UI，不依赖输入模块缓存的指针 ID 或上一帧结果。</summary>
        public bool IsPointerOverUI(Vector2 screenPosition)
        {
            EventSystem system = EventSystem.current;
            if (system == null) return false;
            if (uiPointer == null || uiEventSystem != system)
            {
                uiEventSystem = system;
                uiPointer = new PointerEventData(system);
            }
            uiPointer.Reset();
            uiPointer.position = screenPosition;
            system.RaycastAll(uiPointer, uiHits);
            bool overUI = false;
            foreach (RaycastResult hit in uiHits)
                if (hit.module is GraphicRaycaster)
                {
                    overUI = true;
                    break;
                }
            uiHits.Clear();
            return overUI;
        }

        private void ClearSelection()
        {
            bool hasSelection = HasSelection;
            HasSelection = false;
            currentHit = default;

            if (hasSelection)
            {
                HoverExited?.Invoke();
            }
        }
    }
}
