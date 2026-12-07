using System;
using Applications.Procedure;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using TMPro;

namespace Presentation.UI
{
    /// <summary>
    /// Inventory item detail view.
    /// It renders data supplied by the inventory controller and forwards commands.
    /// </summary>
    public sealed class ItemDetailPopup : UIBase
    {
        [Header("Detail Content")]
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _itemNameText;
        [SerializeField] private TMP_Text _quantityText;
        [SerializeField] private TMP_Text _descriptionText;

        [Header("Actions")]
        [SerializeField] private Button _synthesizeButton;
        [SerializeField] private Button _closeButton;

        private AsyncOperationHandle<Sprite> _iconHandle;
        private bool _hasIconHandle;
        private int _iconLoadVersion;
        private string _boundIconAddress;
        private Action _onClosed;
        private Action<int> _onSynthesize;
        private int _itemId;

        protected override void Awake()
        {
            base.Awake();

            if (_synthesizeButton != null)
            {
                _synthesizeButton.onClick.AddListener(OnSynthesizeClicked);
                _synthesizeButton.interactable = false;
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(OnCloseClicked);
            }
        }

        public void Bind(
            ItemDetailViewData data,
            Action<int> onSynthesize)
        {
            _onSynthesize = onSynthesize;
            Render(data);
        }

        public void Render(ItemDetailViewData data)
        {
            if (data == null)
            {
                _itemId = 0;
                _onSynthesize = null;
                SetText(string.Empty, string.Empty, string.Empty);
                SetSynthesizeInteractable(false);
                LoadIcon(string.Empty);
                return;
            }

            _itemId = data.ItemId;
            SetText(
                data.ItemName,
                $"数量: {data.Quantity}",
                data.Description);
            SetSynthesizeInteractable(data.CanSynthesize && !data.IsRequesting);

            if (!string.Equals(_boundIconAddress, data.IconAddress,
                    StringComparison.Ordinal))
            {
                LoadIcon(data.IconAddress);
            }
        }

        public void SetOnClosed(Action onClosed)
        {
            _onClosed = onClosed;
        }

        private void OnSynthesizeClicked()
        {
            if (_itemId > 0)
            {
                _onSynthesize?.Invoke(_itemId);
            }
        }

        private void OnCloseClicked()
        {
            UIManager.Instance.GoBack();
        }

        private void SetText(
            string itemName,
            string quantity,
            string description)
        {
            if (_itemNameText != null)
            {
                _itemNameText.text = itemName ?? string.Empty;
            }

            if (_quantityText != null)
            {
                _quantityText.text = quantity ?? string.Empty;
            }

            if (_descriptionText != null)
            {
                _descriptionText.text = description ?? string.Empty;
            }
        }

        private void SetSynthesizeInteractable(bool interactable)
        {
            if (_synthesizeButton != null)
            {
                _synthesizeButton.interactable = interactable;
            }
        }

        private void LoadIcon(string iconAddress)
        {
            ReleaseIcon();
            _boundIconAddress = iconAddress ?? string.Empty;

            if (_icon == null || string.IsNullOrWhiteSpace(_boundIconAddress))
            {
                return;
            }

            int loadVersion = _iconLoadVersion;
            _iconHandle = Addressables.LoadAssetAsync<Sprite>(_boundIconAddress);
            _hasIconHandle = true;

            _iconHandle.Completed += operation =>
            {
                if (loadVersion != _iconLoadVersion)
                {
                    return;
                }

                if (operation.Status != AsyncOperationStatus.Succeeded)
                {
                    LogError($"详情图标加载失败: {_boundIconAddress}");
                    return;
                }

                if (_icon != null)
                {
                    _icon.sprite = operation.Result;
                    _icon.preserveAspect = true;
                }
            };
        }

        protected override void OnClose()
        {
            Action onClosed = _onClosed;
            _onClosed = null;
            _onSynthesize = null;
            _itemId = 0;
            _boundIconAddress = string.Empty;
            ReleaseIcon();
            SetSynthesizeInteractable(false);

            base.OnClose();
            onClosed?.Invoke();
        }

        private void ReleaseIcon()
        {
            _iconLoadVersion++;

            if (_hasIconHandle && _iconHandle.IsValid())
            {
                Addressables.Release(_iconHandle);
            }

            _iconHandle = default;
            _hasIconHandle = false;

            if (_icon != null)
            {
                _icon.sprite = null;
            }
        }

        protected override void OnDestroy()
        {
            if (_synthesizeButton != null)
            {
                _synthesizeButton.onClick.RemoveListener(OnSynthesizeClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(OnCloseClicked);
            }

            ReleaseIcon();
            base.OnDestroy();
        }
    }
}
