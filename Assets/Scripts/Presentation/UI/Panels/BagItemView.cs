using System;
using Infrastructure.Common;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// Visual representation of one inventory item.
    /// It does not read or mutate player assets.
    /// </summary>
    public sealed class BagItemView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _itemNameText;
        [SerializeField] private TMP_Text _quantityText;
        [SerializeField] private Button _clickButton;
        [SerializeField] private GameObject _selectedFrame;

        private Action<int> _onClicked;
        private AsyncOperationHandle<Sprite> _iconHandle;
        private bool _hasIconHandle;
        private int _iconLoadVersion;
        private string _boundIconAddress;
        private int _itemId;
        private bool _isPointerOver;
        private bool _isSelected;

        public int ItemId => _itemId;

        private void Awake()
        {
            if (_clickButton == null && _icon != null)
            {
                _clickButton = _icon.GetComponent<Button>();
            }

            if (_clickButton != null)
            {
                _clickButton.onClick.AddListener(OnClick);
            }
            else
            {
                LogUtils.Error("[BagItemView] 物品点击按钮未配置");
            }

            SetSelected(false);
        }

        public void Bind(BagItemViewData data, Action<int> onClicked)
        {
            if (data == null)
            {
                ClearBinding();
                return;
            }

            _onClicked = onClicked;
            _itemId = data.ItemId;
            SetSelected(false);

            if (_itemNameText != null)
            {
                _itemNameText.text = data.ItemName;
            }

            if (_quantityText != null)
            {
                _quantityText.text = data.Quantity.ToString();
            }

            if (!string.Equals(_boundIconAddress, data.IconAddress,
                    StringComparison.Ordinal))
            {
                LoadIcon(data.IconAddress);
            }
        }

        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            RefreshHighlight();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isPointerOver = true;
            RefreshHighlight();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPointerOver = false;
            RefreshHighlight();
        }

        private void RefreshHighlight()
        {
            if (_selectedFrame != null)
            {
                _selectedFrame.SetActive(_isSelected || _isPointerOver);
            }
        }

        private void OnClick()
        {
            if (_itemId <= 0)
            {
                LogUtils.Warning("[BagItemView] 当前视图没有绑定有效物品");
                return;
            }

            _onClicked?.Invoke(_itemId);
        }

        private void LoadIcon(string iconAddress)
        {
            ClearIcon();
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
                    LogUtils.Error(
                        $"[BagItemView] 图标加载失败: {_boundIconAddress}");
                    return;
                }

                if (_icon != null)
                {
                    _icon.sprite = operation.Result;
                    _icon.preserveAspect = true;
                }
            };
        }

        private void ClearBinding()
        {
            _itemId = 0;
            _onClicked = null;
            _boundIconAddress = string.Empty;
            ClearIcon();
        }

        private void ClearIcon()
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

        private void OnDestroy()
        {
            if (_clickButton != null)
            {
                _clickButton.onClick.RemoveListener(OnClick);
            }

            ClearBinding();
        }
    }
}
