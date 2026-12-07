using Business.Battle;
using Applications.Battle.Network.Protocol;

namespace Presentation.BattlePresentation.Network
{
    /// <summary>
    /// 将服务器快照转换为表现层可读取的 BattleState。
    /// 这里只做数据映射，不执行任何战斗计算。
    /// </summary>
    public static class BattleSnapshotStateAdapter
    {
        public static BattleState CreateState(BattleCharacterSnapshot snapshot)
        {
            BattleState state = new BattleState();
            Apply(state, snapshot);
            return state;
        }

        public static void Apply(
            BattleState state,
            BattleCharacterSnapshot snapshot)
        {
            if (state == null)
            {
                return;
            }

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
            state.InvincibilityRemainingSeconds = snapshot.InvincibilityRemainingSeconds;
            state.SubstitutionCooldownRemainingSeconds =
                snapshot.SubstitutionCooldownRemainingSeconds;

            state.AirborneReactionDamage = snapshot.AirborneReactionDamage;
            state.AirborneBounceCharges = snapshot.AirborneBounceCharges;

            state.AttackIndex = snapshot.AttackIndex;
            state.AttackInstanceId = snapshot.AttackInstanceId;
            state.ReactionInstanceId = snapshot.ReactionInstanceId;

            // 输入意图不属于服务器快照，表现层不使用本地输入推导这些字段。
            state.MoveIntentX = 0f;
            state.MoveIntentZ = 0f;
            state.IsMoveRequested = false;
        }
    }
}
