using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;

namespace Applications.Procedure {
/// <summary>
/// 主大厅流程状态
/// 游戏全局枢纽状态，负责大厅场景下的宏观流程调度
/// 纯调度零业务逻辑，不介入大厅内UI面板切换
/// </summary>
public class ProcedureMainHall : ProcedureBase {
    /// <summary>
/// 当前状态的类型标识
/// </summary>
    public override ProcedureType StateType => ProcedureType.MainHall;

/// <summary>
/// 进入主大厅状态
/// </summary>
    public override void OnEnter(IProcedureContext context) {
        base.OnEnter(context);
        LogUtils.Info("[ProcedureMainHall] 进入主大厅状态");

        // TODO：后续接入业务模块后，启用对应事件订阅
        // EventBus.Subscribe<StartMatchEvent>(OnStartMatch);
    }

/// <summary>
/// 主大厅状态帧更新
/// </summary>
    public override void OnUpdate(float deltaTime) {
        base.OnUpdate(deltaTime);
    }

/// <summary>
/// 退出主大厅状态
/// </summary>
    public override void OnExit() {
        // TODO：与订阅一一对应注销，必须成对出现
        // EventBus.Unsubscribe<StartMatchEvent>(OnStartMatch);

        base.OnExit();
        LogUtils.Info("[ProcedureMainHall] 退出主大厅状态");
    }
/// <summary>
/// 开始匹配事件回调
/// 后续接入匹配模块后启用
/// </summary>
    private void OnStartMatch() {
        ProcedureManager.Instance.ChangeState(ProcedureType.Match);
    }
}
}