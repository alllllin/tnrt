using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;
using Applications.Procedure;
using UnityEngine.UI;

namespace Presentation.UI {
/// <summary>
/// UI管理模块核心调度器
/// 全局UI唯一门面，负责层级管理、界面生命周期调度、流程联动、通用能力封装
/// 纯调度零业务逻辑，严格遵守表现层边界
/// </summary>
public class UIManager : MonoSingleton<UIManager> {
    // UI资源与缓存管理器
    private UICacheManager _cacheManager;
    // UI资源与缓存管理器
    // 四层UI层级根节点
    private Transform _backgroundLayer;
    private Transform _mainLayer;
    private Transform _popupLayer;
    private Transform _topLayer;
    private Transform _loadingLayer;

    // 当前活跃的主界面
    private UIBase _currentMainUI;
    //全屏子页面层根节点
    private Transform _fullScreenLayer;
    // 全屏子页面历史栈，后进先出，支持逐级回退
    private readonly Stack<UIBase> _fullScreenStack = new Stack<UIBase>();
    // 全局通用UI组件
    private UIGlobalMask _globalMask;
    private UIToast _toast;
    private LoadingOverlayView _loadingOverlay;
    private LoadingTransitionCoordinator _loadingTransitionCoordinator;
    private AsyncOperationHandle<GameObject> _loadingOverlayLoadHandle;
    private bool _loadingOverlayShowRequested;
    // 启动遮罩：盖住场景就绪到首个主界面出现之间的空档，只使用一次
    private GameObject _startupMask;
    // 弹窗历史栈，管理二级弹窗的叠加与回退
    private readonly Stack<UIBase> _popupStack = new Stack<UIBase>();

    // 日志前缀
    private const string LogTag = "[UIManager]";

    protected override void Awake() {
        base.Awake();
        if (Instance != this) return;

        InitLayerRoots();
        _cacheManager = new UICacheManager(GetLayerRoot);
        InitCommonUI();
        InitLoadingOverlay();
        InitStartupMask();
        EventBus.Subscribe<ProcedureStateChangedEvent>(this, OnProcedureStateChanged);
    }
    /// <summary>
    /// 初始化全局通用UI组件
    /// </summary>
    private void InitCommonUI() {
        // 创建全局遮罩
        GameObject maskGo = new GameObject("GlobalMask");
        maskGo.AddComponent<RectTransform>();
        Image maskImage = maskGo.AddComponent<Image>();
        maskGo.AddComponent<CanvasGroup>();
        maskGo.AddComponent<Button>();
        _globalMask = maskGo.AddComponent<UIGlobalMask>();
        maskGo.transform.SetParent(_popupLayer, false);

        // 创建Toast管理器
        GameObject toastGo = new GameObject("UIToast");
        _toast = toastGo.AddComponent<UIToast>();
        toastGo.transform.SetParent(_topLayer, false);

        LogUtils.Info($"{LogTag} 全局通用UI组件初始化完成");
    }


    /// <summary>
    /// 初始化启动遮罩：一块全屏纯色，盖住场景就绪到首个主界面出现之间的空档。
    /// 必须建在层级根节点之后，保证渲染在所有层级之上；只使用一次。
    /// </summary>
    private void InitStartupMask() {
        GameObject maskGo = new GameObject("StartupMask");
        maskGo.AddComponent<RectTransform>();
        Image maskImage = maskGo.AddComponent<Image>();
        maskImage.color = Color.black;
        maskGo.transform.SetParent(transform, false);

        RectTransform rect = maskGo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        _startupMask = maskGo;
        LogUtils.Info($"{LogTag} 启动遮罩初始化完成");
    }

