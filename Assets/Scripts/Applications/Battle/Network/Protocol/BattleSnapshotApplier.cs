using Business.Battle;

namespace Applications.Battle.Network.Protocol
{
    /// <summary>
    /// 将服务器快照写入客户端表现代理状态。
    /// 该类只做数据转换，不执行任何战斗规则。
    /// </summary>
    public sealed class BattleSnapshotApplier
    {
        public void Apply(BattleCharacterSnapshot snapshot, BattleState state)
        {
            state.Id = snapshot.Id;

            state.PositionX = snapshot.PositionX;
            state.PositionY = snapshot.PositionY;
            state.PositionZ = snapshot.PositionZ;
            state.VelocityX = snapshot.VelocityX;
            state.VelocityY = snapshot.VelocityY;
            state.VelocityZ = snapshot.VelocityZ;

            state.FacingDirection = snapshot.FacingDirection;
            state.ActionState = snapshot.ActionState;
            state.BodyState = snapshot.BodyState;
            state.ReactionState = snapshot.ReactionState;
            state.LifeState = snapshot.LifeState;
            state.CurrentAirborneHurtPhase = snapshot.AirborneHurtPhase;

            state.CurrentHealth = snapshot.CurrentHealth;
            state.MaxHealth = snapshot.MaxHealth;
            state.ActionElapsedTime = snapshot.ActionElapsedTime;
            state.HitStunRemainingSeconds = snapshot.HitStunRemainingSeconds;
            state.KnockbackRemainingSeconds = snapshot.KnockbackRemainingSeconds;
            state.KnockdownRemainingSeconds = snapshot.KnockdownRemainingSeconds;
            state.GetupRemainingSeconds = snapshot.GetupRemainingSeconds;
            state.InvincibilityRemainingSeconds =
                snapshot.InvincibilityRemainingSeconds;
            state.SubstitutionCooldownRemainingSeconds =
                snapshot.SubstitutionCooldownRemainingSeconds;

            state.AirborneReactionDamage = snapshot.AirborneReactionDamage;
            state.AirborneBounceCharges = snapshot.AirborneBounceCharges;
            state.AttackIndex = snapshot.AttackIndex;
            state.AttackInstanceId = snapshot.AttackInstanceId;
            state.ReactionInstanceId = snapshot.ReactionInstanceId;
        }
    }
}
