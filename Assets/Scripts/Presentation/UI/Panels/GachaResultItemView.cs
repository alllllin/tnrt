using Data.CommonData;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using TMPro;

namespace Presentation.UI
{
    /// <summary>
    /// 抽卡结果中的单个碎片条目，只负责显示配置图标、名称和本次数量。
    /// </summary>
    public sealed class GachaResultItemView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _itemNameText;
        [SerializeField] private TMP_Text _quantityText;

        private AsyncOperationHandle<Sprite> _iconHandle;
        private bool _hasIconHandle;
        private int _iconLoadVersion;

        public void Bind(ItemConfig itemConfig, long quantity)
        {
            if (itemConfig == null)
            {
                return;
            }

            if (_itemNameText != null)
            {
                _itemNameText.text = itemConfig.ItemName;
            }

            if (_quantityText != null)
            {
                _quantityText.text = $"x{quantity}";
            }

            LoadIcon(itemConfig.IconAddress);
        }

        private void LoadIcon(string iconAddress)
        {
            ReleaseIcon();
            if (_icon == null || string.IsNullOrWhiteSpace(iconAddress))
            {
                return;
            }

            int loadVersion = _iconLoadVersion;
            _iconHandle = Addressables.LoadAssetAsync<Sprite>(iconAddress);
            _hasIconHandle = true;
            _iconHandle.Completed += operation =>
            {
                if (loadVersion != _iconLoadVersion)
                {
                    return;
                }

                if (operation.Status != AsyncOperationStatus.Succeeded)
                {
                    Debug.LogError($"[GachaResultItemView] 图标加载失败: {iconAddress}");
                    return;
                }

                if (_icon != null)
                {
                    _icon.sprite = operation.Result;
                    _icon.preserveAspect = true;
                }
            };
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

        private void OnDestroy()
        {
            ReleaseIcon();
        }
    }
}