    /// <summary>
    /// 异步加载常驻加载页 prefab。它位于 UIRoot 下，并通过 Addressables 管理资源。
    /// </summary>
    private void InitLoadingOverlay()
    {
        _loadingTransitionCoordinator =
            gameObject.AddComponent<LoadingTransitionCoordinator>();
        _loadingTransitionCoordinator.Initialize();

        _loadingOverlayLoadHandle =
            Addressables.LoadAssetAsync<GameObject>("LoadingOverlay");
        _loadingOverlayLoadHandle.Completed += OnLoadingOverlayLoaded;
    }

    private void OnLoadingOverlayLoaded(AsyncOperationHandle<GameObject> operation)
    {
        if (operation.Status != AsyncOperationStatus.Succeeded)
        {
            LogUtils.Error($"{LogTag} 加载 LoadingOverlay prefab 失败");
            return;
        }

        GameObject loadingObject = Instantiate(operation.Result, _loadingLayer, false);
        loadingObject.name = "LoadingOverlay";
        _loadingOverlay = loadingObject.GetComponent<LoadingOverlayView>();

        if (_loadingOverlay == null)
        {
            LogUtils.Error($"{LogTag} LoadingOverlay prefab 缺少 LoadingOverlayView 组件");
            Destroy(loadingObject);
            return;
        }

        _loadingOverlay.Initialize();
        if (_loadingOverlayShowRequested)
        {
            _loadingOverlay.Show();
        }
    }

    #region 层级初始化
    /// <summary>
    /// 初始化四层UI层级根节点
    /// 按渲染顺序从下到上创建，保证层级顺序永远正确
    /// </summary>
    private void InitLayerRoots() {
        _backgroundLayer = CreateLayerRoot("BackgroundLayer");
        _mainLayer = CreateLayerRoot("MainLayer");
        _fullScreenLayer = CreateLayerRoot("FullScreenLayer");
        _popupLayer = CreateLayerRoot("PopupLayer");
        _loadingLayer = CreateLayerRoot("LoadingLayer");
        _topLayer = CreateLayerRoot("TopLayer");

        LogUtils.Info($"{LogTag} UI四层层级根节点初始化完成");
    }

    /// <summary>
    /// 创建单个层级根节点
    /// </summary>
    private Transform CreateLayerRoot(string layerName) {
        GameObject layerGo = new GameObject(layerName);
        layerGo.transform.SetParent(transform, false);

        RectTransform rect = layerGo.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        return layerGo.transform;
    }

    /// <summary>
    /// 根据层级类型获取对应根节点
    /// </summary>
    private Transform GetLayerRoot(UILevel level) {
        return level switch {
            UILevel.Main => _mainLayer,
            UILevel.FullScreen => _fullScreenLayer,
            UILevel.Popup => _popupLayer,
            _ => _mainLayer
    };
}
#endregion

#region 界面核心调度
/// <summary>
/// 打开指定类型的UI界面
/// </summary>
/// <typeparam name="T">界面类型，必须继承UIBase</typeparam>
/// <param name="context">上下文数据</param>
public void OpenUI<T>(IProcedureContext context = null) where T : UIBase {
        Type uiType = typeof(T);

        _cacheManager.GetOrLoadUI<T>(uiInstance => {
            if (uiInstance == null) {
                LogUtils.Error($"{LogTag} 界面加载失败: {uiType.Name}");
                return;
            }
            // 只保留纯调度逻辑：打开实例、处理主界面互斥
            OpenExistingUI(uiInstance, context);
        });
    }

    /// <summary>
    /// 关闭指定类型的UI界面
    /// </summary>
    public void CloseUI<T>() where T : UIBase {
        Type uiType = typeof(T);
        if (!_cacheManager.TryGetUI(uiType, out UIBase uiBase)) {
        LogUtils.Warning($"{LogTag} 尝试关闭未注册的界面: {uiType.Name}");
        return;
    }

        CloseUIImpl(uiBase, uiType);
    }

    /// <summary>
    /// 关闭所有活跃的主界面
    /// </summary>
    public void CloseAllMainUI() {
        // 按层级从顶到底清理：弹窗 → 全屏页 → 主界面
        ClearAllPopupUI();
        ClearAllFullScreenUI();
        if (_currentMainUI != null) {
            CloseUIImpl(_currentMainUI, _currentMainUI.GetType());
        }
    }

