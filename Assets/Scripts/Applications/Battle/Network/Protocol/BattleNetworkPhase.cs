namespace Applications.Battle.Network.Protocol
{
    /// <summary>
    /// 网络战斗生命周期阶段，与 BattleSession 的业务阶段分离。
    /// </summary>
    public enum BattleNetworkPhase
    {
        Waiting,
        Preparing,
        Running,
        Resolving,
        Finished
    }
}
