using UnityEngine;

namespace Applications.GameRoot
{
    /// <summary>
    /// 引擎级运行环境统一配置
    /// 仅在游戏启动Awake阶段执行一次，配置所有与业务无关的全局运行参数
    /// 绝对不包含任何业务逻辑、流程控制
    /// </summary>
    public static class GameAppSettings
    {
        /// <summary>
        /// 应用全部全局运行环境配置
        /// 仅在游戏启动Awake阶段调用一次
        /// </summary>
        public static void Apply()
        {
            // ========== 渲染帧率配置 ==========
            // 关闭垂直同步，否则targetFrameRate不生效
            QualitySettings.vSyncCount = 0;
            // 目标帧率60，格斗游戏标准流畅基准
            Application.targetFrameRate = 60;

            // ========== 运行模式配置 ==========
            // 后台继续运行，编辑器切窗口/真机切后台不暂停，适配演示场景
            Application.runInBackground = true;
            // 禁止屏幕自动休眠，移动端演示生效
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // ========== 调试配置 ==========
            // Demo阶段全开日志，便于排查问题
            Debug.unityLogger.logEnabled = true;
        }
    }
}