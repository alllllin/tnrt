using Applications.PlayerAsset;
using Applications.Procedure;
using Data.CommonData;
using Infrastructure.EventSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 抽卡全屏页面，只负责发起请求和展示服务器确认的结果。
    /// </summary>
    public sealed class GachaUI : UIBase
    {
        [Header("抽卡按钮")]
        [SerializeField] private Button _singleDrawButton;
        [SerializeField] private Button _tenDrawButton;
        [SerializeField] private Button _closeButton;

        [Header("页面信息")]
        [SerializeField] private TMP_Text _goldText;
        [SerializeField] private TMP_Text _singleCostText;
        [SerializeField] private TMP_Text _tenCostText;

        private bool _requestInFlight;

        protected override void Awake()
        {
            base.Awake();

            if (_singleDrawButton != null)
            {
                _singleDrawButton.onClick.AddListener(OnSingleDrawClicked);
            }

            if (_tenDrawButton != null)
            {
                _tenDrawButton.onClick.AddListener(OnTenDrawClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(OnCloseClicked);
            }
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);
            EventBus.Subscribe<PlayerAssetGachaCompletedEvent>(
                this,
                OnGachaCompleted);
            EventBus.Subscribe<PlayerAssetGachaFailedEvent>(
                this,
                OnGachaFailed);

            _requestInFlight = false;
            RefreshGold(PlayerAssetController.Instance.Store.Gold);
            RefreshButtons();
        }

        private void OnSingleDrawClicked()
        {
            RequestGacha(GachaDrawCount.Single);
        }

        private void OnTenDrawClicked()
        {
            RequestGacha(GachaDrawCount.Ten);
        }

        private void RequestGacha(GachaDrawCount drawCount)
        {
            if (_requestInFlight)
            {
                return;
            }

            _requestInFlight = true;
            RefreshButtons();

            if (!PlayerAssetController.Instance.RequestGacha(drawCount))
            {
                _requestInFlight = false;
                RefreshButtons();
            }
        }

        private void OnGachaCompleted(PlayerAssetGachaCompletedEvent evt)
        {
            _requestInFlight = false;
            RefreshGold(evt.Gold);
            RefreshButtons();

            UIManager.Instance.OpenPopupUI<GachaResultPopup>(
                null,
                popup => popup.BindResults(evt.Results));
        }

        private void OnGachaFailed(PlayerAssetGachaFailedEvent evt)
        {
            _requestInFlight = false;
            RefreshButtons();

            if (!string.IsNullOrWhiteSpace(evt.ErrorMessage))
            {
                UIManager.Instance.ShowToast(evt.ErrorMessage);
            }
        }

        private void RefreshGold(long gold)
        {
            if (_goldText != null)
            {
                _goldText.text = gold.ToString();
            }

            if (_singleCostText != null)
            {
                _singleCostText.text = PlayerAssetController
                    .GetGachaCost(GachaDrawCount.Single)
                    .ToString();
            }

            if (_tenCostText != null)
            {
                _tenCostText.text = PlayerAssetController
                    .GetGachaCost(GachaDrawCount.Ten)
                    .ToString();
            }
        }

        private void RefreshButtons()
        {
            PlayerAssetStore store = PlayerAssetController.Instance.Store;
            bool canInteract = !_requestInFlight && store.IsLoaded;
            long gold = store.Gold;

            if (_singleDrawButton != null)
            {
                _singleDrawButton.interactable = canInteract
                    && gold >= PlayerAssetController
                        .GetGachaCost(GachaDrawCount.Single);
            }

            if (_tenDrawButton != null)
            {
                _tenDrawButton.interactable = canInteract
                    && gold >= PlayerAssetController
                        .GetGachaCost(GachaDrawCount.Ten);
            }
        }

        private void OnCloseClicked()
        {
            UIManager.Instance.GoBack();
        }

        protected override void OnClose()
        {
            _requestInFlight = false;
            base.OnClose();
        }

        protected override void OnDestroy()
        {
            if (_singleDrawButton != null)
            {
                _singleDrawButton.onClick.RemoveListener(OnSingleDrawClicked);
            }

            if (_tenDrawButton != null)
            {
                _tenDrawButton.onClick.RemoveListener(OnTenDrawClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(OnCloseClicked);
            }

            base.OnDestroy();
        }
    }
}
