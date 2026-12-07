using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Infrastructure.Common;
using System;
namespace Infrastructure.HotUpdate {
internal class AddressablesUpdater {
    /// <summary>
    /// 资源版本检查结果
    /// </summary>
    internal struct CheckResult {
        /// <summary> 是否存在可用的资源更新 </summary>
        public bool HasUpdate;
        /// <summary> 增量更新包总大小（字节） </summary>
        public long TotalSizeBytes;
    }

    /// <summary>
    /// 检查远端资源版本差异
    /// </summary>
    /// <returns>检查结果，包含是否有更新、更新包总大小</returns>
    // 方法签名新增入参
internal async System.Threading.Tasks.Task<(HotUpdateResultCode code, string errorMsg, CheckResult result)>
CheckForUpdateAsync(string hotfixDllKey, string aotMetadataKey) {
    LogUtils.Info("[HotUpdate] 开始检查资源版本");


    AsyncOperationHandle<System.Collections.Generic.List<string>> checkHandle = default;
    AsyncOperationHandle<long> sizeHandle = default;
    try {
        checkHandle = Addressables.CheckForCatalogUpdates(false);
        await checkHandle.Task;
        if (checkHandle.Status != AsyncOperationStatus.Succeeded) {
            string error = $"资源版本检查失败：{checkHandle.OperationException?.Message}";
            LogUtils.Error($"[HotUpdate] 资源版本检查失败：{checkHandle.OperationException}");
            return (HotUpdateResultCode.NetworkError, error, default);
        }

        System.Collections.Generic.List<string> updateCatalogs = checkHandle.Result;
        if (updateCatalogs == null || updateCatalogs.Count == 0) {
            LogUtils.Info("[HotUpdate] 资源版本一致，无需更新");
            return (HotUpdateResultCode.Success, string.Empty,
                    new CheckResult { HasUpdate = false, TotalSizeBytes = 0 });
        }

        // ========== 新增：先静默更新catalog清单 ==========
        AsyncOperationHandle updateCatalogHandle = Addressables.UpdateCatalogs(updateCatalogs, false);
        await updateCatalogHandle.Task;
        if (updateCatalogHandle.Status != AsyncOperationStatus.Succeeded) {
            string error = $"资源清单更新失败：{updateCatalogHandle.OperationException?.Message}";
            LogUtils.Error($"[HotUpdate] {error}");
            Addressables.Release(updateCatalogHandle);
            return (HotUpdateResultCode.NetworkError, error, default);
        }
        Addressables.Release(updateCatalogHandle);

        // ========== 修改：用真实资源Key计算大小，替代原catalog列表传参 ==========
        System.Collections.Generic.List<string> assetKeys = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrEmpty(hotfixDllKey)) assetKeys.Add(hotfixDllKey);
        if (!string.IsNullOrEmpty(aotMetadataKey)) assetKeys.Add(aotMetadataKey);
        
        sizeHandle = Addressables.GetDownloadSizeAsync(assetKeys);
        await sizeHandle.Task;
        if (sizeHandle.Status != AsyncOperationStatus.Succeeded) {
            string error = $"获取更新大小失败：{sizeHandle.OperationException?.Message}";
            LogUtils.Error($"[HotUpdate] {error}");
            return (HotUpdateResultCode.NetworkError, error, default);
        }

        long totalSize = sizeHandle.Result;
        LogUtils.Info($"[HotUpdate] 检测到资源更新，总大小：{totalSize} 字节");
        return (HotUpdateResultCode.Success, string.Empty,
                new CheckResult { HasUpdate = true, TotalSizeBytes = totalSize });
    } catch (Exception ex) {
        string error = $"资源版本检查异常：{ex.Message}";
        LogUtils.Error($"[HotUpdate] {error}");
        return (HotUpdateResultCode.NetworkError, error, default);
    } finally {
        if (checkHandle.IsValid()) {
            Addressables.Release(checkHandle);
        }
        if (sizeHandle.IsValid()) {
            Addressables.Release(sizeHandle);
        }
    }
}
    /// <summary>
/// 执行增量资源更新下载
/// </summary>
/// <param name="onProgress">下载进度回调（0.0~1.0）</param>
/// <returns>执行结果：错误码 + 错误描述</returns>
    // 方法签名新增入参
internal async System.Threading.Tasks.Task<(HotUpdateResultCode Code, string ErrorMsg)>
ExecuteUpdateAsync(string hotfixDllKey, string aotMetadataKey, System.Action<float> onProgress) {
    LogUtils.Info("[HotUpdate] 开始执行增量资源更新");

    AsyncOperationHandle downloadHandle = default;
    try {
        // 组装待下载的资源Key
        System.Collections.Generic.List<string> assetKeys = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrEmpty(hotfixDllKey)) assetKeys.Add(hotfixDllKey);
        if (!string.IsNullOrEmpty(aotMetadataKey)) assetKeys.Add(aotMetadataKey);

        // 真实下载资源bundle及所有依赖
        downloadHandle = Addressables.DownloadDependenciesAsync(assetKeys, Addressables.MergeMode.Union, false);

        while (!downloadHandle.IsDone) {
            onProgress?.Invoke(downloadHandle.PercentComplete);
            await System.Threading.Tasks.Task.Delay(100);
        }

        if (downloadHandle.Status != AsyncOperationStatus.Succeeded) {
            string error = $"资源下载失败：{downloadHandle.OperationException?.Message}";
            LogUtils.Error($"[HotUpdate] {error}");
            HotUpdateResultCode code = ConvertExceptionToResultCode(downloadHandle.OperationException);
            return (code, error);
        }

        onProgress?.Invoke(1.0f);
        LogUtils.Info("[HotUpdate] 资源更新下载完成");
        return (HotUpdateResultCode.Success, string.Empty);
    } catch (Exception ex) {
        string error = $"资源下载异常：{ex.Message}";
        LogUtils.Error($"[HotUpdate] {error}");
        return (HotUpdateResultCode.NetworkError, error);
    } finally {
        if (downloadHandle.IsValid()) {
            Addressables.Release(downloadHandle);
        }
    }
}
/// <summary>
/// 清空所有热更资源缓存，回退到安装包原生版本
/// </summary>
    internal bool ClearAllCache() {
        try {
            LogUtils.Warning("[HotUpdate] 开始清空所有热更资源缓存");

            bool clearSuccess = Caching.ClearCache();

            if (clearSuccess) {
                LogUtils.Info("[HotUpdate] 所有热更资源缓存清理完成");
            } else {
                LogUtils.Warning("[HotUpdate] 资源缓存清理未完全执行，部分文件可能被占用");
            }

            return clearSuccess;
        } catch (Exception ex) {
            LogUtils.Error($"[HotUpdate] 清理缓存异常：{ex.Message}");
            return false;
        }
    }
