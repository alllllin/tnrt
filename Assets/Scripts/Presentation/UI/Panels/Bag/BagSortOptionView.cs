using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Presentation.UI
{
    // 悬停/键盘焦点是表现状态；真正选中哪个字段仍由 Controller 决定。
    public sealed class BagSortOptionView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image hoverBackground;
        [SerializeField] private GameObject selectedMark;
        [SerializeField] private BagSort sort;

        private static readonly Color NormalTextColor =
            new Color(159f / 255f, 179f / 255f, 217f / 255f, 1f); // #9FB3D9
        private static readonly Color HoverTextColor =
            new Color(234f / 255f, 242f / 255f, 1f, 1f); // #EAF2FF
        private static readonly Color SelectedTextColor =
            new Color(1f, 230f / 255f, 163f / 255f, 1f); // #FFE6A3

        private bool isHovered;
        private bool hasFocus;
        private bool isSelected;

        public event Action<BagSort> Clicked;

        private void Awake()
        {
            // 本组件统一控制表现，避免 Button 自带颜色变化叠加。
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(HandleClick);
            RefreshVisual();
        }

        private void HandleClick()
        {
            if (button.IsInteractable()) Clicked?.Invoke(sort);
        }

        public void SetSelected(BagSort currentSort)
        {
            isSelected = sort == currentSort;
            RefreshVisual();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            RefreshVisual();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            RefreshVisual();
        }

        public void OnSelect(BaseEventData eventData)
        {
            hasFocus = true;
            RefreshVisual();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            hasFocus = false;
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            bool highlighted = button.IsInteractable() && (isHovered || hasFocus);
            hoverBackground.enabled = highlighted;
            selectedMark.SetActive(isSelected);

            // 选中文字始终为黄色；鼠标移走不影响选中状态。
            label.color = isSelected ? SelectedTextColor
                : highlighted ? HoverTextColor : NormalTextColor;
        }

        private void OnDisable()
        {
            // 菜单关闭时清掉临时悬停/焦点，保留 Controller 设置的选中。
            isHovered = false;
            hasFocus = false;
            RefreshVisual();
        }

        private void OnDestroy()
        {
            button.onClick.RemoveListener(HandleClick);
        }
    }
}
