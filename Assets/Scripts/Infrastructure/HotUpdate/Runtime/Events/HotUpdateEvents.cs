namespace Infrastructure.HotUpdate
{
    /// <summary>
    /// 热更新流程启动事件
    /// </summary>
    public struct HotUpdateStartedEvent
    {
    }

    /// <summary>
    /// 热更新进度变化事件
    /// </summary>
    public struct HotUpdateProgressEvent
    {
        /// <summary>
        /// 当前总进度，取值 0.0 ~ 1.0
        /// </summary>
        public float Progress;
    }

    /// <summary>
    /// 热更新执行完成事件
    /// </summary>
    public struct HotUpdateCompletedEvent
    {
        /// <summary>
        /// 更新后的最新版本号
        /// </summary>
        public string NewVersion;
    }

    /// <summary>
    /// 热更新执行失败事件
    /// </summary>
    public struct HotUpdateFailedEvent
    {
        /// <summary>
        /// 错误码
        /// </summary>
        public HotUpdateResultCode ResultCode;
        
        /// <summary>
        /// 详细错误描述
        /// </summary>
        public string ErrorMessage;
    }
}