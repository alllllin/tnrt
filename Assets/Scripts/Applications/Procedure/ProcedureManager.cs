using UnityEngine;
using System.Collections.Generic;
using Infrastructure.Common;
using Data.CommonData;
using Applications.SceneLoader;
using Infrastructure.EventSystem;

namespace Applications.Procedure {
/// <summary>
/// 流程状态管理器
/// 全局宏观状态调度唯一入口，纯调度零业务逻辑
/// 负责状态注册、生命周期驱动、场景加载调度、全局事件派发
/// </summary>
public class ProcedureManager : MonoSingleton<ProcedureManager> {
    // 状态字典：状态类型 -> 状态实例
    private readonly Dictionary<ProcedureType, ProcedureBase> _stateMap = new
    Dictionary<ProcedureType, ProcedureBase>();

    // 状态栈：记录状态跳转历史，支持回退
    private readonly Stack<ProcedureType> _stateStack = new Stack<ProcedureType>();

    // 当前激活的状态实例
    private ProcedureBase _currentState;

    private IProcedureContext _currentContext;
    // 是否正在执行状态切换（防止重复切换）
    private bool _isSwitching;
    // 管理器是否已销毁
    private bool _isDisposed;

    protected override void Awake() {
        base.Awake();
        if (Instance != this) return;
    }
    /// <summary>
/// 注册一个状态实例
/// 内部方法，仅在初始化时调用
/// </summary>
    private void RegisterState(ProcedureBase state) {
        if (state == null) {
            LogUtils.Error("[ProcedureManager] 注册状态失败，状态实例为空");
            return;
        }

        if (_stateMap.ContainsKey(state.StateType)) {
            LogUtils.Warning(
                $"[ProcedureManager] 状态 {state.StateType} 已注册，跳过重复注册");
            return;
        }

        _stateMap.Add(state.StateType, state);
        LogUtils.Info($"[ProcedureManager] 注册状态：{state.StateType}");
    }

/// <summary>
/// 尝试获取指定类型的状态实例
/// </summary>
    private bool TryGetState(ProcedureType type, out ProcedureBase state) {
        return _stateMap.TryGetValue(type, out state);
    }

/// <summary>
/// 获取当前所处的状态类型
/// </summary>
    public ProcedureType GetCurrentState() {
        return _currentState?.StateType ?? ProcedureType.None;
    }
/// <summary>
/// 当前流程状态的上下文，只读暴露。
/// </summary>
    public IProcedureContext CurrentContext => _currentContext;

/// <summary>
/// 判断当前是否处于指定状态
/// </summary>
    public bool IsInState(ProcedureType type) {
        return _currentState != null && _currentState.StateType == type;
    }
    private void Update() {
        if (_currentState == null || _isDisposed||_isSwitching) return;

        try {
            _currentState.OnUpdate(Time.unscaledDeltaTime);
        } catch (System.Exception e) {
            LogUtils.Error(
                $"[ProcedureManager] 状态帧更新异常：{_currentState.StateType}，异常：{e}");
        }
    }

/// <summary>
/// 进入指定状态
/// 增加异常保护，即使状态内部逻辑抛错，也保证状态标记生效
/// </summary>
    private void EnterState(ProcedureBase state, IProcedureContext context) {
        try {
            state.OnEnter(context);
        } catch (System.Exception e) {
            LogUtils.Error(
                $"[ProcedureManager] 状态进入异常：{state.StateType}，异常：{e}");
            // 进入异常也标记当前状态，避免出现无状态空窗
            _currentState = state;
        }finally
        {
            // 即使 OnEnter 内部出现异常，也保持流程状态和上下文一致。
            _currentState = state;
            _currentContext = context;
        }
    }

/// <summary>
/// 退出当前状态
/// 增加异常保护，即使状态内部逻辑抛错，也保证状态完整退出
/// </summary>
    private void ExitCurrentState() {
        if (_currentState == null) return;

        try {
            _currentState.OnExit();
        } catch (System.Exception e) {
            LogUtils.Error(
                $"[ProcedureManager] 状态退出异常：{_currentState.StateType}，异常：{e}");
        } finally {
            // 无论是否异常，强制清空当前状态，保证调度正常
            _currentState = null;
            _currentContext = null;
        }
    }

/// <summary>
/// 状态切换核心内部方法
/// </summary>
/// <param name="targetType">目标状态类型</param>
/// <param name="context">上下文数据</param>
/// <param name="addToStack">是否将旧状态加入历史栈</param>
    private void DoChangeState(ProcedureType targetType, IProcedureContext context,
                               bool addToStack) {
        // 1. 前置合法性校验
        if (_isSwitching) {
            LogUtils.Warning(
                $"[ProcedureManager] 正在切换状态中，忽略新的切换请求：{targetType}");
            return;
        }

        if (!TryGetState(targetType, out var targetState)) {
            LogUtils.Error(
                $"[ProcedureManager] 切换状态失败，目标状态未注册：{targetType}");
            return;
        }

        if (_currentState != null && _currentState.StateType == targetType) {
            LogUtils.Info(
                $"[ProcedureManager] 已处于目标状态：{targetType}，直接返回");
            return;
        }

        _isSwitching = true;
        ProcedureType oldType = GetCurrentState();
        LogUtils.Info(
            $"[ProcedureManager] 开始切换状态：{oldType} -> {targetType}");

        // 2. 先加载目标场景，成功后再执行状态切换
        string sceneKey = targetType.ToString();
        Applications.SceneLoader.SceneLoader.Instance.LoadSceneAsync(
            sceneKey,
            SceneLoadMode.Single,
        onSuccess: () => {

            // 异步回调有效性校验：已销毁则直接返回
            if (_isDisposed || Instance == null)
                return;
            try {
                // 3. 场景加载成功，正式执行状态切换
                // 3.1 退出旧状态
                ExitCurrentState();

                // 3.2 记录状态历史栈
                if (addToStack && oldType != ProcedureType.None)
                    _stateStack.Push(oldType);

                // 3.3 进入新状态
                EnterState(targetState, context);
                _isSwitching = false;

                // 3.4 派发全局状态切换事件
                EventBus.Publish(new ProcedureStateChangedEvent {
                    OldState = oldType,
                    NewState = targetType,
                    Context = context
                });
            } finally {
                // 无论成功失败，强制释放切换锁
                _isSwitching = false;
            }
        },
        onFailed: error => {
            // 异步回调有效性校验：已销毁则直接返回
            if (_isDisposed || Instance == null)
                return;
            LogUtils.Error(
                $"[ProcedureManager] 状态切换失败，场景加载错误：{error}");
            _isSwitching = false;
            // 极端场景兜底：当前无激活状态时，尝试进入主大厅作为保底
            if (oldType == ProcedureType.None) {
                LogUtils.Warning("[ProcedureManager] 初始状态加载失败，尝试兜底进入主大厅");
                if (TryGetState(ProcedureType.MainHall, out _)) {
                    StartProcedure(ProcedureType.MainHall);
                } else {
                    LogUtils.Error("[ProcedureManager] 兜底失败，主大厅状态未注册，流程无激活状态");
                }
            }
        });
    }
/// <summary>
/// 切换到指定流程状态
/// 正向跳转，会记录状态历史栈，支持回退
/// </summary>
/// <param name="targetType">目标状态类型</param>
/// <param name="context">传递给目标状态的上下文</param>
    public void ChangeState(ProcedureType targetType,
                            IProcedureContext context = null) {
        DoChangeState(targetType, context, addToStack: true);
    }
/// <summary>
/// 回退到上一个流程状态
/// </summary>
    public void BackToPreviousState() {
        if (_isSwitching) {
            LogUtils.Warning("[ProcedureManager] 正在切换状态中，无法回退");
            return;
        }

        if (_stateStack.Count == 0) {
            LogUtils.Warning("[ProcedureManager] 状态栈为空，无法回退");
            return;
        }

        ProcedureType prevType = _stateStack.Pop();
        LogUtils.Info($"[ProcedureManager] 回退到上一状态：{prevType}");

        // 回退不重复入栈
        DoChangeState(prevType, null, addToStack: false);
    }

/// <summary>
/// 取消当前正在进行的状态切换
/// 仅发起取消动作，回退与解锁由场景加载失败回调统一处理
/// </summary>
    public void CancelCurrentSwitch() {
        if (!_isSwitching)
            return;

        if (Applications.SceneLoader.SceneLoader.Instance == null) {
            LogUtils.Error("[ProcedureManager] 取消切换失败，场景加载模块实例为空");
            _isSwitching = false;
            return;
        }

        LogUtils.Info("[ProcedureManager] 发起取消当前状态切换");

        // 取消场景加载，后续回退、解锁由失败回调统一执行
        Applications.SceneLoader.SceneLoader.Instance.CancelCurrentLoad();
    }
/// <summary>
/// 初始化流程管理器，注册所有预设状态
/// 由GameRoot在所有底层模块就绪后调用
/// </summary>
    public void Init() {
        LogUtils.Info("[ProcedureManager] 开始初始化");

        // TODO：后续实现具体状态后，在此处注册
        RegisterState(new ProcedureLaunch());
        //登录等事宜迁移到场景初始加载场景一块，如有需要可以改回。
        //RegisterState(new ProcedureLogin());
        RegisterState(new ProcedureMainHall());
        RegisterState(new ProcedureBattle());
        //战斗的结算迁移到战斗模块自行设置ui管理，如有需要可以改回。
        //RegisterState(new ProcedureSettlement());

        LogUtils.Info("[ProcedureManager] 初始化完成");
    }

/// <summary>
/// 启动流程，进入首个初始状态
/// 由GameRoot在Init完成后调用，是游戏主流程的起点
/// </summary>
    public void StartProcedure(ProcedureType startType,
                               IProcedureContext context = null) {
        if (_currentState != null) {
            LogUtils.Warning("[ProcedureManager] 流程已启动，请勿重复调用StartProcedure");
            return;
        }

        if (!TryGetState(startType, out var startState)) {
            LogUtils.Error(
                $"[ProcedureManager] 启动失败，初始状态未注册：{startType}");
            return;
        }

        LogUtils.Info($"[ProcedureManager] 启动流程，初始状态：{startType}");

        // 启动首个状态，不入栈
        EnterState(startState, context);

        // 派发初始状态事件
        EventBus.Publish(new ProcedureStateChangedEvent {
            OldState = ProcedureType.None,
            NewState = startType,
            Context = context
        });
    }

/// <summary>
/// 销毁流程管理器，清理所有资源
/// 由GameRoot在游戏退出时调用
/// </summary>
    public void Dispose() {
        if (_isDisposed) return;
        LogUtils.Info("[ProcedureManager] 开始销毁");
// 1. 终止正在进行的状态切换与场景加载
        if (_isSwitching) {
            if (Applications.SceneLoader.SceneLoader.Instance != null)
                Applications.SceneLoader.SceneLoader.Instance.CancelCurrentLoad();

            _isSwitching = false;
        }

        // 2. 退出当前状态
        ExitCurrentState();

        // 3. 清空状态栈与状态字典
        _stateStack.Clear();
        _stateMap.Clear();

        _isDisposed = true;
        _isSwitching = false;

        LogUtils.Info("[ProcedureManager] 销毁完成");
    }

    protected override void OnDestroy() {
        base.OnDestroy();
        if (Instance != this) return;

        Dispose();
    }
}
}