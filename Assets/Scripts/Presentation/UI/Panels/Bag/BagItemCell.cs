using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    public class BagItemCell : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private GameObject selectionFrame;
        [SerializeField] private ItemIconView iconView;

        private long entryId;
        private Action<long> clickHandler;

        private void Awake()
        {
            button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            button.onClick.RemoveListener(HandleClick);
        }

        public void Bind(ItemViewData data, Action<long> onClick, BagIconCache cache)
        {
            nameText.text = data.Name;
            // 展示格式由格子决定，Controller 只给数量。
            countText.text = "x" + data.Count;
            entryId = data.EntryId;
            selectionFrame.SetActive(data.IsSelected);
            clickHandler = onClick;

            iconView?.Bind(data.IconAddress, data.Quality, cache);
        }

        private void HandleClick()
        {
            clickHandler?.Invoke(entryId);
        }
    }
}
