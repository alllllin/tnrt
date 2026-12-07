namespace Applications.MatchModule
{
    /// <summary>
    /// 匹配状态枚举
    /// </summary>
    public enum MatchState
    {
        /// <summary>
        /// 空闲，未匹配
        /// </summary>
        None,
        /// <summary>
        /// 匹配中
        /// </summary>
        Matching,
        /// <summary>
        /// 匹配成功
        /// </summary>
        Success,
        /// <summary>
        /// 匹配失败
        /// </summary>
        Failed,
        /// <summary>
        /// 匹配超时
        /// </summary>
        Timeout
    }
}