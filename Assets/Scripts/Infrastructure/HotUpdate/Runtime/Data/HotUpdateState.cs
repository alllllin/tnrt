namespace Infrastructure.HotUpdate
{
    /// <summary>
    /// 热更新全流程状态枚举
    /// </summary>
    public enum HotUpdateState
    {
        /// <summary>
        /// 空闲状态，未启动更新流程
        /// </summary>
        Idle,
        
        /// <summary>
        /// 正在检查远端版本差异
        /// </summary>
        Checking,
        
        /// <summary>
        /// 正在下载增量资源包
        /// </summary>
        Downloading,
        
        /// <summary>
        /// 正在加载热更代码程序集
        /// </summary>
        LoadingDll,
        
        /// <summary>
        /// 热更新全部完成
        /// </summary>
        Completed,
        
        /// <summary>
        /// 热更新执行失败
        /// </summary>
        Failed
    }
}