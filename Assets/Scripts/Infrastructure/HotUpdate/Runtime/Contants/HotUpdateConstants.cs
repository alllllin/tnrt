namespace Infrastructure.HotUpdate
{
    /// <summary>
    /// 热更新模块常量配置
    /// 集中存放所有固定参数，避免魔法数字硬编码
    /// </summary>
    internal static class HotUpdateConstants
    {
        /// <summary>
        /// 网络错误默认最大重试次数
        /// </summary>
        public static readonly int DefaultRetryCount = 2;

        /// <summary>
        /// 资源下载超时时间（秒）
        /// 【预留】当前未实现超时逻辑，后续接入 CancellationToken 时启用
        /// </summary>
        public static readonly int DownloadTimeoutSeconds = 60;

        /// <summary>
        /// 版本检查超时时间（秒）
        /// 【预留】当前未实现超时逻辑，后续接入 CancellationToken 时启用
        /// </summary>
        public static readonly int CheckTimeoutSeconds = 10;

        /// <summary>
        /// 重试基础等待间隔（秒）
        /// 【预留】当前未实现指数退避重试逻辑
        /// </summary>
        public static readonly int RetryDelaySeconds = 2;
    }
}