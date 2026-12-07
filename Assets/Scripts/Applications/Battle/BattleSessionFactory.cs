using Business.Battle;

namespace Applications.Battle
{
    /// <summary>
    /// BattleSession 的应用层创建入口。
    /// 本类只负责组装业务对象，不依赖 Unity、Fusion 或表现层。
    /// </summary>
    public static class BattleSessionFactory
    {
        /// <summary>
        /// 使用已经组装好的运行时定义创建战斗会话。
        /// 配置查询和表现数据组装由调用方负责。
        /// </summary>
        public static BattleSession Create(
            float moveSpeed,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            BattleParticipantSetup playerSetup,
            BattleParticipantSetup opponentSetup,
            float gravity,
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming = null,
            AirborneReactionRuleDefinition airborneReactionRules = null,
            CharacterRecoveryRuleDefinition recoveryRules = null,
            SubstitutionRuleDefinition substitutionRules = null)
        {
            return new BattleSession(
                moveSpeed,
                xMin,
                xMax,
                zMin,
                zMax,
                playerSetup,
                opponentSetup,
                gravity,
                airborneHurtPhaseTiming,
                airborneReactionRules,
                recoveryRules,
                substitutionRules);
        }
    }
}
