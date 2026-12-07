using Business.Battle;
using Applications.Battle;

namespace Applications.Battle.Network.Protocol
{
    /// <summary>
    /// 单个角色的最终状态。客户端使用它表现，不重新运行战斗计算。
    /// </summary>
    public struct BattleCharacterSnapshot
    {
        public int Id;
        public float PositionX;
        public float PositionY;
        public float PositionZ;
        public float VelocityX;
        public float VelocityY;
        public float VelocityZ;
        public int FacingDirection;
        public CharacterActionState ActionState;
        public CharacterBodyState BodyState;
        public CharacterReactionState ReactionState;
        public CharacterLifeState LifeState;
        public AirborneHurtPhase AirborneHurtPhase;
        public float CurrentHealth;
        public float MaxHealth;
        public float ActionElapsedTime;
        public float HitStunRemainingSeconds;
        public float KnockbackRemainingSeconds;
        public float KnockdownRemainingSeconds;
        public float GetupRemainingSeconds;
        public float InvincibilityRemainingSeconds;
        public float SubstitutionCooldownRemainingSeconds;
        public float AirborneReactionDamage;
        public int AirborneBounceCharges;
        public int AttackIndex;
        public int AttackInstanceId;
        public int ReactionInstanceId;

        public static BattleCharacterSnapshot FromState(BattleState state)
        {
            return new BattleCharacterSnapshot
            {
                Id = state.Id,
                PositionX = state.PositionX,
                PositionY = state.PositionY,
                PositionZ = state.PositionZ,
                VelocityX = state.VelocityX,
                VelocityY = state.VelocityY,
                VelocityZ = state.VelocityZ,
                FacingDirection = state.FacingDirection,
                ActionState = state.ActionState,
                BodyState = state.BodyState,
                ReactionState = state.ReactionState,
                LifeState = state.LifeState,
                AirborneHurtPhase = state.CurrentAirborneHurtPhase,
                CurrentHealth = state.CurrentHealth,
                MaxHealth = state.MaxHealth,
                ActionElapsedTime = state.ActionElapsedTime,
                HitStunRemainingSeconds = state.HitStunRemainingSeconds,
                KnockbackRemainingSeconds = state.KnockbackRemainingSeconds,
                KnockdownRemainingSeconds = state.KnockdownRemainingSeconds,
                GetupRemainingSeconds = state.GetupRemainingSeconds,
                InvincibilityRemainingSeconds = state.InvincibilityRemainingSeconds,
                SubstitutionCooldownRemainingSeconds =
                    state.SubstitutionCooldownRemainingSeconds,
                AirborneReactionDamage = state.AirborneReactionDamage,
                AirborneBounceCharges = state.AirborneBounceCharges,
                AttackIndex = state.AttackIndex,
                AttackInstanceId = state.AttackInstanceId,
                ReactionInstanceId = state.ReactionInstanceId
            };
        }
    }

    /// <summary>
    /// 服务器一个 Tick 结束后的完整战斗状态。
    /// BattleHitEvent 不属于这个快照，它是服务器内部结算产物。
    /// </summary>
    public struct BattleStateSnapshot
    {
        public int SimulationTick;
        public BattleNetworkPhase Phase;
        public int StartTick;
        public BattleOutcome Outcome;
        public BattleCharacterSnapshot Player;
        public BattleCharacterSnapshot Opponent;

        public static BattleStateSnapshot FromResult(
            int simulationTick,
            BattleNetworkPhase phase,
            int startTick,
            BattleTickResult result,
            BattleState player,
            BattleState opponent)
        {
            return new BattleStateSnapshot
            {
                SimulationTick = simulationTick,
                Phase = phase,
                StartTick = startTick,
                Outcome = result.Outcome,
                Player = BattleCharacterSnapshot.FromState(player),
                Opponent = BattleCharacterSnapshot.FromState(opponent)
            };
        }

        public static BattleStateSnapshot CreateInitial(
            int simulationTick,
            BattleNetworkPhase phase,
            BattleState player,
            BattleState opponent)
        {
            return new BattleStateSnapshot
            {
                SimulationTick = simulationTick,
                Phase = phase,
                StartTick = 0,
                Outcome = BattleOutcome.Ongoing,
                Player = BattleCharacterSnapshot.FromState(player),
                Opponent = BattleCharacterSnapshot.FromState(opponent)
            };
        }
    }
}
