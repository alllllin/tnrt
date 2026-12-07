using System;
using System.Collections.Generic;
using Data.CommonData;

namespace Applications.PlayerAsset
{
    /// <summary>
    /// 当前登录账号的运行时资产缓存。
    /// </summary>
    public sealed class PlayerAssetStore
    {
        private readonly Dictionary<int, long> _inventory =
            new Dictionary<int, long>();
        private readonly HashSet<int> _ownedCharacters =
            new HashSet<int>();

        public long PlayerId { get; private set; }
        public long Gold { get; private set; }
        public long AssetRevision { get; private set; }
        public bool IsLoaded { get; private set; }

        public IReadOnlyDictionary<int, long> Inventory => _inventory;
        public IReadOnlyCollection<int> OwnedCharacters => _ownedCharacters;

        public bool IsCharacterOwned(int characterId)
        {
            return _ownedCharacters.Contains(characterId);
        }

        internal void ApplySnapshot(PlayerAssetSnapshotData snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Dictionary<int, long> newInventory =
                new Dictionary<int, long>();

            foreach (PlayerAssetItemData item in snapshot.Inventory)
            {
                if (item.ItemId <= 0 || item.Quantity <= 0)
                {
                    throw new InvalidOperationException(
                        "玩家物品数据无效");
                }

                if (newInventory.ContainsKey(item.ItemId))
                {
                    throw new InvalidOperationException(
                        $"玩家物品 ID 重复: {item.ItemId}");
                }

                newInventory.Add(item.ItemId, item.Quantity);
            }

            HashSet<int> newCharacters = new HashSet<int>();
            foreach (int characterId in snapshot.OwnedCharacters)
            {
                if (characterId <= 0 || !newCharacters.Add(characterId))
                {
                    throw new InvalidOperationException(
                        $"玩家角色数据无效: {characterId}");
                }
            }

            // 快照是服务器的完整状态，因此直接替换旧账号数据。
            _inventory.Clear();
            foreach (KeyValuePair<int, long> pair in newInventory)
            {
                _inventory.Add(pair.Key, pair.Value);
            }

            _ownedCharacters.Clear();
            foreach (int characterId in newCharacters)
            {
                _ownedCharacters.Add(characterId);
            }

            PlayerId = snapshot.PlayerId;
            Gold = snapshot.Gold;
            AssetRevision = snapshot.AssetRevision;
            IsLoaded = true;
        }

        /// <summary>
        /// 应用服务器返回的合成增量，UI 不直接修改资产集合。
        /// </summary>
        internal void ApplySynthesisResult(
            int characterId,
            int shardItemId,
            long remainingQuantity,
            long assetRevision)
        {
            if (!IsLoaded)
            {
                throw new InvalidOperationException("玩家资产尚未加载");
            }

            if (characterId <= 0
                || shardItemId <= 0
                || remainingQuantity < 0
                || assetRevision <= 0)
            {
                throw new InvalidOperationException("角色合成增量数据无效");
            }

            if (assetRevision < AssetRevision)
            {
                throw new InvalidOperationException("角色合成资产版本过旧");
            }

            if (remainingQuantity == 0)
            {
                _inventory.Remove(shardItemId);
            }
            else
            {
                _inventory[shardItemId] = remainingQuantity;
            }

            _ownedCharacters.Add(characterId);
            AssetRevision = assetRevision;
        }

        /// <summary>
        /// 应用服务器确认后的金币和资产版本。
        /// </summary>
        internal void ApplyGoldResult(long gold, long assetRevision)
        {
            if (!IsLoaded || gold < 0 || assetRevision <= 0 || assetRevision < AssetRevision)
            {
                throw new InvalidOperationException("金币增量数据无效");
            }

            Gold = gold;
            AssetRevision = assetRevision;
        }

        /// <summary>
        /// 应用服务器确认的抽卡结果。抽卡扣金币和增加碎片已经在服务器事务中完成，客户端只更新缓存。
        /// </summary>
        internal void ApplyGachaResult(
            long gold,
            long assetRevision,
            IReadOnlyList<GachaDrawResult> results)
        {
            if (!IsLoaded || gold < 0 || assetRevision <= 0
                || assetRevision < AssetRevision || results == null
                || results.Count <= 0 || results.Count > 10)
            {
                throw new InvalidOperationException("抽卡资产结果无效");
            }

            Dictionary<int, long> additions = new Dictionary<int, long>();
            foreach (GachaDrawResult result in results)
            {
                if (result == null || result.ShardItemId <= 0 || result.Quantity <= 0)
                {
                    throw new InvalidOperationException("抽卡碎片结果无效");
                }

                if (additions.TryGetValue(result.ShardItemId, out long currentQuantity))
                {
                    additions[result.ShardItemId] = checked(currentQuantity + result.Quantity);
                }
                else
                {
                    additions.Add(result.ShardItemId, result.Quantity);
                }
            }

            // 先完成全部校验和聚合，再一次性修改缓存，避免异常时只应用部分抽卡结果。
            Dictionary<int, long> newInventory = new Dictionary<int, long>(_inventory);
            foreach (KeyValuePair<int, long> addition in additions)
            {
                if (newInventory.TryGetValue(addition.Key, out long currentQuantity))
                {
                    newInventory[addition.Key] = checked(currentQuantity + addition.Value);
                }
                else
                {
                    newInventory.Add(addition.Key, addition.Value);
                }
            }

            _inventory.Clear();
            foreach (KeyValuePair<int, long> pair in newInventory)
            {
                _inventory.Add(pair.Key, pair.Value);
            }

            Gold = gold;
            AssetRevision = assetRevision;
        }

        public void Clear()
        {
            PlayerId = 0;
            Gold = 0;
            AssetRevision = 0;
            IsLoaded = false;

            _inventory.Clear();
            _ownedCharacters.Clear();
        }
    }
}
