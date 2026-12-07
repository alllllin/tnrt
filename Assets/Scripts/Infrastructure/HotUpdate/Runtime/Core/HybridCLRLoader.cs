using System;
using System.Reflection;
using HybridCLR;
using Infrastructure.Common;

namespace Infrastructure.HotUpdate {
internal class HybridCLRLoader {
    /// <summary>
    /// 执行完整的热更代码加载流程
    /// </summary>
    /// <param name="hotfixDllBytes">热更业务代码 DLL 字节流</param>
    /// <param name="aotMetadataBytes">AOT 泛型元数据补充 DLL 字节流</param>
    /// <returns>加载结果：错误码 + 错误描述</returns>
    internal (HotUpdateResultCode Code, string ErrorMsg,
              Assembly HotfixAssembly) LoadHotfixCode(byte[] hotfixDllBytes,
                      byte[] aotMetadataBytes) {
        try {
            LogUtils.Info("[HotUpdate] 开始补全 AOT 泛型元数据");

            // 空值兼容：无元数据则跳过补全
            if (aotMetadataBytes != null && aotMetadataBytes.Length > 0) {
               LoadImageErrorCode loadMetaResult = RuntimeApi.LoadMetadataForAOTAssembly(
                                                       aotMetadataBytes, HomologousImageMode.SuperSet);
                if (loadMetaResult != LoadImageErrorCode.OK) {
                    string error = $"AOT 元数据加载失败，错误码：{loadMetaResult}";
                    LogUtils.Error($"[HotUpdate] {error}");
                    return (HotUpdateResultCode.VerifyFailed, error, null);
                }
            }

            // 加载热更业务程序集
            LogUtils.Info("[HotUpdate] 开始加载热更代码程序集");

            // 前置校验：字节流有效性
            if (hotfixDllBytes == null || hotfixDllBytes.Length == 0) {
                string error = "热更 DLL 字节流为空，无法加载程序集";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error, null);
            }

            Assembly hotfixAssembly;
            try {
                hotfixAssembly = Assembly.Load(hotfixDllBytes);
            } catch (Exception ex) {
                string error = $"程序集加载异常：{ex.Message}";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error, null);
            }

            // 加载结果校验
            if (hotfixAssembly == null) {
                string error = "程序集加载完成但返回空实例";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error, null);
            }

            // 复用已加载的实例，不再重复加载
            return (HotUpdateResultCode.Success, string.Empty, hotfixAssembly);
        } catch (Exception ex) {
            string error = $"热更代码加载流程异常：{ex.Message}";
            LogUtils.Error($"[HotUpdate] {error}");
            return (HotUpdateResultCode.UnknownError, error, null);
        }
    }
    /// <summary>
/// 通过反射调用热更程序集的入口初始化方法
/// </summary>
/// <param name="hotfixAssembly">已加载的热更程序集</param>
/// <param name="entryTypeName">入口类完整名称（含命名空间）</param>
/// <param name="entryMethodName">入口静态方法名称</param>
/// <returns>执行结果：错误码 + 错误描述</returns>
/// 作用是？
    internal (HotUpdateResultCode Code,
              string ErrorMsg) InvokeEntryMethod(Assembly hotfixAssembly,
                      string entryTypeName, string entryMethodName) {
        try {
            LogUtils.Info(
                $"[HotUpdate] 调用热更入口 {entryTypeName}.{entryMethodName}");

            // 查找入口类
            Type entryType = hotfixAssembly.GetType(entryTypeName);
            if (entryType == null) {
                string error = $"热更程序集中找不到入口类：{entryTypeName}";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error);
            }

            // 查找入口静态方法
            MethodInfo entryMethod = entryType.GetMethod(entryMethodName,
                                     BindingFlags.Static | BindingFlags.Public);
            if (entryMethod == null) {
                string error = $"入口类中找不到静态公共方法：{entryMethodName}";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error);
            }
            ParameterInfo[] parameters = entryMethod.GetParameters();
            if (parameters.Length != 0)
            {
                string error = $"入口方法签名不合法：必须为无参方法，当前包含 {parameters.Length} 个参数";
                LogUtils.Error($"[HotUpdate] {error}");
                return (HotUpdateResultCode.VerifyFailed, error);
            }
            // 无参调用
            entryMethod.Invoke(null, null);
            return (HotUpdateResultCode.Success, string.Empty);
        } catch (Exception ex) {
            Exception realEx = ex is TargetInvocationException tie ? tie.InnerException : ex;
            string error = $"调用热更入口异常：{realEx?.Message}";
            LogUtils.Error($"[HotUpdate] {error}");
            return (HotUpdateResultCode.UnknownError, error);
        }
    }
}
}