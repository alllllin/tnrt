using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using HybridCLR.Editor;
using UnityEngine;
using HybridCLR.Editor.Commands;

namespace Infrastructure.HotUpdate.Editor {
/// <summary>
/// 热更包一键构建工具
/// 串联DLL编译、资源打包、版本号管理的完整流水线
/// 仅编辑器域生效，不参与真机打包
/// </summary>
internal static class HotUpdateBuildTool {
    /// <summary>
/// 构建配置常量
/// 所有路径、配置集中管理，避免魔法字符串散落
/// </summary>
    private static class BuildConfig {
        /// <summary> 热更DLL编译输出目录（HybridCLR默认输出路径） </summary>
        public const string HotfixDllOutputDir = "HybridCLRData/HotUpdateDlls/";

        /// <summary> Addressables热更资源存放目录（工程内） </summary>
        public const string AddressableHotfixResDir = "Assets/Addressables/Hotfix/";

        /// <summary> 热更包最终输出目录 </summary>
        public const string FinalPackageOutputDir = "ServerData/HotfixPackages/";

        /// <summary> 版本号记录文件路径 </summary>
        public const string VersionFilePath = "ProjectSettings/HotUpdateVersion.txt";

        /// <summary> 默认初始版本号 </summary>
        public const string DefaultInitialVersion = "1.0.0";

        public static readonly string[] HotUpdateAssemblyNames = new string[]
        {
            "Hotfix"
        };
    }
/// <summary>
/// 一键构建热更包 菜单栏入口
/// </summary>
    [MenuItem("Tools/HotUpdate/Build Hotfix Package")]
    private static void BuildHotfixPackageMenu() {
        try {
            LogInfo("开始执行热更包一键构建...");
            ExecuteFullBuildPipeline();
            LogInfo("热更包构建全部完成！");
            EditorUtility.DisplayDialog("构建成功",
                                        "热更包构建完成，已输出到指定目录", "确定");
        } catch (Exception ex) {
            LogError($"构建失败：{ex.Message}");
            EditorUtility.DisplayDialog("构建失败", ex.Message, "确定");
        } finally {
            EditorUtility.ClearProgressBar();
        }
    }

/// <summary>
/// 执行完整构建流水线
/// </summary>
    private static void ExecuteFullBuildPipeline() {
        // ========== 步骤1：前置环境校验 ==========
        EditorUtility.DisplayProgressBar("构建热更包", "前置环境校验...",
                                         0.0f);
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        LogInfo($"当前构建平台：{target}");

// ========== 步骤2：编译热更DLL ==========
        EditorUtility.DisplayProgressBar("构建热更包", "编译热更DLL...", 0.2f);
        LogInfo("开始编译热更代码DLL");

        CompileDllCommand.CompileDll(target);
        //if (!dllBuildResult) {
        //    throw new Exception("热更DLL编译失败，请查看控制台日志详情");
        //}
        //这里不确定源码是否会抛异常，但是函数本身是void，所以无法判断是否成功。    
        string dllSourceDir = Path.Combine(BuildConfig.HotfixDllOutputDir, target.ToString());
        if (!Directory.Exists(dllSourceDir)) {
            throw new Exception($"热更DLL输出目录不存在：{dllSourceDir}");
        }

        LogInfo("热更DLL编译完成");
// ========== 步骤3：拷贝DLL到Addressables资源目录 ==========
        EditorUtility.DisplayProgressBar("构建热更包",
                                         "同步DLL到资源目录...", 0.4f);
        LogInfo("拷贝热更DLL到Addressables资源目录");

        string resTargetDir = Path.Combine(BuildConfig.AddressableHotfixResDir, "Dlls");
        if (!Directory.Exists(resTargetDir)) {
            Directory.CreateDirectory(resTargetDir);
        }

// 清空旧DLL文件，避免残留
        foreach (string oldFile in Directory.GetFiles(resTargetDir, "*.bytes")) {
            File.Delete(oldFile);
        }

// 按配置白名单逐个拷贝业务DLL
        foreach (string assemblyName in BuildConfig.HotUpdateAssemblyNames)
        {
            string srcDllPath = Path.Combine(dllSourceDir, $"{assemblyName}.dll");
            if (!File.Exists(srcDllPath))
            {
                throw new Exception($"热更程序集编译产物缺失：{srcDllPath}");
            }
    
            // 输出为 .bytes，绕开托管插件机制
            string destPath = Path.Combine(resTargetDir, $"{assemblyName}.dll.bytes");
            File.Copy(srcDllPath, destPath, true);
}

// 刷新资源数据库，让Unity识别新文件
        AssetDatabase.Refresh();
        LogInfo("DLL同步完成");
// ========== 步骤4：构建Addressables资源包 ==========
    /*    EditorUtility.DisplayProgressBar("构建热更包",
                                         "构建Addressables资源包...", 0.7f);
        LogInfo("开始构建Addressables热更资源包");

        AddressableAssetSettings.BuildPlayerContent(out var buildResult);
        if (!string.IsNullOrEmpty(buildResult.Error)) {
            throw new Exception($"Addressables构建失败：{buildResult.Error}");
        }

        LogInfo("Addressables资源包构建完成");
// ========== 步骤5：版本号递增与归档 ==========
        EditorUtility.DisplayProgressBar("构建热更包", "生成版本归档...",
                                         0.9f);

        string currentVersion = GetCurrentVersion();
        string newVersion = IncrementVersion(currentVersion);
        SaveVersion(newVersion);

        string outputRoot = BuildConfig.FinalPackageOutputDir;
        Directory.CreateDirectory(outputRoot);
// 将构建好的资源包归档到带版本号的目录
        string versionOutputDir = Path.Combine(BuildConfig.FinalPackageOutputDir, newVersion);
        if (Directory.Exists(versionOutputDir)) {
            Directory.Delete(versionOutputDir, true);
        }
        Directory.Move(Path.Combine("ServerData", target.ToString()), versionOutputDir);

        LogInfo($"热更包已归档，版本号：{newVersion}，输出目录：{versionOutputDir}");*/
    }

    
/// <summary>
/// 读取当前本地版本号
/// </summary>
    private static string GetCurrentVersion() {
        if (!File.Exists(BuildConfig.VersionFilePath)) {
            return BuildConfig.DefaultInitialVersion;
        }
        return File.ReadAllText(BuildConfig.VersionFilePath).Trim();
    }

/// <summary>
/// 递增版本号（仅递增修订号）
/// </summary>
    private static string IncrementVersion(string version) {
        string[] parts = version.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[2], out int revision)) {
            throw new Exception(
                $"版本号格式错误：{version}，要求格式：x.y.z");
        }
        revision++;
        return $"{parts[0]}.{parts[1]}.{revision}";
    }

/// <summary>
/// 保存版本号到本地文件
/// </summary>
    private static void SaveVersion(string version) {
        File.WriteAllText(BuildConfig.VersionFilePath, version);
        AssetDatabase.Refresh();
    }
/// <summary>
/// 输出构建信息日志
/// </summary>
    private static void LogInfo(string message) {
        Debug.Log($"[HotUpdateBuild] {message}");
    }

/// <summary>
/// 输出构建错误日志
/// </summary>
    private static void LogError(string message) {
        Debug.LogError($"[HotUpdateBuild] {message}");
    }
}
}