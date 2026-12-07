using System;
using System.Collections.Generic;
using Applications.Bag;
using Data.CommonData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    public class BagUI : UIBase
    {
        [SerializeField] private LoopGridView itemList;
        [SerializeField] private BagCategoryButton[] categoryButtons;
        [SerializeField] private Button sortButton;
        [SerializeField] private TMP_Text sortLabel;
        [SerializeField] private BagSortMenuView sortMenu;
        [SerializeField] private Button sortDirectionButton;
        [SerializeField] private TMP_Text sortDirectionText;
        [SerializeField] private RectTransform sortDir;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text totalCountText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private Button addGoldButton;

        public event Action<long> ItemClicked;
        public event Action<BagCategory> categoryClicked;
        public event Action<BagSort> SortChanged;
        public event Action SortDirectionClicked;

        private readonly List<ItemViewData> items = new List<ItemViewData>();

        // 页面只在打开期间持有 Model 与 Controller，关闭时释放。
        private newtest.BagModel model;
        private newtest.BagController controller;
        private BagIconCache iconCache;

        protected override void Awake()
        {
            base.Awake();
            itemList.SetBindHandler(BindItem);

            sortButton.onClick.AddListener(HandleSortButtonClicked);
            sortMenu.SortSelected += HandleSortSelected;
            sortDirectionButton.onClick.AddListener(HandleSortDirectionClicked);
            foreach (BagCategoryButton categoryButton in categoryButtons)
                categoryButton.Clicked += HandleCategoryClicked;

            if (closeButton != null)
                closeButton.onClick.AddListener(HandleCloseClicked);

            if (addGoldButton != null)
                addGoldButton.onClick.AddListener(HandleAddGoldClicked);
        }

        public void Render(
            IReadOnlyList<ItemViewData> newItems,
            BagCategory selectedCategory,
            BagSort sort,
            bool ascending,
            IReadOnlyDictionary<BagCategory, int> categoryCounts,
            int totalCount,
            long gold)
        {
            sortLabel.text = GetSortLabel(sort);
            sortMenu.SetSelected(sort);
            // 显示当前状态：显示“升序”时，点击会切换为降序。
            sortDirectionText.text = ascending ? "升序 ↑" : "降序 ↓";
            SetSortDirectionVisual(ascending);
            items.Clear();
            for (int i = 0; i < newItems.Count; i++)
                items.Add(newItems[i]);

            // 即使数量不变，你的 LoopGridView 也会重绑可见格子。
            itemList.SetItemCount(items.Count);

            foreach (BagCategoryButton categoryButton in categoryButtons)
            {
                categoryButton.SetSelected(selectedCategory);
                categoryCounts.TryGetValue(categoryButton.Category, out int categoryCount);
                categoryButton.SetCount(categoryCount);
            }

            if (totalCountText != null)
            {
                totalCountText.text = totalCount.ToString();
            }

            if (goldText != null)
            {
                goldText.text = gold.ToString();
            }
        }

        private static string GetSortLabel(BagSort sort)
        {
            switch (sort)
            {
                case BagSort.Name: return "名字";
                case BagSort.EntryId: return "ID";
                case BagSort.Count: return "数量";
                case BagSort.Quality: return "品质";
                default: return "ID";
            }
        }

        private void BindItem(int index, GameObject cellObject)
        {
            if (index < 0 || index >= items.Count) return;

            BagItemCell cell = cellObject.GetComponent<BagItemCell>();
            cell.Bind(items[index], HandleItemClicked, iconCache);
        }

        public void ScrollItemsToTop()
        {
            itemList.ScrollToTop();
        }

        public void HideSortMenu()
        {
            sortMenu.Hide();
        }

        private void HandleSortButtonClicked()
        {
            sortMenu.Toggle();
        }

        private void HandleSortSelected(BagSort sort)
        {
            SortChanged?.Invoke(sort);
        }

        private void HandleItemClicked(long entryId)
        {
            HideSortMenu();
            ItemClicked?.Invoke(entryId);

            BagItem item = model?.Find(entryId);
            if (item == null) return;

            UIManager.Instance.OpenPopupUI<BagDetailView>(null, popup =>
                popup.Render(new BagDetailViewData
                {
                    Name = item.Name,
                    Description = item.Description,
                    Count = item.Count,
                    Quality = item.Quality,
                    Category = item.Category,
                    IconAddress = item.IconAddress
                }, iconCache));
        }

        private void HandleCategoryClicked(BagCategory category)
        {
            HideSortMenu();
            categoryClicked?.Invoke(category);
        }

        private void HandleSortDirectionClicked()
        {
            HideSortMenu();
            SortDirectionClicked?.Invoke();
        }

        private void SetSortDirectionVisual(bool ascending)
        {
            float angle = ascending ? 180f : 0f;
            sortDir.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);
            if (controller != null) return;

            model = new newtest.BagModel(Array.Empty<BagItem>());
            iconCache = new BagIconCache();
            controller = new newtest.BagController(this, model);

            BagGateway.Instance.SnapshotReceived += HandleSnapshotReceived;
            BagGateway.Instance.SnapshotFailed += HandleSnapshotFailed;
            BagGateway.Instance.RequestSnapshot();
        }

        protected override void OnClose()
        {
            Teardown();
        }

        private void HandleSnapshotReceived(BagSnapshotResponse response)
        {
            model?.ApplySnapshot(response);
        }

        private void HandleSnapshotFailed(int result)
        {
            Debug.LogWarning($"[BagUI] 背包请求失败 result={result}");
        }

        // 关闭与销毁都会走这里，因此必须可重复调用。
        private void Teardown()
        {
            BagGateway.Instance.SnapshotReceived -= HandleSnapshotReceived;
            BagGateway.Instance.SnapshotFailed -= HandleSnapshotFailed;

            controller?.Dispose();
            controller = null;
            model = null;

            iconCache?.Dispose();
            iconCache = null;
        }

        // 关闭按钮只负责“我要关这个页面”，真正的关闭由 UIManager 执行：
        // UIManager.CloseTopFullScreenUI() → UIBase.Close() → OnClose()。
        private void HandleCloseClicked()
        {
            UIManager.Instance.GoBack();
        }

        // 加金币功能尚未实现，先给个明确反馈。
        private void HandleAddGoldClicked()
        {
            UIManager.Instance.ShowToast("功能开发中");
        }

        protected override void OnDestroy()
        {
            Teardown();

            foreach (BagCategoryButton categoryButton in categoryButtons)
                categoryButton.Clicked -= HandleCategoryClicked;

            sortButton.onClick.RemoveListener(HandleSortButtonClicked);
            sortMenu.SortSelected -= HandleSortSelected;
            sortDirectionButton.onClick.RemoveListener(HandleSortDirectionClicked);

            if (closeButton != null)
                closeButton.onClick.RemoveListener(HandleCloseClicked);

            if (addGoldButton != null)
                addGoldButton.onClick.RemoveListener(HandleAddGoldClicked);

            base.OnDestroy();
        }
    }
}
