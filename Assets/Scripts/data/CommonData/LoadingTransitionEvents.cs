namespace Data.CommonData
{
    /// <summary>
    /// 匹配成功弹窗关闭后，请求显示战斗加载页。
    /// </summary>
    public struct BattleLoadingRequestedEvent
    {
    }

    /// <summary>
    /// Battle 表现层已经满足开始战斗条件。
    /// 该事件由表现层发布，加载页只消费通用的准备完成信号。
    /// </summary>
    public struct BattleNetworkReadyForPresentationEvent
    {
        public string MatchId;
        public int StartTick;
    }
}
