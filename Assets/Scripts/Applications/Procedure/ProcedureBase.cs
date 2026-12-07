using Data.CommonData;

namespace Applications.Procedure {
/// <summary>
/// 流程状态基类
/// 所有具体流程状态的父类，定义统一生命周期
/// 纯逻辑类，不继承MonoBehaviour，生命周期由ProcedureManager统一驱动
/// </summary>
public abstract class ProcedureBase {
    /// <summary>
/// 当前状态对应的类型枚举
/// 子类必须实现，返回自身对应的状态类型
/// </summary>
    public abstract ProcedureType StateType {
        get;
    }

/// <summary>
/// 当前状态的流程上下文数据
/// 由进入状态时传入，子类可直接读取使用
/// </summary>
    protected IProcedureContext CurrentContext;

/// <summary>
/// 状态进入时调用，执行初始化逻辑
/// 不允许执行跳转
/// </summary>
/// <param name="context">传入的流程上下文数据</param>
    public virtual void OnEnter(IProcedureContext context) {
        CurrentContext = context;
    }

/// <summary>
/// 状态存续期间每帧调用，执行帧更新逻辑
/// </summary>
/// <param name="deltaTime">帧间隔时间</param>
    public virtual void OnUpdate(float deltaTime) {
    }

/// <summary>
/// 状态退出时调用，执行清理逻辑
/// </summary>
    public virtual void OnExit() {
        CurrentContext = null;
    }
}
}