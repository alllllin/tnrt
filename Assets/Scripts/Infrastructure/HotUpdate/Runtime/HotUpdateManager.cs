using System;
using System.Threading.Tasks;
using Infrastructure.Common;
using Infrastructure.EventSystem;
using System.Reflection;
namespace Infrastructure.HotUpdate {
/// <summary>
/// 热更新管理器
/// 模块唯一对外门面，编排资源+代码一体化热更新全流程
/// </summary>
public class HotUpdateManager : Singleton<HotUpdateManager> {
    // 底层执行器实例
    private readonly AddressablesUpdater _addressablesUpdater;
    private readonly HybridCLRLoader _hybridCLRLoader;

    // 状态机与版本号
    private HotUpdateState _currentState;
    private string _currentVersion;
    /// <summary>
    /// 私有构造函数，单例内部自动调用
    /// </summary>
    public HotUpdateManager() {
        _addressablesUpdater = new AddressablesUpdater();
        _hybridCLRLoader = new HybridCLRLoader();

        _currentState = HotUpdateState.Idle;
        _currentVersion = string.Empty;

        LogUtils.Info("[HotUpdate] 热更新管理器初始化完成");
    }
    /// <summary>
/// 当前是否正在执行热更新
/// </summary>
    public bool IsUpdating => _currentState == HotUpdateState.Checking
    || _currentState == HotUpdateState.Downloading
    || _currentState == HotUpdateState.LoadingDll;

/// <summary>
/// 当前生效的热更新版本号
/// </summary>
    public string CurrentVersion => _currentVersion;
/// <summary>
/// 启动一站式热更新全流程
/// </summary>
/// <param name="cdnRootUrl">CDN资源根地址。注意：预留，当前未生效</param>
/// <param name="localVersion">本地基准版本号。注意：localVersion 未参与逻辑。如果后续需要做版本号展示、跨大版本更新拦截，再去读取更新后的 catalog 版本并更新字段。</param>
/// <param name="hotfixDllKey">热更DLL的资源寻址Key</param>
/// <param name="aotMetadataKey">AOT元数据DLL的资源寻址Key</param>
/// <param name="onSuccess">更新成功/无更新回调</param>
/// <param name="onError">更新失败回调，携带错误描述</param>
/// <param name="onProgress">总进度回调（0.0~1.0），可选</param>
    public void StartUpdate(string cdnRootUrl, string localVersion,
                            string hotfixDllKey, string aotMetadataKey,
                            Action onSuccess, Action<string> onError, Action<float> onProgress = null,
                            string entryTypeName = null, string entryMethodName = null) {
        // 重复调用防护
        if (IsUpdating) {
            LogUtils.Warning("[HotUpdate] 热更新正在进行中，重复调用已拦截");
            onError?.Invoke("热更新正在进行中，请勿重复调用");
            return;
        }

        // 参数基础校验：暂时没用到cdn，不管这里
        /*if (string.IsNullOrEmpty(cdnRootUrl)) {
            onError?.Invoke("CDN地址不能为空");
            return;
        }*/

        // 初始化状态，广播启动事件
        _currentState = HotUpdateState.Checking;
        _currentVersion = localVersion;

        LogUtils.Info(
            $"[HotUpdate] 启动热更新流程，本地版本：{localVersion}");
        EventBus.Publish(new HotUpdateStartedEvent());

        // 开启异步主流程
        _ = RunUpdateAsync(cdnRootUrl, hotfixDllKey, aotMetadataKey, onSuccess, onError,
                           onProgress, entryTypeName, entryMethodName);
    }
/// <summary>
/// 热更新主异步流程
/// </summary>
    private async Task RunUpdateAsync(string cdnRootUrl, string hotfixDllKey,
                                      string aotMetadataKey,
                                      Action onSuccess, Action<string> onError, Action<float> onProgress,
                                      string entryTypeName, string entryMethodName) {
        int retryCount = 0;
        try {
            // ========== 阶段1：版本检查 ==========
            LogUtils.Info("[HotUpdate] 阶段1：开始版本检查");
            (HotUpdateResultCode code, string errorMsg,
             AddressablesUpdater.CheckResult checkResult) =
                 await _addressablesUpdater.CheckForUpdateAsync(hotfixDllKey, aotMetadataKey);
            if (code != HotUpdateResultCode.Success) {
                HandleUpdateFailed(errorMsg, code, onError);
                return;
            }
            if (!checkResult.HasUpdate) {
                // 无更新，直接成功结束
                _currentState = HotUpdateState.Completed;
                LogUtils.Info("[HotUpdate] 无可用更新");

                // 直接推进到DLL加载阶段的进度
                onProgress?.Invoke(0.9f);
                EventBus.Publish(new HotUpdateProgressEvent { Progress = 0.9f });
            }
            if (checkResult.HasUpdate) {
            // ========== 阶段2：增量资源下载 ==========
            _currentState = HotUpdateState.Downloading;
            LogUtils.Info(
                $"[HotUpdate] 阶段2：开始下载增量资源，大小：{checkResult.TotalSizeBytes} 字节");

            while (retryCount <= HotUpdateConstants.DefaultRetryCount) {
                (HotUpdateResultCode code, string errorMsg) downloadResult =
                await _addressablesUpdater.ExecuteUpdateAsync(hotfixDllKey, aotMetadataKey,progress => {
                    // 进度折算逻辑不变
                    float totalProgress = 0.1f + progress * 0.8f;
                    onProgress?.Invoke(totalProgress);
                    EventBus.Publish(new HotUpdateProgressEvent { Progress = totalProgress });
                });

                if (downloadResult.code == HotUpdateResultCode.Success) {
                    break;
                }

                // 只有网络错误才重试
                if (downloadResult.code == HotUpdateResultCode.NetworkError
                        && retryCount < HotUpdateConstants.DefaultRetryCount) {
                    retryCount++;
                    LogUtils.Warning(
                        $"[HotUpdate] 资源下载失败，网络错误，第 {retryCount} 次重试");
                    continue;
                }

                // 非网络错误或重试耗尽，直接失败
                HandleUpdateFailed(downloadResult.errorMsg, downloadResult.code, onError);
                return;
            }
            }
// ========== 阶段3：热更代码加载 ==========
            _currentState = HotUpdateState.LoadingDll;
            LogUtils.Info("[HotUpdate] 阶段3：开始加载热更代码");
            

// 进度推进到90%
            onProgress?.Invoke(0.9f);
            EventBus.Publish(new HotUpdateProgressEvent { Progress = 0.9f });//这里设置两次是？

// 从资源中加载DLL字节流
            byte[] hotfixDllBytes = await _addressablesUpdater.LoadDllBytesAsync(
                                        hotfixDllKey);
            byte[] aotMetadataBytes = await _addressablesUpdater.LoadDllBytesAsync(
                                          aotMetadataKey);
            //这里是可能返回null的吧？在LoadHotfixCode里处理
// 执行代码加载
            (HotUpdateResultCode code, string errorMsg, Assembly hotfixAssembly) loadResult =
                _hybridCLRLoader.LoadHotfixCode(hotfixDllBytes, aotMetadataBytes);

            if (loadResult.code != HotUpdateResultCode.Success) {
                HandleUpdateFailed(loadResult.errorMsg, loadResult.code, onError);
                return;
            }
            // ========== 新增：按需执行热更入口初始化 ==========
            if (!string.IsNullOrEmpty(entryTypeName) &&
                    !string.IsNullOrEmpty(entryMethodName)) {
                LogUtils.Info("[HotUpdate] 执行热更代码入口初始化");
                (HotUpdateResultCode entryCode, string entryError) =
                    _hybridCLRLoader.InvokeEntryMethod(loadResult.hotfixAssembly, entryTypeName,
                                                       entryMethodName);

                if (entryCode != HotUpdateResultCode.Success) {
                    HandleUpdateFailed(entryError, entryCode, onError);
                    return;
                }
            }


// 进度推满
            onProgress?.Invoke(1.0f);
            EventBus.Publish(new HotUpdateProgressEvent { Progress = 1.0f });
// ========== 流程完成 ==========
            _currentState = HotUpdateState.Completed;
            LogUtils.Info("[HotUpdate] 热更新全流程执行完成");
            EventBus.Publish(new HotUpdateCompletedEvent { NewVersion = _currentVersion });
            onSuccess?.Invoke();
        } catch (Exception ex) {
            string errorMsg = $"热更新流程异常：{ex.Message}";
            HandleUpdateFailed(errorMsg, HotUpdateResultCode.UnknownError, onError);
        }
    }
/// <summary>
/// 统一处理更新失败逻辑
/// </summary>
    private void HandleUpdateFailed(string errorMsg, HotUpdateResultCode resultCode,
                                    Action<string> onError) {
        _currentState = HotUpdateState.Failed;
        LogUtils.Error($"[HotUpdate] 热更新失败：{errorMsg}");

        EventBus.Publish(new HotUpdateFailedEvent {
            ResultCode = resultCode,
            ErrorMessage = errorMsg
        });

        onError?.Invoke(errorMsg);
    }
/// <summary>
/// 清空所有热更缓存，回退到安装包原生版本
/// </summary>
    public void ClearAllHotfixCache() {
        if (IsUpdating) {
            LogUtils.Warning("[HotUpdate] 更新进行中，无法清空缓存");
            return;
        }

        _addressablesUpdater.ClearAllCache();
        _currentState = HotUpdateState.Idle;
        _currentVersion = string.Empty;

        LogUtils.Warning("[HotUpdate] 热更缓存已全部清空，已回退到原生版本");
    }
}
}