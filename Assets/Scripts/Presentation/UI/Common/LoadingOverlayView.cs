using UnityEngine;
using UnityEngine.UI;

namespace Presentation.UI
{
    /// <summary>
    /// 场景切换期间显示的常驻加载页。
    /// 它不加入弹窗栈，只负责遮挡输入和播放简单的等待动画。
    /// </summary>
    public sealed class LoadingOverlayView : MonoBehaviour
    {
        private Text _loadingText;
        private float _spinnerTimer;
        private int _spinnerIndex;
        private readonly string[] _spinnerFrames = { "|", "/", "-", "\\" };
        private bool _isInitialized;

        public void Initialize()
        {
            if (_isInitialized)
            {
                HideImmediate();
                return;
            }

            _isInitialized = true;
            RectTransform root = GetComponent<RectTransform>();
            Image background = GetComponent<Image>();
            _loadingText = GetComponentInChildren<Text>(true);

            if (root == null || background == null || _loadingText == null)
            {
                Debug.LogError("[LoadingOverlayView] prefab 缺少 RectTransform、Image 或 Text 组件");
                gameObject.SetActive(false);
                return;
            }

            // 复用 prefab 中已经配置好的背景和文字，不在运行时重复创建 UI。
            background.raycastTarget = true;
            _loadingText.text = "Loading... |";

            HideImmediate();
        }

        public void Show()
        {
            _spinnerTimer = 0f;
            _spinnerIndex = 0;
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void HideImmediate()
        {
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_loadingText == null)
            {
                return;
            }

            _spinnerTimer += Time.unscaledDeltaTime;
            if (_spinnerTimer < 0.12f)
            {
                return;
            }

            _spinnerTimer = 0f;
            _spinnerIndex = (_spinnerIndex + 1) % _spinnerFrames.Length;
            _loadingText.text = $"Loading... {_spinnerFrames[_spinnerIndex]}";
        }
    }
}
