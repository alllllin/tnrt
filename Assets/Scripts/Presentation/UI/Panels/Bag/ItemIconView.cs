using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 物品图标的通用表现：图标图片、星级、品质外框和图标底色。
    /// 背包格子和详情弹窗共用同一套规则，改这里两边同时生效。
    /// </summary>
    public sealed class ItemIconView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private GameObject[] stars;
        [SerializeField] private Image itemFrame;
        [SerializeField] private Image iconBackground;
        [SerializeField] private Sprite frameC;
        [SerializeField] private Sprite frameBa;
        [SerializeField] private Sprite frameS;
        [SerializeField] private Sprite iconBgC;
        [SerializeField] private Sprite iconBgBa;
        [SerializeField] private Sprite iconBgS;

        private BagIconCache iconCache;
        private string boundIconAddress;

        /// <summary>
        /// 绑定一次图标与品质表现。iconAddress 为空时只显示品质外框，不加载图标。
        /// </summary>
        public void Bind(string iconAddress, BagQuality quality, BagIconCache cache)
        {
            iconCache = cache;
            ApplyQuality(quality);
            BindIcon(iconAddress);
        }

        // 品质只影响表现：星级数量 + 外框/图标底色。规则集中在这里，不要散到别处。
        private void ApplyQuality(BagQuality quality)
        {
            int starCount = GetStarCount(quality);
            if (stars != null)
            {
                for (int index = 0; index < stars.Length; index++)
                {
                    if (stars[index] != null)
                    {
                        stars[index].SetActive(index < starCount);
                    }
                }
            }

            Sprite frame;
            Sprite iconBg;
            switch (quality)
            {
                case BagQuality.Uncommon: // B
                case BagQuality.Rare:     // A
                    frame = frameBa;
                    iconBg = iconBgBa;
                    break;
                case BagQuality.Epic:     // S
                    frame = frameS;
                    iconBg = iconBgS;
                    break;
                default:                  // C，以及目前未使用的更高档
                    frame = frameC;
                    iconBg = iconBgC;
                    break;
            }

            // 没拖图就保持预制体原样，避免把已有外观清空。
            if (itemFrame != null && frame != null)
            {
                itemFrame.sprite = frame;
            }

            if (iconBackground != null && iconBg != null)
            {
                iconBackground.sprite = iconBg;
            }
        }

        private static int GetStarCount(BagQuality quality)
        {
            switch (quality)
            {
                case BagQuality.Uncommon: return 2; // B
                case BagQuality.Rare:     return 2; // A
                case BagQuality.Epic:     return 3; // S
                default:                  return 1; // C
            }
        }

        // 格子会被复用，图标回来时如果已经换成别的物品就丢弃。
        private void BindIcon(string address)
        {
            boundIconAddress = address ?? string.Empty;

            if (icon == null)
            {
                return;
            }

            icon.sprite = null;
            icon.enabled = false;

            if (string.IsNullOrEmpty(boundIconAddress) || iconCache == null)
            {
                return;
            }

            string requested = boundIconAddress;
            iconCache.Get(requested, sprite =>
            {
                // 回调时格子可能已经绑定到别的物品。
                if (icon == null || boundIconAddress != requested)
                {
                    return;
                }

                icon.sprite = sprite;
                icon.enabled = sprite != null;
            });
        }
    }
}
