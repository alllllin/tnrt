using UnityEngine;
using UnityEngine.SceneManagement;
using Infrastructure.HotUpdate;
using Infrastructure.Network;
using Infrastructure.Network.Transport;
using Data.Config;
using Data.SaveManager;
using Infrastructure.Common;
using System;
using Data.CommonData;
using Applications.Auth;
using Applications.PlayerAsset;
using Applications.MatchModule;
namespace Applications.GameRoot {
/// <summary>
/// 游戏底层初始化流程编排器
/// 严格按拓扑顺序执行底层基础设施初始化链路，处理成功/失败分支，对外暴露进度与状态事件
/// 不依赖UI模块，不处理业务流程，不直接操作场景加载，不做流程跳转决策
/// 初始化完成后仅广播完成事件，由上层流程状态接管后续业务流转
/// </summary>
public static class GameInitializer {
    /// <summary> 启动总进度事件，取值范围 0.0~1.0，对应底层初始化全流程 </summary>
    public static event Action<float> OnProgress;

    // Retain the latest value so late-opening UI can recover missed progress events.
    public static float CurrentProgress { get; private set; }
    public static bool IsCompleted { get; private set; }

    /// <summary> 启动关键步骤失败事件，携带错误文本 </summary>
    public static event Action<string> OnError;

    /// <summary> 底层基础设施全部初始化完成事件 </summary>
    public static event Action OnCompleted;

    // 启动守卫：防止重复触发启动流程
    private static bool _isLaunched = false;

    /// <summary>
    /// 启动完整底层初始化流程
    /// 全局仅需调用一次
    /// </summary>
    public static void BeginLaunch() {
        if (_isLaunched) return;
        _isLaunched = true;
        CurrentProgress = 0.0f;
        IsCompleted = false;

        // ⚠️ 热更新必须最先执行，是配置表 catalog 更新的唯一来源
        HotUpdateManager.Instance.StartUpdate(
            cdnRootUrl: GameLaunchSettings.CdnRootUrl,
            localVersion: GameLaunchSettings.LocalVersion,
            hotfixDllKey: GameLaunchSettings.HotfixDllKey,
            aotMetadataKey: GameLaunchSettings.AotMetadataKey,
            onSuccess: OnHotUpdateSuccess,
            onError: OnHotUpdateFailed,
            onProgress: OnHotUpdateProgress,
            entryTypeName: GameLaunchSettings.HotfixEntryTypeName,
            entryMethodName: GameLaunchSettings.HotfixEntryMethodName
        );
    }

    // 热更进度回调：映射到总进度 0~90%
    private static void OnHotUpdateProgress(float progress) {
        PublishProgress(progress * 0.9f);
    }

    // 热更失败：容错继续，走本地资源流程
    private static void OnHotUpdateFailed(string errorMsg) {
        LogUtils.Error(
            $"[GameInitializer] 热更新失败，容错使用本地资源：{errorMsg}");
        OnError?.Invoke(errorMsg);

        // 继续执行后续初始化流程
        ExecutePostInitSteps();
    }

    // 热更成功：继续后续初始化
    private static void OnHotUpdateSuccess() {
        ExecutePostInitSteps();
    }

    // 执行热更之后的所有初始化步骤
    private static void ExecutePostInitSteps() {
        // 第二步：初始化配置表
        ConfigManager.Instance.Init();
        if (!ConfigManager.Instance.IsInitialized) {
            LogUtils.Warning("[GameInitializer] 配置表初始化失败，后续业务查表将返回默认值");
        }

        // ⚠️ 无条件调用增量重载，内部自行判断是否有更新，幂等安全
        ConfigManager.Instance.ReloadIncremental();
    
        //第三步：初始化存档模块
        SaveManager.Instance.Initialize("");

        // 第四步：初始化网络层并发起连接（异步非阻塞，不等待结果）
        INetTransport transport = GameLaunchSettings.UseMockTransport
                                  ? new MockTransport()
                                  : new TcpTransport();

        NetworkManager.Instance.Init(transport, GameLaunchSettings.ServerIp,
                                     GameLaunchSettings.ServerPort);
        AuthController.Instance.Init();
        PlayerAssetController.Instance.Init();
        MatchManager.Instance.Init();
        LogUtils.Info("[GameInitializer] 账号管理初始化完成");
        NetworkManager.Instance.Connect(); 
        // 底层基础设施全部初始化完成，进度推满
        PublishProgress(1.0f);
        IsCompleted = true;
        OnCompleted?.Invoke();
        LogUtils.Info("[GameInitializer] 底层基础设施初始化全部完成");
    }

    private static void PublishProgress(float progress) {
        CurrentProgress = Mathf.Clamp01(progress);
        OnProgress?.Invoke(CurrentProgress);
    }
}
}
