using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI {

[RequireComponent(typeof(ScrollRect))]
public class LoopGridView : MonoBehaviour {
    [Header("组件引用")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject cellPrefab;

    [Header("网格设置")]
    [SerializeField] private int columnCount = 6;
    [SerializeField] private Vector2 cellSize = new Vector2(140, 100);
    [SerializeField] private Vector2 spacing = new Vector2(10, 10);
    [SerializeField] private float leftpadding = 60;
    [SerializeField] private float uppadding = 100;
    [SerializeField] private float downpadding = 200;

    // 通用组件只记录数据数量，不持有物品数据。
    private int itemCount;

    // 实际创建并反复使用的格子。
    private readonly List<RectTransform> cells = new List<RectTransform>();

    // 由使用这个组件的界面提供。
    private Action<int, GameObject> bindHandler;

    private int activeCellCount;
    private int lastStartRow = -1;

    private float RowHeight => cellSize.y + spacing.y;

    private void Awake() {
        scrollRect.onValueChanged.AddListener(HandleScroll);
    }

    private void OnDestroy() {
        if (scrollRect != null) {
            scrollRect.onValueChanged.RemoveListener(HandleScroll);
        }

        bindHandler = null;
    }

    // 第一步：由外部注册“格子如何填充数据”。
    public void SetBindHandler(Action<int, GameObject> handler) {
        bindHandler = handler;
    }

    // 第二步：外部告诉组件，总共有多少条数据。
    // 即使数量没有变化，也会重新绑定可见格子。
    public void SetItemCount(int count) {
        itemCount = Mathf.Max(0, count);

        Canvas.ForceUpdateCanvases();

        UpdateContentHeight();
        EnsureCells();

        scrollRect.StopMovement();
        ClampScrollPosition();

        RefreshVisibleItems();
    }

    // 数据内容或选中状态变化时，可以单独调用。
    public void RefreshVisibleItems() {
        RefreshCells(true);
    }

    public void ScrollToTop() {
        scrollRect.StopMovement();

        Vector2 position = content.anchoredPosition;
        position.y = 0;
        content.anchoredPosition = position;

        RefreshVisibleItems();
    }

    private void UpdateContentHeight() {
        int rowCount = Mathf.CeilToInt(itemCount / (float)columnCount);

        float height = uppadding + downpadding;

        if (rowCount > 0) {
            height += rowCount * cellSize.y;
            height += (rowCount - 1) * spacing.y;
        }

        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private void EnsureCells() {
        float viewportHeight = scrollRect.viewport.rect.height;
        int poolRowCount = Mathf.CeilToInt(viewportHeight / RowHeight) + 2;
        activeCellCount = Mathf.Min(itemCount,poolRowCount * columnCount);
        while (cells.Count < activeCellCount) {
            GameObject cellObject = Instantiate(cellPrefab, content);

            RectTransform rect = cellObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = cellSize;
            cells.Add(rect);
        }
    }

    private void ClampScrollPosition() {
        float viewportHeight = scrollRect.viewport.rect.height;
        float maxScrollY = Mathf.Max(0,content.rect.height - viewportHeight);
        Vector2 position = content.anchoredPosition;
        position.y = Mathf.Clamp(position.y, 0, maxScrollY);

        content.anchoredPosition = position;
    }

    private void HandleScroll(Vector2 _) {
        RefreshCells(false);
    }

    private void RefreshCells(bool force) {
        float scrollY = Mathf.Max(0,content.anchoredPosition.y);
        int startRow = Mathf.Max(0,Mathf.FloorToInt((scrollY - uppadding) / RowHeight));

        if (!force && startRow == lastStartRow) {
            return;
        }

        lastStartRow = startRow;

        int startIndex = startRow * columnCount;

        for (int i = 0; i < cells.Count; i++) {
            RectTransform cell = cells[i];
            int dataIndex = startIndex + i;

            bool shouldShow =i < activeCellCount &&dataIndex < itemCount;

            cell.gameObject.SetActive(shouldShow);

            if (!shouldShow) {
                continue;
            }

            int row = dataIndex / columnCount;
            int column = dataIndex % columnCount;

            float x = leftpadding
                      + column * (cellSize.x + spacing.x);

            float y = -uppadding
                      - row * RowHeight;

            cell.anchoredPosition = new Vector2(x, y);

            // 通用组件只通知外部，不知道格子里显示什么。
            bindHandler?.Invoke(dataIndex, cell.gameObject);
        }
    }

    private void OnValidate() {
        columnCount = Mathf.Max(1, columnCount);

        cellSize.x = Mathf.Max(1, cellSize.x);
        cellSize.y = Mathf.Max(1, cellSize.y);

        spacing.x = Mathf.Max(0, spacing.x);
        spacing.y = Mathf.Max(0, spacing.y);

        leftpadding = Mathf.Max(0, leftpadding);
        uppadding = Mathf.Max(0, uppadding);
        downpadding = Mathf.Max(0, downpadding);

    }
}
}