using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;
using Applications.GameRoot;
namespace Applications.Procedure {
/// <summary>
/// 启动页流程状态
/// 游戏首个流程状态，负责启动初始化阶段的宏观调度
/// 纯调度零业务实现，不介入具体热更新、资源加载逻辑
/// </summary>
public class ProcedureLaunch : ProcedureBase {
    /// <summary>
/// 当前状态的类型标识
/// </summary>
    public override ProcedureType StateType => ProcedureType.Launch;

/// <summary>
/// 进入启动状态
/// </summary>
    public override void OnEnter(IProcedureContext context) {
        base.OnEnter(context);
        LogUtils.Info("[ProcedureLaunch] 进入启动状态");
        // 订阅初始化全周期事件
        GameRoot.GameInitializer.OnProgress += OnInitProgress;
        GameRoot.GameInitializer.OnError += OnInitError;
        GameRoot.GameInitializer.OnCompleted += OnInitComplete;
        GameRoot.GameInitializer.BeginLaunch();
        EventBus.Subscribe<EnterGameRequestEvent>(this, OnEnterGameRequest);
        // 开始执行全局底层初始化
    }
/// <summary>
/// 初始化进度更新回调
/// </summary>
    private void OnInitProgress(float progress) {
        // 流程层不处理UI展示，仅输出调试日志
        LogUtils.Info($"[ProcedureLaunch] 初始化进度：{progress:P0}");
         // 新增：通过事件总线广播进度，供UI等模块订阅
        EventBus.Publish(new GameInitProgressEvent
        {
            Progress = progress
        });
    }

/// <summary>
/// 初始化错误回调
/// 仅记录错误，具体重试由业务模块处理
/// </summary>
    private void OnInitError(string errorMsg) {
        LogUtils.Error($"[ProcedureLaunch] 初始化异常：{errorMsg}");
        EventBus.Publish(new GameInitErrorEvent
        {
            ErrorMsg = errorMsg
        });
    }

/// <summary>
/// 初始化完成回调
/// 全局前置准备就绪，等待登录流程继续
/// </summary>
    private void OnInitComplete() {
        // 新增：广播初始化完成事件，供UI层切换状态
        EventBus.Publish(new GameInitCompleteEvent());
        LogUtils.Info("[ProcedureLaunch] 全局初始化完成，等待用户登录。");
    }

/// <summary>
/// 启动状态帧更新
/// </summary>
    public override void OnUpdate(float deltaTime) {
        base.OnUpdate(deltaTime);
    }

/// <summary>
/// 退出启动状态
/// </summary>
    public override void OnExit() {
        // 注销所有初始化事件，与订阅一一对应
        GameRoot.GameInitializer.OnProgress -= OnInitProgress;
        GameRoot.GameInitializer.OnError -= OnInitError;
        GameRoot.GameInitializer.OnCompleted -= OnInitComplete;

        base.OnExit();
        LogUtils.Info("[ProcedureLaunch] 退出启动状态");
    }
    private void OnEnterGameRequest(EnterGameRequestEvent evt)
    {
        LogUtils.Info("[ProcedureLaunch] 收到进入游戏请求，切换至主大厅状态");
        ProcedureManager.Instance.ChangeState(ProcedureType.MainHall);
    }
}
}
