using UnityEngine;
using System;
using Data.CommonData;
using Infrastructure.EventSystem;
using Infrastructure.Common;

namespace Presentation.UI {
/// <summary>
/// UI界面层级枚举
/// </summary>
public enum UILevel {
    /// <summary>
    /// 全屏主界面
    /// </summary>
    Main,
    /// <summary>
    /// 同流程下全屏覆盖子页面
    /// </summary>
    FullScreen,
    /// <summary>
    /// 二级弹窗
    /// </summary>
    Popup
}

/// <summary>
/// 所有独立界面的抽象基类
/// 核心能力：统一生命周期、自动事件清理、异常隔离、日志规范
/// 模板方法模式：基类管控通用流程，子类仅重写业务钩子
/// </summary>
public abstract class UIBase : MonoBehaviour {
    [Header("UI基础配置")]
    [Tooltip("界面所属层级")]
    [SerializeField] private UILevel _uiLevel = UILevel.Main;

    [Tooltip("常驻界面：关闭时隐藏不销毁，二次打开无加载开销")]
    [SerializeField] private bool _isPermanent;

    /// <summary>
    /// 界面所属层级
    /// </summary>
    public UILevel Level => _uiLevel;

    /// <summary>
    /// 是否为常驻界面
    /// </summary>
    public bool IsPermanent => _isPermanent;


    public virtual bool IsPopupMaskClickable => true;
    
    /// <summary>
    /// 界面是否处于打开状态
    /// </summary>
    public bool IsOpened {
        get;
        private set;
    }

    /// <summary>
    /// 当前界面的流程上下文数据
    /// </summary>
    protected IProcedureContext CurrentContext {
        get;
        private set;
    }

    // 组件缓存，避免重复属性查找
    public Transform CachedTransform {
        get;
        private set;
    }
    public GameObject CachedGameObject {
        get;
        private set;
    }

    // 日志标签，自动匹配子类名称
    private string LogTag => $"[UI.{GetType().Name}]";
    protected void LogInfo(string message) {
        LogUtils.Info($"{LogTag} {message}");
    }

    protected void LogWarning(string message) {
        LogUtils.Warning($"{LogTag} {message}");
    }

    protected void LogError(string message) {
        LogUtils.Error($"{LogTag} {message}");
    }

    protected virtual void Awake() {
        CachedTransform = transform;
        CachedGameObject = gameObject;
    }

    /// <summary>
    /// 打开界面（由UIManager统一调用，外部禁止直接调用）
    /// </summary>
    public void Open(IProcedureContext context) {
        if (IsOpened) {
            LogUtils.Warning($"{LogTag} 重复打开界面，直接忽略");
            return;
        }

        LogUtils.Info($"{LogTag} 界面打开");
        IsOpened = true;
        CurrentContext = context;

        try {
            OnOpen(context);
        } catch (Exception e) {
            LogUtils.Error($"{LogTag} OnOpen执行异常: {e.Message}\n{e.StackTrace}");
        }
    }

    /// <summary>
    /// 关闭界面（由UIManager统一调用，外部禁止直接调用）
    /// </summary>
    public void Close() {
        if (!IsOpened) {
            LogUtils.Warning($"{LogTag} 重复关闭界面，直接忽略");
            return;
        }

        LogUtils.Info($"{LogTag} 界面关闭");

        try {
            OnClose();
        } catch (Exception e) {
            LogUtils.Error($"{LogTag} OnClose执行异常: {e.Message}\n{e.StackTrace}");
        } finally {
            // 强制清理事件与上下文，保证无泄漏
            EventBus.UnsubscribeAll(this);
            CurrentContext = null;
            IsOpened = false;
        }
    }

    /// <summary>
    /// 界面进入钩子：子类重写实现初始化、事件订阅、数据刷新
    /// </summary>
    protected virtual void OnOpen(IProcedureContext context) {
    }

    /// <summary>
    /// 界面退出钩子：子类重写实现业务清理
    /// 事件注销由基类统一处理，子类无需手动编写
    /// </summary>
    protected virtual void OnClose() {
    }

    /// <summary>
    /// 销毁兜底：非正常关闭时也清理事件订阅
    /// </summary>
    protected virtual void OnDestroy() {
        if (IsOpened) {
            LogUtils.Warning(
                $"{LogTag} 界面被直接销毁，未走正常Close流程，兜底清理事件");
            EventBus.UnsubscribeAll(this);
            CurrentContext = null;
            IsOpened = false;
        }
    }
}
}