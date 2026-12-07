using System.Collections.Generic;
using Applications.Procedure;
using Data.CommonData;
using Data.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 抽卡结果弹窗。结果列表由服务器响应驱动，不在这里生成随机结果。
    /// </summary>
    public sealed class GachaResultPopup : UIBase
    {
        [Header("结果列表")]
        [SerializeField] private Transform _resultContent;
        [SerializeField] private GachaResultItemView _resultItemPrefab;
        [SerializeField] private GameObject _emptyState;
        [SerializeField] private TMP_Text _titleText;

        [Header("关闭按钮")]
        [SerializeField] private Button _closeButton;

        private readonly List<GachaResultItemView> _itemViews =
            new List<GachaResultItemView>();

        protected override void Awake()
        {
            base.Awake();

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(OnCloseClicked);
            }
        }

        /// <summary>
        /// 在弹窗通过 UIManager 打开后绑定本次抽卡结果。
        /// </summary>
        public void BindResults(IReadOnlyList<GachaDrawResult> results)
        {
            ClearItems();

            if (_titleText != null)
            {
                _titleText.text = results != null && results.Count == 10
                    ? "十连抽卡结果"
                    : "单抽结果";
            }

            if (_resultContent == null || _resultItemPrefab == null
                || results == null)
            {
                SetEmptyState(true);
                return;
            }

            foreach (GachaDrawResult result in results)
            {
                ItemConfig itemConfig =
                    ConfigManager.Instance.GetConfig<ItemConfig>(
                        result.ShardItemId);
                if (itemConfig == null || !itemConfig.Enabled)
                {
                    LogError($"找不到抽卡结果对应的碎片配置: {result.ShardItemId}");
                    continue;
                }

                GachaResultItemView itemView =
                    Instantiate(_resultItemPrefab, _resultContent, false);
                itemView.Bind(itemConfig, result.Quantity);
                _itemViews.Add(itemView);
            }

            SetEmptyState(_itemViews.Count == 0);
        }

        private void OnCloseClicked()
        {
            UIManager.Instance.GoBack();
        }

        private void SetEmptyState(bool visible)
        {
            if (_emptyState != null)
            {
                _emptyState.SetActive(visible);
            }
        }

        private void ClearItems()
        {
            foreach (GachaResultItemView itemView in _itemViews)
            {
                if (itemView != null)
                {
                    Destroy(itemView.gameObject);
                }
            }

            _itemViews.Clear();
        }

        protected override void OnClose()
        {
            ClearItems();
            base.OnClose();
        }

        protected override void OnDestroy()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(OnCloseClicked);
            }

            ClearItems();
            base.OnDestroy();
        }
    }
}
