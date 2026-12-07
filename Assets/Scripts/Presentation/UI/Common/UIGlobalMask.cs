using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using Infrastructure.Common;

namespace Presentation.UI {
public class UIGlobalMask : MonoBehaviour {
    [SerializeField] private Color _popupBgColor = new Color(0, 0, 0, 0.6f);
    [SerializeField] private Color _blockColor = new Color(0, 0, 0, 0.6f);
    [SerializeField] private float _fadeDuration = 0.2f;

    private Image _maskImage;
    private CanvasGroup _canvasGroup;
    private Button _maskButton;

    // 记录当前运行的过渡协程，支持打断
    private Coroutine _fadeCoroutine;
    // 点击遮罩的回调事件
    private System.Action _onClickCallback;
    public bool IsShowing {
        get;
        private set;
    }

    //在show这一块是有问题的，如果连续两层的弹窗，第一层弹窗需求是clickable，第二层是不让点击，由于已经show了，
    // 就没办法通过show来改了，但是本脚本也没有提供修改clickable的方法，目前不会造成问题，等有问题后记得修改。
    private void Awake() {
        _maskImage = GetComponent<Image>();
        _canvasGroup = GetComponent<CanvasGroup>();
        _maskButton = GetComponent<Button>();

        RectTransform rect = GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        _canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
        IsShowing = false;
        // 绑定按钮点击事件
        _maskButton.onClick.AddListener(OnMaskClicked);
        LogUtils.Info("[UIGlobalMask] 全局遮罩组件初始化完成");
    }

    /// <summary>
    /// 显示遮罩，带淡入过渡
    /// </summary>
    public void Show(Color maskColor, bool clickable) {
        if (IsShowing) {
            LogUtils.Warning("[UIGlobalMask] 重复显示遮罩，直接忽略");
            return;
        }

        // 打断正在进行的过渡
        if (_fadeCoroutine != null)
            StopCoroutine(_fadeCoroutine);

        gameObject.SetActive(true);
        _maskImage.color = maskColor;
        _canvasGroup.interactable = clickable;
        _canvasGroup.alpha = 0f;

        _fadeCoroutine = StartCoroutine(FadeTo(1f, () => {
            IsShowing = true;
        }));
    }

    /// <summary>
    /// 隐藏遮罩，带淡出过渡
    /// </summary>
    public void Hide() {
        if (!IsShowing) {
            LogUtils.Warning("[UIGlobalMask] 重复隐藏遮罩，直接忽略");
            return;
        }

        if (_fadeCoroutine != null)
            StopCoroutine(_fadeCoroutine);

        _canvasGroup.interactable = false;
        _fadeCoroutine = StartCoroutine(FadeTo(0f, () => {
            gameObject.SetActive(false);
            IsShowing = false;
        }));
    }
    //isshowing的状态切换会有延迟？
    /// <summary>
    /// 透明度渐变协程
    /// </summary>
    private IEnumerator FadeTo(float targetAlpha, System.Action onComplete = null) {
        float startAlpha = _canvasGroup.alpha;
        float timer = 0f;

        while (timer < _fadeDuration) {
            timer += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, timer / _fadeDuration);
            yield return null;
        }

        _canvasGroup.alpha = targetAlpha;
        onComplete?.Invoke();
    }
    /// <summary>
    /// 显示为弹窗背景模式：半透明黑底，点击可关闭
    /// </summary>
    public void ShowAsPopupBg(System.Action onClickClose = null) {
        SetClickCallback(onClickClose);
        Show(_popupBgColor, clickable: true);
    }

    /// <summary>
    /// 显示为点击阻断模式：全透明，拦截所有操作
    /// </summary>
    public void ShowAsBlock() {
        SetClickCallback(null);
        Show(_blockColor, clickable: false);
    }

    /// <summary>
    /// 设置点击遮罩的回调
    /// </summary>
    public void SetClickCallback(System.Action callback) {
        _onClickCallback = callback;
    }

    /// <summary>
    /// 遮罩被点击时触发
    /// </summary>
    private void OnMaskClicked() {
        if (!IsShowing) return;

        LogUtils.Info("[UIGlobalMask] 遮罩被点击");
        _onClickCallback?.Invoke();
    }
    /// <summary>
    /// 将遮罩移动到指定界面对象的下方
    /// 保证遮罩刚好托在目标界面后面，不遮挡目标界面
    /// </summary>
    public void SetSiblingBelow(Transform target) {
        if (target == null) {
            LogUtils.Warning("[UIGlobalMask] 层级调整失败，目标对象为空");
            return;
        }

        int targetIndex = target.GetSiblingIndex();
        transform.SetSiblingIndex(targetIndex - 1);
    }

    /// <summary>
    /// 将遮罩移动到对应层级的最底部
    /// </summary>
    public void SetToLayerBottom() {
        transform.SetAsFirstSibling();
    }
    private void OnDestroy() {
        // 清理按钮事件
        if (_maskButton != null) {
            _maskButton.onClick.RemoveAllListeners();
        }

        // 停止运行中的协程
        if (_fadeCoroutine != null) {
            StopCoroutine(_fadeCoroutine);
        }

        _onClickCallback = null;
        LogUtils.Info("[UIGlobalMask] 全局遮罩组件销毁");
    }
}
}