    /// <summary>
    /// 打开已存在的界面对象
    /// </summary>
    private void OpenExistingUI(UIBase uiBase, IProcedureContext context) {
        // 主界面互斥：打开新的自动关闭旧的
        if (uiBase.Level == UILevel.Main && _currentMainUI != null &&
                _currentMainUI != uiBase) {
            CloseUIImpl(_currentMainUI, _currentMainUI.GetType());
        }

        uiBase.CachedGameObject.SetActive(true);
        uiBase.Open(context);

        if (uiBase.Level == UILevel.Main) {
            _currentMainUI = uiBase;
            HideStartupMask();
        }
    }

    /// <summary>
    /// 隐藏启动遮罩：首个主界面打开后执行一次，随后引用置空，不再参与后续判定。
    /// 界面加载失败时不会走到这里，屏幕会停在纯色遮罩上，demo 阶段看 Console 错误日志即可。
    /// </summary>
    private void HideStartupMask() {
        if (_startupMask == null) {
            return;
        }

        _startupMask.SetActive(false);
        _startupMask = null;
        LogUtils.Info($"{LogTag} 启动遮罩已隐藏");
    }

    /// <summary>
    /// 关闭界面的核心实现
    /// </summary>
    private void CloseUIImpl(UIBase uiBase, Type uiType) {
        if (!uiBase.IsOpened) {
            LogUtils.Warning($"{LogTag} 界面已处于关闭状态: {uiType.Name}");
            return;
        }

        // 保留：调用UI生命周期，属于调度职责
        uiBase.Close();

        // 替换：资源回收逻辑全部移交缓存管理器
        _cacheManager.RecycleUI(uiType);

        // 保留：主界面状态维护，属于调度职责
        if (uiBase.Level == UILevel.Main && _currentMainUI == uiBase) {
            _currentMainUI = null;
        }
    }

    /// <summary>
    /// 判断指定界面是否处于打开状态
    /// </summary>
    public bool IsUIOpened<T>() where T : UIBase {
        if (_cacheManager.TryGetUI<T>(out T uiInstance)) {
            return uiInstance.IsOpened;
        }
        return false;
    }
    #endregion
    #region 全屏子页面调度
    /// <summary>
    /// 打开指定类型的全屏子页面
    /// 同流程下的全屏覆盖页面，不触发流程状态变更
    /// </summary>
    public void OpenFullScreenUI<T>(
        IProcedureContext context = null,
        Action<T> onOpened = null) where T : UIBase {
        _cacheManager.GetOrLoadUI<T>(uiInstance => {
            if (uiInstance == null) {
                LogUtils.Error($"{LogTag} 全屏子页面加载失败: {typeof(T).Name}");
                return;
            }
            // 只保留栈调度逻辑
            OpenExistingFullScreenUI(uiInstance, context);

            // UI 完成打开后，再通知调用方绑定运行时数据。
            onOpened?.Invoke((T)uiInstance);
        });
    }

    /// <summary>
    /// 打开已存在的全屏子页面并压栈
    /// </summary>
    private void OpenExistingFullScreenUI(UIBase uiBase,
                                          IProcedureContext context) {
        uiBase.CachedGameObject.SetActive(true);
        uiBase.Open(context);
        _fullScreenStack.Push(uiBase);
    }
    /// <summary>
    /// 关闭栈顶的全屏子页面，退回上一层
    /// </summary>
    public void CloseTopFullScreenUI() {
        if (_fullScreenStack.Count == 0) {
            LogUtils.Warning($"{LogTag} 全屏子页面栈为空，无法关闭");
            return;
        }

        UIBase topUI = _fullScreenStack.Pop();
        CloseUIImpl(topUI, topUI.GetType());
        LogUtils.Info($"{LogTag} 关闭栈顶全屏子页面: {topUI.GetType().Name}");
    }

