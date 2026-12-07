using System.Collections.Generic;
using Applications.PlayerAsset;
using Applications.Procedure;
using Data.CommonData;
using Data.Config;
using Infrastructure.EventSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 已拥有角色的全屏展示页面，不负责角色养成和战斗属性。
    /// </summary>
    public sealed class CharacterUI : UIBase
    {
        [Header("角色列表")]
        [SerializeField] private Transform _characterContent;
        [SerializeField] private CharacterItemView _characterPrefab;
        [SerializeField] private GameObject _emptyState;

        [Header("排序")]
        [SerializeField] private TMP_Dropdown _sortFieldDropdown;
        [SerializeField] private TMP_Dropdown _sortDirectionDropdown;

        [Header("页面按钮")]
        [SerializeField] private Button _closeButton;

        private readonly List<CharacterItemView> _characterViews =
            new List<CharacterItemView>();
        private CollectionSortField _sortField = CollectionSortField.Id;
        private CollectionSortDirection _sortDirection =
            CollectionSortDirection.Ascending;
        private bool _suppressSortCallbacks;

        protected override void Awake()
        {
            base.Awake();

            _closeButton?.onClick.AddListener(OnCloseClicked);
            _sortFieldDropdown?.onValueChanged.AddListener(OnSortFieldChanged);
            _sortDirectionDropdown?.onValueChanged.AddListener(OnSortDirectionChanged);
            ConfigureSortDropdowns();
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);
            EventBus.Subscribe<PlayerAssetSynthesisCompletedEvent>(
                this,
                OnSynthesisCompleted);
            EventBus.Subscribe<PlayerAssetLoadCompletedEvent>(
                this,
                OnAssetLoadCompleted);
            RefreshCharacterList();
        }

        protected override void OnClose()
        {
            ClearCharacterViews();
            base.OnClose();
        }

        private void ConfigureSortDropdowns()
        {
            _suppressSortCallbacks = true;

            if (_sortFieldDropdown != null)
            {
                _sortFieldDropdown.ClearOptions();
                _sortFieldDropdown.AddOptions(new List<string>
                {
                    "ID",
                    "等级",
                    "名称"
                });
                _sortFieldDropdown.SetValueWithoutNotify((int)_sortField);
            }

            if (_sortDirectionDropdown != null)
            {
                _sortDirectionDropdown.ClearOptions();
                _sortDirectionDropdown.AddOptions(new List<string>
                {
                    "升序",
                    "降序"
                });
                _sortDirectionDropdown.SetValueWithoutNotify((int)_sortDirection);
            }

            _suppressSortCallbacks = false;
        }

        private void OnSortFieldChanged(int value)
        {
            if (_suppressSortCallbacks)
            {
                return;
            }

            _sortField = value switch
            {
                1 => CollectionSortField.Rarity,
                2 => CollectionSortField.Name,
                _ => CollectionSortField.Id
            };
            RefreshCharacterList();
        }

        private void OnSortDirectionChanged(int value)
        {
            if (_suppressSortCallbacks)
            {
                return;
            }

            _sortDirection = value == 1
                ? CollectionSortDirection.Descending
                : CollectionSortDirection.Ascending;
            RefreshCharacterList();
        }

        private void RefreshCharacterList()
        {
            ClearCharacterViews();

            PlayerAssetStore store = PlayerAssetController.Instance.Store;
            if (!store.IsLoaded)
            {
                LogWarning("玩家资产尚未加载，无法显示角色");
                SetEmptyState(true);
                return;
            }

            if (_characterContent == null || _characterPrefab == null)
            {
                LogError("角色列表引用未配置完整");
                SetEmptyState(true);
                return;
            }

            List<CharacterCollectionConfig> ownedConfigs =
                new List<CharacterCollectionConfig>();
            foreach (int characterId in store.OwnedCharacters)
            {
                CharacterCollectionConfig config =
                    ConfigManager.Instance.GetConfig<CharacterCollectionConfig>(characterId);
                if (config == null || !config.Enabled)
                {
                    LogWarning($"找不到已拥有角色的有效配置: {characterId}");
                    continue;
                }

                ownedConfigs.Add(config);
            }

            CollectionSortUtility.SortCharacters(
                ownedConfigs,
                _sortField,
                _sortDirection);

            foreach (CharacterCollectionConfig config in ownedConfigs)
            {
                CharacterItemView characterView =
                    Instantiate(_characterPrefab, _characterContent, false);
                characterView.Bind(config.Id, config.IconAddress);
                _characterViews.Add(characterView);
            }

            SetEmptyState(_characterViews.Count == 0);
        }

        private void OnSynthesisCompleted(PlayerAssetSynthesisCompletedEvent evt)
        {
            RefreshCharacterList();
        }

        private void OnAssetLoadCompleted(PlayerAssetLoadCompletedEvent evt)
        {
            RefreshCharacterList();
        }

        private void OnCloseClicked()
        {
            UIManager.Instance.GoBack();
        }

        private void SetEmptyState(bool visible)
        {
            _emptyState?.SetActive(visible);
        }

        private void ClearCharacterViews()
        {
            foreach (CharacterItemView characterView in _characterViews)
            {
                if (characterView != null)
                {
                    Destroy(characterView.gameObject);
                }
            }

            _characterViews.Clear();
        }

        protected override void OnDestroy()
        {
            _closeButton?.onClick.RemoveListener(OnCloseClicked);
            _sortFieldDropdown?.onValueChanged.RemoveListener(OnSortFieldChanged);
            _sortDirectionDropdown?.onValueChanged.RemoveListener(OnSortDirectionChanged);
            ClearCharacterViews();
            base.OnDestroy();
        }
    }
}
