using System.Collections.Generic;

namespace Data.CommonData
{
    /// <summary>
    /// 玩家资产快照中的物品数量。
    /// </summary>
    public sealed class PlayerAssetItemData
    {
        public int ItemId { get; }
        public long Quantity { get; }

        public PlayerAssetItemData(int itemId, long quantity)
        {
            ItemId = itemId;
            Quantity = quantity;
        }
    }

    /// <summary>
    /// 服务端返回的玩家完整资产快照。
    /// </summary>
    public sealed class PlayerAssetSnapshotData
    {
        public long PlayerId { get; }
        public long Gold { get; }
        public long AssetRevision { get; }
        public IReadOnlyList<PlayerAssetItemData> Inventory { get; }
        public IReadOnlyList<int> OwnedCharacters { get; }

        public PlayerAssetSnapshotData(
            long playerId,
            long gold,
            long assetRevision,
            IReadOnlyList<PlayerAssetItemData> inventory,
            IReadOnlyList<int> ownedCharacters)
        {
            PlayerId = playerId;
            Gold = gold;
            AssetRevision = assetRevision;
            Inventory = inventory;
            OwnedCharacters = ownedCharacters;
        }
    }
}