    /// <summary>
    /// 清空所有全屏子页面
    /// 主界面切换、流程跳转时调用，保证干净无残留
    /// </summary>
    public void ClearAllFullScreenUI() {
        if (_fullScreenStack.Count == 0) return;

        LogUtils.Info(
            $"{LogTag} 清空所有全屏子页面，共 {_fullScreenStack.Count} 个");
        while (_fullScreenStack.Count > 0) {
            UIBase ui = _fullScreenStack.Pop();
            CloseUIImpl(ui, ui.GetType());
        }
    }
    #endregion

    #region 流程状态联动
    /// <summary>
    /// 流程状态变更回调：事件驱动界面切换
    /// </summary>
    private void OnProcedureStateChanged(ProcedureStateChangedEvent evt) {
        LogUtils.Info(
            $"{LogTag} 收到流程状态变更: {evt.OldState} -> {evt.NewState}");

        switch (evt.NewState) {
            case ProcedureType.Launch:
                SwitchMainUI<LaunchUI>(evt.Context);
                break;
            case ProcedureType.MainHall:
                SwitchMainUI<MainHallUI>(evt.Context);
                break;
            case ProcedureType.Battle:
                CloseAllMainUI();
                //SwitchMainUI<BattleUI>(evt.Context);
                break;
        }
    }

    /// <summary>
    /// 切换到指定主界面
    /// </summary>
    private void SwitchMainUI<T>(IProcedureContext context) where T : UIBase {
        CloseAllMainUI();
        OpenUI<T>(context);
    }
    #endregion

    #region 全局通用UI能力
    /// <summary>
    /// 显示全局遮罩
    /// </summary>
    // 补全遮罩对外接口的真实逻辑
    public void ShowGlobalMask(bool clickable = false) {
        if (_globalMask == null) return;

        if (clickable) {
            _globalMask.ShowAsPopupBg(CloseTopPopupUI);
        } else {
            _globalMask.ShowAsBlock();
        }
    }

    /// <summary>
    /// 隐藏全局遮罩
    /// </summary>
    public void HideGlobalMask() {
        _globalMask?.Hide();
    }

    /// <summary>
    /// 显示场景切换加载页，独立于弹窗栈和全局弹窗遮罩。
    /// </summary>
    public void ShowLoadingOverlay()
    {
        _loadingOverlayShowRequested = true;
        _loadingOverlay?.Show();
    }

    /// <summary>
    /// 隐藏场景切换加载页。
    /// </summary>
    public void HideLoadingOverlay()
    {
        _loadingOverlayShowRequested = false;
        _loadingOverlay?.Hide();
    }

    /// <summary>
    /// 显示全局Toast提示
    /// </summary>
    // 完善Toast对外接口
    public void ShowToast(string content, float duration = 2f) {
        _toast?.Show(content, duration);
    }
    #endregion

    #region 生命周期与销毁
    protected override void OnDestroy() {
        base.OnDestroy();
        if (Instance != this) return;

        EventBus.UnsubscribeAll(this);
        // 清空全屏子页面栈
        ClearAllPopupUI();
        ClearAllFullScreenUI();
        // 清理所有界面缓存
        _cacheManager?.Dispose();

        LogUtils.Info($"{LogTag} UIManager销毁完成");
    }
    #endregion
    #region 弹窗栈调度
    /// <summary>
    /// 打开指定类型的弹窗
    /// 同流程下的二级叠加页面，支持逐级回退
    /// </summary>
    public void OpenPopupUI<T>(IProcedureContext context = null) where T : UIBase {
        OpenPopupUI<T>(context, null);
    }

