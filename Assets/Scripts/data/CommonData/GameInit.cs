namespace Data.CommonData
{
    /// <summary>
    /// 游戏初始化进度更新事件
    /// </summary>
    public struct GameInitProgressEvent
    {
        /// <summary>
        /// 初始化总进度，取值范围 0.0~1.0
        /// </summary>
        public float Progress;
    }

    /// <summary>
    /// 游戏初始化异常事件
    /// </summary>
    public struct GameInitErrorEvent
    {
        /// <summary>
        /// 错误描述信息
        /// </summary>
        public string ErrorMsg;
    }

    /// <summary>
    /// 游戏初始化全部完成事件
    /// </summary>
    public struct GameInitCompleteEvent
    {
    }
}