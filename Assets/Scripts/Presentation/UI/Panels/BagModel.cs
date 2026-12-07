using System;
using System.Collections.Generic;
using Applications.PlayerAsset;
using Data.CommonData;
using Data.Config;

namespace Presentation.UI
{
    public enum BagLoadState
    {
        NotLoaded,
        Loading,
        Ready,
        Empty,
        Failed,
        Stale
    }

    public sealed class BagItemViewData
    {
        public int ItemId { get; }
        public string ItemName { get; }
        public string Description { get; }
        public string IconAddress { get; }
        public ItemType ItemType { get; }
        public CharacterRarity Rarity { get; }
        public long Quantity { get; }

        public BagItemViewData(
            int itemId,
            string itemName,
            string description,
            string iconAddress,
            ItemType itemType,
            CharacterRarity rarity,
            long quantity)
        {
            ItemId = itemId;
            ItemName = itemName ?? string.Empty;
            Description = description ?? string.Empty;
            IconAddress = iconAddress ?? string.Empty;
            ItemType = itemType;
            Rarity = rarity;
            Quantity = quantity;
        }
    }

    public sealed class ItemDetailViewData
    {
        public int ItemId { get; }
        public string ItemName { get; }
        public string Description { get; }
        public string IconAddress { get; }
        public long Quantity { get; }
        public bool IsCharacterShard { get; }
        public int TargetCharacterId { get; }
        public int RequiredQuantity { get; }
        public bool CanSynthesize { get; }
        public bool IsRequesting { get; }

        public ItemDetailViewData(
            int itemId,
            string itemName,
            string description,
            string iconAddress,
            long quantity,
            bool isCharacterShard,
            int targetCharacterId,
            int requiredQuantity,
            bool canSynthesize,
            bool isRequesting)
        {
            ItemId = itemId;
            ItemName = itemName ?? string.Empty;
            Description = description ?? string.Empty;
            IconAddress = iconAddress ?? string.Empty;
            Quantity = quantity;
            IsCharacterShard = isCharacterShard;
            TargetCharacterId = targetCharacterId;
            RequiredQuantity = requiredQuantity;
            CanSynthesize = canSynthesize;
            IsRequesting = isRequesting;
        }
    }

    public sealed class BagViewState
    {
        public BagLoadState LoadState { get; }
        public IReadOnlyList<BagItemViewData> Items { get; }
        public int? SelectedItemId { get; }
        public CollectionSortField SortField { get; }
        public CollectionSortDirection SortDirection { get; }
        public long AssetRevision { get; }
        public string ErrorMessage { get; }

        public BagViewState(
            BagLoadState loadState,
            IReadOnlyList<BagItemViewData> items,
            int? selectedItemId,
            CollectionSortField sortField,
            CollectionSortDirection sortDirection,
            long assetRevision,
            string errorMessage)
        {
            LoadState = loadState;
            Items = items ?? new List<BagItemViewData>();
            SelectedItemId = selectedItemId;
            SortField = sortField;
            SortDirection = sortDirection;
            AssetRevision = assetRevision;
            ErrorMessage = errorMessage ?? string.Empty;
        }
    }

    public interface IPlayerAssetReadModel
    {
        bool IsLoaded { get; }
        long AssetRevision { get; }
        IReadOnlyDictionary<int, long> Inventory { get; }
        bool IsCharacterOwned(int characterId);
    }

    public interface IPlayerAssetCommands
    {
        bool RequestSynthesis(int characterId);
    }

    public interface IItemCatalog
    {
        ItemConfig GetItem(int itemId);
        IReadOnlyList<ItemConfig> GetAllItems();
        CharacterCollectionConfig FindCollectionByShard(int itemId);
    }

    public sealed class PlayerAssetStoreReadModel : IPlayerAssetReadModel
    {
        private readonly PlayerAssetStore _store;

        public PlayerAssetStoreReadModel(PlayerAssetStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public bool IsLoaded => _store.IsLoaded;
        public long AssetRevision => _store.AssetRevision;
        public IReadOnlyDictionary<int, long> Inventory => _store.Inventory;

        public bool IsCharacterOwned(int characterId)
        {
            return _store.IsCharacterOwned(characterId);
        }
    }

