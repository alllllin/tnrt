namespace Infrastructure.HotUpdate
{
    /// <summary>
    /// 热更新执行结果错误码
    /// </summary>
    public enum HotUpdateResultCode
    {
        /// <summary>
        /// 未赋值（默认值，避免未初始化误判为成功）
        /// </summary>
        None = 0,

        /// <summary>
        /// 更新成功 / 无可用更新
        /// </summary>
        Success = 1,
        
        /// <summary>
        /// 网络连接错误（下载失败、超时、连接中断）
        /// </summary>
        NetworkError,
        
        /// <summary>
        /// 文件校验失败（哈希不匹配、文件损坏）
        /// </summary>
        VerifyFailed,
        
        /// <summary>
        /// 资源版本与代码版本不匹配
        /// </summary>
        VersionMismatch,
        
        /// <summary>
        /// 本地磁盘空间不足
        /// </summary>
        DiskSpaceNotEnough,
        
        /// <summary>
        /// 未知错误
        /// </summary>
        UnknownError
    }
}