    /// <summary>
    /// 打开弹窗，并在弹窗完成生命周期初始化后回调。
    /// </summary>
    public void OpenPopupUI<T>(
        IProcedureContext context,
        Action<T> onOpened) where T : UIBase {
        _cacheManager.GetOrLoadUI<T>(uiInstance => {
            if (uiInstance == null) {
                LogUtils.Error($"{LogTag} 弹窗加载失败: {typeof(T).Name}");
                return;
            }
            // 只保留栈调度 + 遮罩联动逻辑
            OpenExistingPopup(uiInstance, context);
            onOpened?.Invoke((T)uiInstance);
        });
    }

    /// <summary>
    /// 打开已存在的弹窗并压栈
    /// </summary>
    private void OpenExistingPopup(UIBase uiBase, IProcedureContext context) {
        uiBase.CachedGameObject?.SetActive(true);
        uiBase.Open(context);
        _popupStack.Push(uiBase);
        bool maskClickable = uiBase.IsPopupMaskClickable;
        // 第一个弹窗：自动显示遮罩
        if (_popupStack.Count == 1) {
            ShowGlobalMask(clickable: maskClickable);
        }
        // 动态调整遮罩层级，永远托在栈顶弹窗下方
        if (_globalMask != null) {
            _globalMask.SetSiblingBelow(uiBase.transform);
        }
    }
    /// <summary>
    /// 关闭栈顶的弹窗，退回上一层
    /// </summary>
    public void CloseTopPopupUI() {
        if (_popupStack.Count == 0) {
            LogUtils.Warning($"{LogTag} 弹窗栈为空，无法关闭");
            return;
        }

        UIBase topUI = _popupStack.Pop();
        CloseUIImpl(topUI, topUI.GetType());
        LogUtils.Info($"{LogTag} 关闭栈顶弹窗: {topUI.GetType().Name}");
        // 栈空则隐藏遮罩，否则遮罩移到新栈顶下方
        if (_popupStack.Count == 0) {
            HideGlobalMask();
        } else if (_globalMask != null) {
            _globalMask.SetSiblingBelow(_popupStack.Peek().transform);
        }
    }

    /// <summary>
    /// 清空所有弹窗
    /// 流程切换、主界面切换时调用，保证无残留
    /// </summary>
    public void ClearAllPopupUI() {
        if (_popupStack.Count == 0) return;

        LogUtils.Info($"{LogTag} 清空所有弹窗，共 {_popupStack.Count} 个");
        while (_popupStack.Count > 0) {
            UIBase ui = _popupStack.Pop();
            CloseUIImpl(ui, ui.GetType());
        }
        HideGlobalMask();
    }



    #endregion
    #region 全局导航与回退
    /// <summary>
    /// 全局统一回退方法
    /// 优先级：弹窗 > 全屏子页面 > 流程级回退
    /// 想干嘛？
    /// </summary>
    public void GoBack() {
        // 1. 优先关闭最上层弹窗
        if (_popupStack.Count > 0) {
            CloseTopPopupUI();
            return;
        }

        // 2. 再退回全屏子页面
        if (_fullScreenStack.Count > 0) {
            CloseTopFullScreenUI();
            return;
        }

        // 3. 最后触发大流程回退
        LogUtils.Info($"{LogTag} UI导航栈为空，触发流程级回退");
        ProcedureManager.Instance.BackToPreviousState();
    }
    #endregion
    #region 通用弹窗便捷入口
    /// <summary>
/// 显示通用确认弹窗
/// </summary>
    public void ShowMessageBox(string title, string content,
                               string confirmText = "确认", string cancelText = "取消",
                               System.Action onConfirm = null, System.Action onCancel = null) {
        _cacheManager.GetOrLoadUI<CommonMessageBox>(uiInstance => {
            if (uiInstance == null) {
                LogUtils.Error($"{LogTag} 通用弹窗加载失败");
                return;
            }

            // 加载完成后统一设置内容
            CommonMessageBox box = uiInstance as CommonMessageBox;
            box?.SetContent(title, content, confirmText, cancelText, onConfirm, onCancel);

            // 执行弹窗打开 + 压栈逻辑
            OpenExistingPopup(box, null);
        });
    }

    #endregion
}
}