    public sealed class ConfigManagerItemCatalog : IItemCatalog
    {
        public ItemConfig GetItem(int itemId)
        {
            if (!ConfigManager.Instance.IsInitialized)
            {
                return null;
            }

            return ConfigManager.Instance.GetConfig<ItemConfig>(itemId);
        }

        public IReadOnlyList<ItemConfig> GetAllItems()
        {
            if (!ConfigManager.Instance.IsInitialized)
            {
                return null;
            }

            return ConfigManager.Instance.GetAllConfig<ItemConfig>();
        }

        public CharacterCollectionConfig FindCollectionByShard(int itemId)
        {
            if (!ConfigManager.Instance.IsInitialized)
            {
                return null;
            }

            List<CharacterCollectionConfig> configs =
                ConfigManager.Instance.GetAllConfig<CharacterCollectionConfig>();

            if (configs == null)
            {
                return null;
            }

            foreach (CharacterCollectionConfig config in configs)
            {
                if (config != null
                    && config.Enabled
                    && config.ShardItemId == itemId)
                {
                    return config;
                }
            }

            return null;
        }
    }

    public sealed class PlayerAssetControllerCommands : IPlayerAssetCommands
    {
        private readonly PlayerAssetController _controller;

        public PlayerAssetControllerCommands(PlayerAssetController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        }

        public bool RequestSynthesis(int characterId)
        {
            return _controller.RequestSynthesis(characterId);
        }
    }

    /// <summary>
    /// Composition root for the default in-game inventory flow.
    /// The view does not need to know which application objects back the MVC flow.
    /// </summary>
    public static class BagControllerFactory
    {
        public static BagController CreateDefault()
        {
            PlayerAssetController assetController =
                PlayerAssetController.Instance;

            return new BagController(
                new BagModel(
                    new PlayerAssetStoreReadModel(assetController.Store),
                    new ConfigManagerItemCatalog()),
                new PlayerAssetControllerCommands(assetController));
        }
    }

    public sealed class BagModel
    {
        private readonly IPlayerAssetReadModel _assets;
        private readonly IItemCatalog _catalog;

        private CollectionSortField _sortField = CollectionSortField.Id;
        private CollectionSortDirection _sortDirection =
            CollectionSortDirection.Ascending;
        private int? _selectedItemId;
        private int? _pendingSynthesisItemId;

        public BagViewState State { get; private set; }
        public int? SelectedItemId => _selectedItemId;

        public BagModel(
            IPlayerAssetReadModel assets,
            IItemCatalog catalog)
        {
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            State = CreateState(BagLoadState.NotLoaded, new List<BagItemViewData>(), string.Empty);
        }

        public void SetLoading()
        {
            State = CreateState(BagLoadState.Loading, new List<BagItemViewData>(), string.Empty);
        }

        public void SetFailure(string errorMessage)
        {
            State = CreateState(
                BagLoadState.Failed,
                new List<BagItemViewData>(),
                errorMessage);
        }

        public void SetStale()
        {
            State = CreateState(BagLoadState.Stale, new List<BagItemViewData>(), string.Empty);
        }

        public void SetSort(
            CollectionSortField sortField,
            CollectionSortDirection sortDirection)
        {
            _sortField = sortField;
            _sortDirection = sortDirection;
            Rebuild();
        }

        public void SelectItem(int itemId)
        {
            _selectedItemId = itemId > 0 ? itemId : (int?)null;
            Rebuild();
        }

        public void ClearSelection()
        {
            _selectedItemId = null;
            Rebuild();
        }

        public void MarkSynthesisRequested(int itemId)
        {
            _pendingSynthesisItemId = itemId > 0 ? itemId : (int?)null;
        }

        public void ClearSynthesisRequest(int itemId)
        {
            if (_pendingSynthesisItemId == itemId)
            {
                _pendingSynthesisItemId = null;
            }
        }

