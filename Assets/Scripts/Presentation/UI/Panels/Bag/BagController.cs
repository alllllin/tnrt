using System;
using System.Collections.Generic;
using Presentation.UI;

namespace newtest
{
    public sealed class BagController : IDisposable
    {
        private readonly BagUI bagView;
        private readonly BagModel model;
        private long? selectedEntryId;
        private BagCategory currentCategory = BagCategory.All;
        private BagSort currentSort = BagSort.EntryId;
        private bool sortAscending = true;
        private bool disposed;

        public BagController(BagUI view, BagModel model)
        {
            bagView = view;
            this.model = model;

            bagView.SortChanged += HandleSortChanged;
            bagView.SortDirectionClicked += HandleSortDirectionClicked;
            bagView.ItemClicked += HandleItemClicked;
            bagView.categoryClicked += HandleCategoryClicked;
            model.Changed += Refresh;

            Refresh();
        }

        private void HandleItemClicked(long entryId)
        {
            if (disposed || model.Find(entryId) == null) return;

            selectedEntryId = entryId;
            Refresh();
        }

        private void HandleCategoryClicked(BagCategory category)
        {
            if (disposed || currentCategory == category) return;

            currentCategory = category;
            selectedEntryId = null;
            Refresh();
            bagView.ScrollItemsToTop();
        }

        private void HandleSortChanged(BagSort sort)
        {
            if (disposed || currentSort == sort) return;
            currentSort = sort;
            Refresh();
            bagView.ScrollItemsToTop();
        }

        private void HandleSortDirectionClicked()
        {
            if (disposed) return;

            sortAscending = !sortAscending;
            Refresh();
            bagView.ScrollItemsToTop();
        }

        private int CompareItems(BagItem a, BagItem b)
        {
            // 降序通过交换左右操作数实现，避免对比较结果取负的边界问题。
            BagItem left = sortAscending ? a : b;
            BagItem right = sortAscending ? b : a;

            int result;
            switch (currentSort)
            {
                case BagSort.Name:
                    // 明确使用序号比较，结果不受设备语言影响；不是拼音或自然数排序。
                    result = StringComparer.Ordinal.Compare(left.Name, right.Name);
                    break;
                case BagSort.EntryId:
                    result = left.EntryId.CompareTo(right.EntryId);
                    break;
                case BagSort.Count:
                    result = left.Count.CompareTo(right.Count);
                    break;
                case BagSort.Quality:
                    result = ((int)left.Quality).CompareTo((int)right.Quality);
                    break;
                default:
                    result = 0;
                    break;
            }

            // 主字段相同时，始终以唯一 ID 升序打破平局，避免同值物品乱跳。
            return result != 0 ? result : a.EntryId.CompareTo(b.EntryId);
        }

        private void Refresh()
        {
            if (disposed) return;

            if (selectedEntryId.HasValue && model.Find(selectedEntryId.Value) == null)
                selectedEntryId = null;

            IReadOnlyList<BagItem> sourceItems = model.GetItems();
            var displayItems = new List<ItemViewData>();

            var filteredItems = new List<BagItem>();
            for (int i = 0; i < sourceItems.Count; i++)
            {
                BagItem item = sourceItems[i];
                if (currentCategory == BagCategory.All || item.Category == currentCategory)
                    filteredItems.Add(item);
            }

            filteredItems.Sort(CompareItems);

            for (int i = 0; i < filteredItems.Count; i++)
            {
                BagItem source = filteredItems[i];
                displayItems.Add(new ItemViewData
                {
                    EntryId = source.EntryId,
                    Name = source.Name,
                    Count = source.Count,
                    Quality = source.Quality,
                    IconAddress = source.IconAddress,
                    category = source.Category,
                    IsSelected = selectedEntryId == source.EntryId
                });
            }

            // 页签上的数字按"物品种类数"统计，必须基于未过滤的全量列表。
            var categoryCounts = new Dictionary<BagCategory, int>();
            for (int i = 0; i < sourceItems.Count; i++)
            {
                BagCategory category = sourceItems[i].Category;
                categoryCounts.TryGetValue(category, out int count);
                categoryCounts[category] = count + 1;
            }

            categoryCounts[BagCategory.All] = sourceItems.Count;

            bagView.Render(
                displayItems,
                currentCategory,
                currentSort,
                sortAscending,
                categoryCounts,
                sourceItems.Count,
                model.Gold);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            bagView.SortChanged -= HandleSortChanged;
            bagView.SortDirectionClicked -= HandleSortDirectionClicked;
            bagView.ItemClicked -= HandleItemClicked;
            bagView.categoryClicked -= HandleCategoryClicked;
            model.Changed -= Refresh;
            bagView.HideSortMenu();
        }
    }
}
