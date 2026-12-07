using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Applications.Bag;
using Data.CommonData;
using Data.Config;
using Infrastructure.Common;
using Presentation.UI;
namespace newtest
{
    public sealed class BagModel
    {
        private readonly List<BagItem> items;
        private readonly ReadOnlyCollection<BagItem> readOnlyItems;//?

        public event Action Changed;

        public BagModel(IEnumerable<BagItem> initialItems)
        {
            items = new List<BagItem>();
            Fill(initialItems);
            readOnlyItems = items.AsReadOnly();
        }

        public IReadOnlyList<BagItem> GetItems()
        {
            return readOnlyItems;
        }

        public BagItem Find(long id)
        {
            int index = FindIndex(id);
            return index >= 0?items[index]: null;
        }

        public bool SetCount(long id, long count)
        {
            if(count < 0) return false;
            int index = FindIndex(id);
            if(index < 0) return false;
            BagItem item = items[index];
            if(item.Count == count) return false;
            if(count == 0) items.RemoveAt(index);
            else items[index] = item.WithCount(count);
            Changed?.Invoke();
            return true; 
        }

        /// <summary>
        /// 金币和物品同属"玩家持有"，因此随背包快照一起更新；
        /// 模块暂时仍叫 Bag，语义上承担持有物。
        /// </summary>
        public long Gold { get; private set; }

        /// <summary>
        /// 用服务器快照替换整张表：名称/描述/分类/品质来自物品表，数量以服务器为准。
        /// </summary>
        public void ApplySnapshot(BagSnapshotResponse response)
        {
            Gold = response?.Gold ?? 0;

            if (!ConfigManager.Instance.IsInitialized)
            {
                LogUtils.Warning("[BagModel] 配置表未初始化，无法组装背包");
                ReplaceAll(Array.Empty<BagItem>());
                return;
            }

            IReadOnlyList<BagSnapshotItem> snapshot = response?.Items;
            var merged = new List<BagItem>(snapshot?.Count ?? 0);
            if (snapshot != null)
            {
                foreach (BagSnapshotItem entry in snapshot)
                {
                    ItemConfig config = ConfigManager.Instance.GetConfig<ItemConfig>(entry.ItemId);
                    // 配置缺失或已下架：契约约定两端配置一致，这里只做防御，避免空引用。
                    if (config == null || !config.Enabled) continue;

                    merged.Add(new BagItem(
                        config.Id,
                        config.ItemName,
                        entry.Quantity,
                        // ItemType 与 BagCategory 数值一一对应（见 docs/Bag-Contract.md）。
                        (BagCategory)(int)config.ItemType,
                        config.Description,
                        config.ItemType == ItemType.Consumable,
                        // Rarity 的枚举值 0-3 直接落到 BagQuality 的前四档，用于排序。
                        (BagQuality)(int)config.Rarity,
                        config.IconAddress));
                }
            }

            ReplaceAll(merged);
        }

        /// <summary>
        /// 整表替换。校验规则与构造保持一致：不允许空项、不允许重复 ID。
        /// </summary>
        public void ReplaceAll(IEnumerable<BagItem> newItems)
        {
            Fill(newItems);
            Changed?.Invoke();
        }

        private void Fill(IEnumerable<BagItem> newItems)
        {
            if(newItems == null) throw new ArgumentException(nameof(newItems));

            var validated = new List<BagItem>();
            var ids = new HashSet<long>();

            foreach(BagItem item in newItems)
            {
                if(item == null) throw new  ArgumentException("物品为空");
                if(!ids.Add(item.EntryId))  throw new ArgumentException("ID重复");
                validated.Add(item);
            }

            items.Clear();
            items.AddRange(validated);
        }

        private int FindIndex(long id)
        {
            for(int i = 0; i < items.Count; i++)
            {
                if(items[i].EntryId ==id) return i;
            }
            return -1;
        }
    }
}