        public void ResetTransientState()
        {
            _selectedItemId = null;
            _pendingSynthesisItemId = null;
        }

        public void Rebuild()
        {
            if (!_assets.IsLoaded)
            {
                State = CreateState(
                    BagLoadState.Loading,
                    new List<BagItemViewData>(),
                    string.Empty);
                return;
            }

            IReadOnlyList<ItemConfig> allConfigs = _catalog.GetAllItems();
            if (allConfigs == null)
            {
                SetFailure("物品配置不可用");
                return;
            }

            List<ItemConfig> visibleConfigs = new List<ItemConfig>();
            foreach (ItemConfig config in allConfigs)
            {
                if (config == null || !config.Enabled)
                {
                    continue;
                }

                if (!_assets.Inventory.TryGetValue(config.Id, out long quantity)
                    || quantity <= 0)
                {
                    continue;
                }

                visibleConfigs.Add(config);
            }

            CollectionSortUtility.SortItems(
                visibleConfigs,
                _assets.Inventory,
                _sortField,
                _sortDirection);

            List<BagItemViewData> items = new List<BagItemViewData>(visibleConfigs.Count);
            foreach (ItemConfig config in visibleConfigs)
            {
                _assets.Inventory.TryGetValue(config.Id, out long quantity);
                items.Add(new BagItemViewData(
                    config.Id,
                    config.ItemName,
                    config.Description,
                    config.IconAddress,
                    config.ItemType,
                    config.Rarity,
                    quantity));
            }

            BagLoadState loadState = items.Count == 0
                ? BagLoadState.Empty
                : BagLoadState.Ready;
            State = CreateState(loadState, items, string.Empty);
        }

        public ItemDetailViewData GetDetail(int itemId)
        {
            ItemConfig itemConfig = _catalog.GetItem(itemId);
            if (itemConfig == null || !itemConfig.Enabled)
            {
                return null;
            }

            long quantity = 0;
            if (_assets.IsLoaded)
            {
                _assets.Inventory.TryGetValue(itemId, out quantity);
            }

            bool isCharacterShard = itemConfig.ItemType == ItemType.CharacterShard;
            CharacterCollectionConfig collection = isCharacterShard
                ? _catalog.FindCollectionByShard(itemId)
                : null;
            bool canSynthesize = collection != null
                && _assets.IsLoaded
                && !_assets.IsCharacterOwned(collection.Id)
                && quantity >= collection.SynthesizeRequired;

            return new ItemDetailViewData(
                itemConfig.Id,
                itemConfig.ItemName,
                itemConfig.Description,
                itemConfig.IconAddress,
                quantity,
                isCharacterShard,
                collection == null ? 0 : collection.Id,
                collection == null ? 0 : collection.SynthesizeRequired,
                canSynthesize,
                _pendingSynthesisItemId == itemId);
        }

        public bool TryGetSynthesisTarget(
            int itemId,
            out int characterId,
            out string errorMessage)
        {
            characterId = 0;
            errorMessage = string.Empty;

            ItemDetailViewData detail = GetDetail(itemId);
            if (detail == null)
            {
                errorMessage = "物品配置不可用";
                return false;
            }

            if (!detail.IsCharacterShard || detail.TargetCharacterId <= 0)
            {
                errorMessage = "该物品不能合成角色";
                return false;
            }

            if (detail.IsRequesting)
            {
                errorMessage = "合成正在进行中";
                return false;
            }

            if (_assets.IsCharacterOwned(detail.TargetCharacterId))
            {
                errorMessage = "该角色已经拥有";
                return false;
            }

            if (detail.Quantity < detail.RequiredQuantity)
            {
                errorMessage = "碎片数量不足";
                return false;
            }

            characterId = detail.TargetCharacterId;
            return true;
        }

        private BagViewState CreateState(
            BagLoadState loadState,
            IReadOnlyList<BagItemViewData> items,
            string errorMessage)
        {
            return new BagViewState(
                loadState,
                items,
                _selectedItemId,
                _sortField,
                _sortDirection,
                _assets.AssetRevision,
                errorMessage);
        }

    }

}
