三、已知技术债（高优先级，后续必须迁移）
1. 场景加载临时实现
问题位置：GameInitializer.cs → LoadMainMenuScene() 方法
问题描述：当前直接调用 UnityEngine.SceneManagement 原生 API 实现场景加载与资源清理，职责越界；按架构约定该能力应由 SceneLoader 模块封装提供。
迁移目标：SceneLoader 模块开发完成后，移除原生 API 调用，替换为统一场景加载接口。
替换参考代码（已注释在对应方法内）：
csharp
运行
SceneLoader.Instance.LoadSceneAsync(
    sceneName: GameLaunchSettings.MainMenuSceneName,
    loadMode: LoadSceneMode.Single,
    onCompleted: () =>
    {
        OnProgress?.Invoke(1.0f);
        OnCompleted?.Invoke();
        LogUtils.Info("[GameInitializer] 游戏启动流程全部完成");
    });
检索标记：TODO 架构迁移、【架构技术债】

1. EventBus 补充状态通知
现状：启动主流程完全通过回调驱动，未使用全局 EventBus，规避了时序与异常中断风险，但其他模块无法主动监听热更完成、启动完成等状态。
优化方向：
核心原则不变：启动主链路继续保留回调驱动，保证时序绝对可控
补充广播：在热更完成、启动完成等关键节点，通过 EventBus 广播对应事件，供非核心模块（埋点、UI 提示、资源预热）自行订阅
注意事项：禁止用 EventBus 事件替代回调驱动核心初始化链路