/// <summary>
/// 将原生异常转换为标准错误码
/// </summary>
    private HotUpdateResultCode ConvertExceptionToResultCode(System.Exception ex) {
        if (ex == null)
            return HotUpdateResultCode.UnknownError;

        string msg = ex.Message.ToLower();

        // 网络类错误
        if (msg.Contains("network") || msg.Contains("timeout") ||
                msg.Contains("connection") || msg.Contains("unreachable")) {
            return HotUpdateResultCode.NetworkError;
        }

        // 校验类错误
        if (msg.Contains("hash") || msg.Contains("crc") || msg.Contains("integrity") ||
                msg.Contains("corrupt")) {
            return HotUpdateResultCode.VerifyFailed;
        }

        // 磁盘空间不足
        if (msg.Contains("disk") || msg.Contains("space") ||
                msg.Contains("not enough")) {
            return HotUpdateResultCode.DiskSpaceNotEnough;
        }

        return HotUpdateResultCode.UnknownError;
    }
    #region 热更流程内资源读取（临时收口，读取需求≥3个时拆分独立类）
    /// <summary>
    /// 从资源中加载热更DLL的字节流
    /// </summary>
    /// <param name="assetKey">DLL资源的寻址Key</param>
    /// <returns>字节流数组，加载失败返回null</returns>
    /// <remarks>
    /// 临时收口说明：
    /// 1. 仅服务于热更新流程内部，不提供通用业务资源加载能力
    /// 2. 避免门面层直接触碰Addressables原生API，保证封装性
    /// 3. 若后续新增读取方法达到3个及以上，拆分至独立 HotUpdateAssetReader 类
    /// </remarks>
    internal async System.Threading.Tasks.Task<byte[]> LoadDllBytesAsync(
        string assetKey) {
        if (string.IsNullOrEmpty(assetKey)) {
            LogUtils.Warning("[HotUpdate] DLL资源Key为空，跳过加载");
            return null;
        }

        AsyncOperationHandle<TextAsset> loadHandle = default;
        try{  
            loadHandle = Addressables.LoadAssetAsync<TextAsset>(assetKey);
            await loadHandle.Task;

            if (loadHandle.Status != AsyncOperationStatus.Succeeded) {
                LogUtils.Error(
                    $"[HotUpdate] 加载DLL资源失败：{assetKey}, 错误：{loadHandle.OperationException}");
                return null;
            }

        byte[] bytes = loadHandle.Result.bytes;
        return bytes;
    }
    catch (System.Exception ex)
    {
        LogUtils.Error($"[HotUpdate] 加载DLL资源异常：{assetKey}, 异常：{ex.Message}");
        return null;
                
    }
    finally
    {
        // 统一收口资源释放，无论成功/失败/异常，句柄有效就释放
        if (loadHandle.IsValid())
        {
            Addressables.Release(loadHandle);
        }
    }
    }
    #endregion
}
}