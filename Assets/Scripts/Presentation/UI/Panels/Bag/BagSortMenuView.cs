using System;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    // 挂在始终激活的 SortMenuHost，root 指向子节点 PopupRoot。
    public sealed class BagSortMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Button outsideButton;
        [SerializeField] private BagSortOptionView[] options;

        public event Action<BagSort> SortSelected;

        private void Awake()
        {
            outsideButton.onClick.AddListener(Hide);
            foreach (BagSortOptionView option in options)
                option.Clicked += HandleOptionClicked;

            Hide();
        }

        public void Toggle()
        {
            root.SetActive(!root.activeSelf);
        }

        public void Hide()
        {
            root.SetActive(false);
        }

        public void SetSelected(BagSort sort)
        {
            foreach (BagSortOptionView option in options)
                option.SetSelected(sort);
        }

        private void HandleOptionClicked(BagSort sort)
        {
            Hide();
            SortSelected?.Invoke(sort);
        }

        private void OnDisable()
        {
            // 关闭背包或禁用宿主时收起菜单，下次打开不残留。
            Hide();
        }

        private void OnDestroy()
        {
            outsideButton.onClick.RemoveListener(Hide);
            foreach (BagSortOptionView option in options)
                option.Clicked -= HandleOptionClicked;
        }
    }
}
