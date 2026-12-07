using Data.CommonData;

namespace Applications.Battle
{
    /// <summary>
    /// 进入一场战斗时传递的上下文。
    /// 这里只保存本场战斗的选择和出生数据，不保存运行时状态。
    /// </summary>
    public sealed class BattleContext : IProcedureContext
    {
        public int PlayerCharacterId;
        public int OpponentCharacterId;

        public float PlayerSpawnX;
        public float PlayerSpawnY;
        public float PlayerSpawnZ;

        public float OpponentSpawnX;
        public float OpponentSpawnY;
        public float OpponentSpawnZ;

        // 网络战斗上下文，用于区分本地调试战斗和 Fusion 战斗。
        public bool IsNetworkBattle;
        public string MatchId;
        public byte PlayerSlot;

        public BattleContext(
            int playerCharacterId,
            int opponentCharacterId,
            float playerSpawnX,
            float playerSpawnY,
            float playerSpawnZ,
            float opponentSpawnX,
            float opponentSpawnY,
            float opponentSpawnZ,
            bool isNetworkBattle = false,
            string matchId = "",
            byte playerSlot = 0)
        {
            PlayerCharacterId = playerCharacterId;
            OpponentCharacterId = opponentCharacterId;

            PlayerSpawnX = playerSpawnX;
            PlayerSpawnY = playerSpawnY;
            PlayerSpawnZ = playerSpawnZ;

            OpponentSpawnX = opponentSpawnX;
            OpponentSpawnY = opponentSpawnY;
            OpponentSpawnZ = opponentSpawnZ;

            IsNetworkBattle = isNetworkBattle;
            MatchId = matchId;
            PlayerSlot = playerSlot;
        }
    }
}
