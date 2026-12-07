using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using Infrastructure.EventSystem;
using Infrastructure.Common;
using Data.CommonData;
using Applications.GameRoot;

namespace Presentation.UI {
/// <summary>
/// 启动页主界面
/// 纯表现零业务逻辑，仅负责进度展示、状态切换与操作转发
/// 所有数据来自事件总线订阅，所有操作通过事件总线派发
/// </summary>
public class LaunchUI : UIBase {
    [Header("基础组件")]
    [SerializeField] private VideoPlayer _bgVideo;
    [SerializeField] private Slider _progressSlider;
    [SerializeField] private TMP_Text _progressText;

    [Header("状态组")]
    [SerializeField] private CanvasGroup _loadingGroup;
    [SerializeField] private CanvasGroup _loginBtnGroup;
    [SerializeField] private CanvasGroup _GameStartBtnGroup;

    [Header("登录按钮")]
    [SerializeField] private Button _guestLoginBtn;
    [SerializeField] private Button _accountLoginBtn;
    [SerializeField] private Button _thirdPartyLoginBtn;

    [SerializeField] private Button _GameStartBtn;

    // 进度平滑过渡
    private float _targetProgress;
    private float _currentProgress;
    protected override void OnOpen(IProcedureContext context) {
        base.OnOpen(context);

        // 注册所有事件订阅
        EventBus.Subscribe<GameInitProgressEvent>(this, OnInitProgress);
        EventBus.Subscribe<GameInitCompleteEvent>(this, OnInitComplete);
        EventBus.Subscribe<GameInitErrorEvent>(this, OnInitError);
        //新增，登录结果的订阅
        EventBus.Subscribe<LoginResultEvent>(this, OnLoginResult);

        // 初始化默认状态：显示加载中，隐藏登录按钮
        SetCanvasGroupState(_loadingGroup, true);
        SetCanvasGroupState(_loginBtnGroup, false);
        SetCanvasGroupState(_GameStartBtnGroup, false);

        // 重置进度
        // Recover progress that was published before this UI finished opening.
        _targetProgress = Mathf.Clamp01(GameInitializer.CurrentProgress);
        _currentProgress = _targetProgress;
        UpdateProgressUI(_currentProgress);
        if (GameInitializer.IsCompleted) {
            OnInitComplete(new GameInitCompleteEvent());
        }

        // 播放背景视频
        if (_bgVideo != null) {
            _bgVideo.isLooping = true;
            _bgVideo.Play();
        }

        // 绑定按钮事件
        _guestLoginBtn?.onClick.AddListener(() => OnLoginClick(LoginType.Guest));
        _accountLoginBtn?.onClick.AddListener(() => OnLoginClick(LoginType.Account));
        _thirdPartyLoginBtn?.onClick.AddListener(() => OnLoginClick(
                    LoginType.ThirdParty));
        _GameStartBtn?.onClick.AddListener(OnGameStartClick);
        LogInfo("启动页界面打开完成");
    }

    /// <summary>
    /// 统一设置CanvasGroup显隐与交互
    /// </summary>
    private void SetCanvasGroupState(CanvasGroup group, bool isShow) {
        if (group == null) return;

        group.alpha = isShow ? 1f : 0f;
        group.interactable = isShow;
        group.blocksRaycasts = isShow;
    }

    /// <summary>
    /// 更新进度条UI显示
    /// </summary>
    private void UpdateProgressUI(float progress) {
        if (_progressSlider != null) _progressSlider.value = progress;
        if (_progressText != null) _progressText.text = $"{progress * 100:F0}%";
    }
    #region 初始化事件响应
    /// <summary>
    /// 初始化进度更新
    /// </summary>
    private void OnInitProgress(GameInitProgressEvent evt) {
        _targetProgress = Mathf.Clamp01(evt.Progress);
    }

    /// <summary>
    /// 初始化完成：切换到登录状态
    /// </summary>
    private void OnInitComplete(GameInitCompleteEvent evt) {
        LogInfo("初始化完成，切换到登录状态");

        // 平滑切换状态：淡出加载组，淡入登录按钮组
        SetCanvasGroupState(_loadingGroup, false);
        SetCanvasGroupState(_loginBtnGroup, true);
    }

    /// <summary>
    /// 初始化异常：弹出错误提示
    /// </summary>
    private void OnInitError(GameInitErrorEvent evt) {
        LogWarning($"初始化异常: {evt.ErrorMsg}");

        // 复用通用弹窗展示错误
        UIManager.Instance.ShowMessageBox(
            title: "初始化失败",
            content: evt.ErrorMsg,
            confirmText: "重试",
            cancelText: "退出",
        onConfirm: () => {
            // 重试操作仅发布事件，不直接调用初始化逻辑
            // 此处Demo阶段先关闭弹窗，真实重试逻辑由业务层实现
            LogInfo("点击重试初始化");
        },
        onCancel: () => {
            LogInfo("点击退出游戏");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }
    private void OnLoginResult(LoginResultEvent evt)
    {
        if (evt.IsSuccess)
        {
            LogInfo("登录成功，切换至进入游戏状态");
            SetCanvasGroupState(_loginBtnGroup, false);
            SetCanvasGroupState(_GameStartBtnGroup, true);
        }
    }
    #endregion

    private void Update() {
        // 进度平滑插值过渡
        if (Mathf.Abs(_currentProgress - _targetProgress) > 0.001f) {
            _currentProgress = Mathf.Lerp(_currentProgress, _targetProgress,
                                          Time.deltaTime * 5f);
            UpdateProgressUI(_currentProgress);
        }
    }
    #region 登录交互
    /// <summary>
    /// 登录按钮点击统一处理
    /// </summary>
    private void OnLoginClick(LoginType loginType) {
        LogInfo($"点击登录按钮，类型: {loginType}");

        switch (loginType)
        {
            case LoginType.Account:
                UIManager.Instance.OpenPopupUI<LoginUI>();
                break;  
            case LoginType.Guest:
            case LoginType.ThirdParty:
                LogInfo("暂未开发");
                break;                  
        }
    }
    #endregion
    protected override void OnClose() {
        base.OnClose();

        // 停止背景视频
        if (_bgVideo != null) {
            _bgVideo.Stop();
        }

        // 重置状态
        _targetProgress = 0f;
        _currentProgress = 0f;

        SetCanvasGroupState(_loadingGroup, false);
        SetCanvasGroupState(_loginBtnGroup, false);
        SetCanvasGroupState(_GameStartBtnGroup, false);
        LogInfo("启动页界面关闭完成");
    }
    private void OnGameStartClick()
    {
        LogInfo("点击进入游戏，请求切换至主大厅");
        EventBus.Publish(new EnterGameRequestEvent());
    }
}
}
