using Infrastructure.Common;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 角色列表中的单个角色头像，只负责图标加载和悬停高亮。
    /// </summary>
    public sealed class CharacterItemView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image _icon;
        [SerializeField] private GameObject _selectedFrame;

        private AsyncOperationHandle<Sprite> _iconHandle;
        private bool _hasIconHandle;
        private int _iconLoadVersion;
        private int _characterId;
        private bool _isPointerOver;

        public int CharacterId => _characterId;

        public void Bind(int characterId, string iconAddress)
        {
            ClearIcon();
            _characterId = characterId;
            _isPointerOver = false;
            RefreshHighlight();

            if (_icon == null)
            {
                LogUtils.Error("[CharacterItemView] Icon 引用为空");
                return;
            }

            if (string.IsNullOrWhiteSpace(iconAddress))
            {
                LogUtils.Error($"[CharacterItemView] 角色 {characterId} 的图标地址为空");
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
                    LogUtils.Error($"[CharacterItemView] 图标加载失败: {iconAddress}");
                    return;
                }

                if (_icon != null)
                {
                    _icon.sprite = operation.Result;
                    _icon.preserveAspect = true;
                }
            };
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
                _selectedFrame.SetActive(_isPointerOver);
            }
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
            ClearIcon();
        }
    }
}
