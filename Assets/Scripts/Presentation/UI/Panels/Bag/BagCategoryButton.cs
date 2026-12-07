using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    public class BagCategoryButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private GameObject selectedMask;
        [SerializeField] private BagCategory category;
        [SerializeField] private TMP_Text countText;

        public BagCategory Category => category;

        public event Action<BagCategory> Clicked;

        public void Awake()
        {
            button.onClick.AddListener(HandleClick);
        }

        public void OnDestroy()
        {
            button.onClick.RemoveListener(HandleClick);
        }

        private void HandleClick()
        {
            Clicked?.Invoke(category);
        }

        public void SetSelected(BagCategory currentCategory)
        {
            selectedMask.SetActive(category == currentCategory);
        }

        // 当前页签下的物品种类数。
        public void SetCount(int count)
        {
            if (countText != null)
            {
                countText.text = count.ToString();
            }
        }
    }
}
