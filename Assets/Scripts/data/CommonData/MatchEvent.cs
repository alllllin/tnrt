namespace Data.CommonData
{
    /// <summary>
    /// 开始匹配请求事件
    /// 由UI层发布，匹配模块订阅处理
    /// 当前为纯触发事件，后续可扩展匹配模式、段位、组队等参数
    /// </summary>
    public class MatchStartRequestEvent
    {
    }

    /// <summary>
    /// 取消匹配请求事件
    /// 由UI层发布，匹配模块订阅处理
    /// 纯触发型事件，无需携带参数
    /// </summary>
    public class MatchCancelRequestEvent
    {
    }

    /// <summary>
    /// 匹配结果事件
    /// 匹配模块处理完成后发布，UI层、流程层各自订阅响应
    /// 成功可携带房间信息，失败携带错误提示
    /// </summary>
     public class MatchResultEvent
    {
        /// <summary>
        /// 是否匹配成功
        /// </summary>
        public bool IsSuccess;

        /// <summary>
        /// 错误信息（仅失败时有效）
        /// </summary>
        public string ErrorMsg;

        /// <summary>
        /// 对手账号（仅成功时有效）
        /// </summary>
        public string OpponentAccount;

        /// <summary>
        /// 战斗房间ID（仅成功时有效，Guid N格式）
        /// </summary>
        public string RoomId;

        /// <summary>
        /// 当前客户端自己的 BattleServer 加入凭证，仅成功匹配时有效。
        /// </summary>
        public string JoinToken;
    }
}
