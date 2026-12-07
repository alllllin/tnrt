using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 背包物品详情弹窗，由 UIManager.OpenPopupUI&lt;BagDetailView&gt; 打开。
    /// 显隐与生命周期交给 UIManager（UIBase），这里只负责填内容。
    /// </summary>
    public sealed class BagDetailView : UIBase
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private ItemIconView iconView;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Button closeButton;

        private BagDetailViewData currentData;

        protected override void Awake()
        {
            base.Awake();
            closeButton.onClick.AddListener(HandleCloseClicked);
            actionButton.onClick.AddListener(HandleActionClicked);
        }

        public void Render(BagDetailViewData data, BagIconCache cache)
        {
            currentData = data;

            nameText.text = data.Name;
            descriptionText.text = data.Description;
            countText.text = $"持有：{data.Count}个";
            iconView?.Bind(data.IconAddress, data.Quality, cache);
            actionLabel.text = GetActionText(data.Category);
        }

        // 同一个按钮按物品类型换文字；未知类型只做兜底，正常不会出现。
        private static string GetActionText(BagCategory category)
        {
            switch (category)
            {
                case BagCategory.Consumable:     return "使用";
                case BagCategory.Material:       return "去强化";
                case BagCategory.CharacterShard: return "合成";
                default:                         return "未知类型";
            }
        }

        private void HandleActionClicked()
        {
            // 具体功能尚未实现，先留占位日志。
            Debug.Log(
                $"[BagDetailView] 操作按钮占位：{GetActionText(currentData?.Category ?? BagCategory.All)}，" +
                $"物品：{currentData?.Name}");
        }

        // 详情只作为 UIManager 弹窗存在，关闭一律走弹窗栈。
        private void HandleCloseClicked()
        {
            UIManager.Instance.CloseTopPopupUI();
        }

        protected override void OnDestroy()
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            actionButton.onClick.RemoveListener(HandleActionClicked);
            base.OnDestroy();
        }
    }
}
