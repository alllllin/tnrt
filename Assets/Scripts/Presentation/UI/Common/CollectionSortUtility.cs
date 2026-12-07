using System;
using System.Collections.Generic;
using Data.CommonData;

namespace Presentation.UI
{
    /// <summary>
    /// 收藏列表可用的排序字段。数量只对背包物品有效。
    /// </summary>
    public enum CollectionSortField
    {
        Id = 0,
        Rarity = 1,
        Name = 2,
        Quantity = 3
    }

    public enum CollectionSortDirection
    {
        Ascending = 0,
        Descending = 1
    }

    /// <summary>
    /// 只处理展示顺序，不修改玩家资产和配置数据。
    /// </summary>
    public static class CollectionSortUtility
    {
        public static void SortItems(
            List<ItemConfig> configs,
            IReadOnlyDictionary<int, long> quantities,
            CollectionSortField field,
            CollectionSortDirection direction)
        {
            if (configs == null)
            {
                return;
            }

            configs.Sort((left, right) =>
            {
                int comparison = CompareItems(left, right, quantities, field);
                return ApplyDirection(comparison, direction);
            });
        }

        public static void SortCharacters(
            List<CharacterCollectionConfig> configs,
            CollectionSortField field,
            CollectionSortDirection direction)
        {
            if (configs == null)
            {
                return;
            }

            configs.Sort((left, right) =>
            {
                int comparison = CompareCharacters(left, right, field);
                return ApplyDirection(comparison, direction);
            });
        }

        private static int CompareItems(
            ItemConfig left,
            ItemConfig right,
            IReadOnlyDictionary<int, long> quantities,
            CollectionSortField field)
        {
            int comparison = field switch
            {
                CollectionSortField.Rarity => left.Rarity.CompareTo(right.Rarity),
                CollectionSortField.Name => string.CompareOrdinal(
                    left.ItemName ?? string.Empty,
                    right.ItemName ?? string.Empty),
                CollectionSortField.Quantity => GetQuantity(
                    quantities,
                    left.Id).CompareTo(GetQuantity(quantities, right.Id)),
                _ => left.Id.CompareTo(right.Id)
            };

            return comparison != 0
                ? comparison
                : left.Id.CompareTo(right.Id);
        }

        private static int CompareCharacters(
            CharacterCollectionConfig left,
            CharacterCollectionConfig right,
            CollectionSortField field)
        {
            int comparison = field switch
            {
                CollectionSortField.Rarity => left.Rarity.CompareTo(right.Rarity),
                CollectionSortField.Name => string.CompareOrdinal(
                    left.CharacterName ?? string.Empty,
                    right.CharacterName ?? string.Empty),
                _ => left.Id.CompareTo(right.Id)
            };

            return comparison != 0
                ? comparison
                : left.Id.CompareTo(right.Id);
        }

        private static long GetQuantity(
            IReadOnlyDictionary<int, long> quantities,
            int itemId)
        {
            return quantities != null && quantities.TryGetValue(itemId, out long quantity)
                ? quantity
                : 0;
        }

        private static int ApplyDirection(
            int comparison,
            CollectionSortDirection direction)
        {
            return direction == CollectionSortDirection.Descending
                ? -comparison
                : comparison;
        }
    }
}
