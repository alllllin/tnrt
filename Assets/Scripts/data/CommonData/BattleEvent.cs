namespace Data.CommonData
{
    /// <summary>
    /// GameServer 已确认 BattleServer 就绪，客户端可以开始加入 Fusion。
    /// </summary>
    public sealed class BattleReadyEvent
    {
        public string MatchId;
        public string RoomId;
        public byte PlayerSlot;
        public string JoinToken;
    }
}
