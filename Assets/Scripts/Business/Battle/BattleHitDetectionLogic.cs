using System;

namespace Business.Battle
{
    public readonly struct BattleBox
    {
        public readonly float CenterX;
        public readonly float CenterY;
        public readonly float CenterZ;
        public readonly float HalfExtentX;
        public readonly float HalfExtentY;
        public readonly float HalfExtentZ;

        public BattleBox(
            float centerX,
            float centerY,
            float centerZ,
            float halfExtentX,
            float halfExtentY,
            float halfExtentZ)
        {
            CenterX = centerX;
            CenterY = centerY;
            CenterZ = centerZ;
            HalfExtentX = halfExtentX;
            HalfExtentY = halfExtentY;
            HalfExtentZ = halfExtentZ;
        }

        public bool Overlaps(BattleBox other)
        {
            return Math.Abs(CenterX - other.CenterX)
                       <= HalfExtentX + other.HalfExtentX
                && Math.Abs(CenterY - other.CenterY)
                       <= HalfExtentY + other.HalfExtentY
                && Math.Abs(CenterZ - other.CenterZ)
                       <= HalfExtentZ + other.HalfExtentZ;
        }
    }

    public readonly struct ActiveAttackHitBox
    {
        public readonly int AttackerId;
        public readonly int AttackInstanceId;
        public readonly int AttackIndex;
        public readonly int HitWindowIndex;
        public readonly int AttackerFacingDirection;
        public readonly HitReactionDefinition GroundReaction;
        public readonly HitReactionDefinition AirborneReaction;
        public readonly HitReactionDefinition KnockdownReaction;
        public readonly bool IsSweepAttack;
        public readonly float Damage;
        public readonly BattleBox WorldBox;

        public ActiveAttackHitBox(
            int attackerId,
            int attackInstanceId,
            int attackIndex,
            int hitWindowIndex,
            int attackerFacingDirection,
            HitReactionDefinition groundReaction,
            HitReactionDefinition airborneReaction,
            float damage,
            BattleBox worldBox,
            HitReactionDefinition knockdownReaction = null,
            bool isSweepAttack = false)
        {
            AttackerId = attackerId;
            AttackInstanceId = attackInstanceId;
            AttackIndex = attackIndex;
            HitWindowIndex = hitWindowIndex;
            AttackerFacingDirection = attackerFacingDirection;
            GroundReaction = groundReaction;
            AirborneReaction = airborneReaction;
            KnockdownReaction = knockdownReaction;
            IsSweepAttack = isSweepAttack;
            Damage = damage;
            WorldBox = worldBox;
        }
    }

    public readonly struct BattleHitEvent
    {
        public readonly int AttackerId;
        public readonly int TargetId;
        public readonly int AttackInstanceId;
        public readonly int AttackIndex;
        public readonly int HitWindowIndex;
        public readonly int KnockbackDirectionX;
        public readonly float Damage;
        public readonly float HitStunSeconds;
        public readonly float LaunchVelocityY;
        public readonly float KnockbackDistanceX;
        public readonly float KnockbackDistanceZ;
        public readonly float KnockbackDurationSeconds;
        public readonly bool IsSweepAttack;

        public BattleHitEvent(
            int attackerId,
            int targetId,
            int attackInstanceId,
            int attackIndex,
            int hitWindowIndex,
            int knockbackDirectionX,
            float damage,
            float hitStunSeconds,
            float launchVelocityY,
            float knockbackDistanceX,
            float knockbackDistanceZ,
            float knockbackDurationSeconds,
            bool isSweepAttack = false)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            AttackInstanceId = attackInstanceId;
            AttackIndex = attackIndex;
            HitWindowIndex = hitWindowIndex;
            KnockbackDirectionX = knockbackDirectionX;
            Damage = damage;
            HitStunSeconds = hitStunSeconds;
            LaunchVelocityY = launchVelocityY;
            KnockbackDistanceX = knockbackDistanceX;
            KnockbackDistanceZ = knockbackDistanceZ;
            KnockbackDurationSeconds = knockbackDurationSeconds;
            IsSweepAttack = isSweepAttack;
        }
    }

    public readonly struct BattleHitKey : IEquatable<BattleHitKey>
    {
        private readonly int _attackerId;
        private readonly int _targetId;
        private readonly int _attackInstanceId;
        private readonly int _hitWindowIndex;

        public BattleHitKey(BattleHitEvent hitEvent)
        {
            _attackerId = hitEvent.AttackerId;
            _targetId = hitEvent.TargetId;
            _attackInstanceId = hitEvent.AttackInstanceId;
            _hitWindowIndex = hitEvent.HitWindowIndex;
        }

        public bool Equals(BattleHitKey other)
        {
            return _attackerId == other._attackerId
                && _targetId == other._targetId
                && _attackInstanceId == other._attackInstanceId
                && _hitWindowIndex == other._hitWindowIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is BattleHitKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + _attackerId;
                hash = hash * 31 + _targetId;
                hash = hash * 31 + _attackInstanceId;
                hash = hash * 31 + _hitWindowIndex;
                return hash;
            }
        }
    }

    /// <summary>
    /// 纯业务层攻击框检测，不依赖 Unity Physics。
    /// </summary>
    public static class BattleHitDetectionLogic
    {
        public static BattleBox CreateWorldBox(
            IBattleStateView state,
            BattleBoxDefinition localBox)
        {
            float facing = state.FacingDirection < 0 ? -1f : 1f;

            return new BattleBox(
                state.PositionX + localBox.OffsetX * facing,
                state.PositionY + localBox.OffsetY,
                state.PositionZ + localBox.OffsetZ,
                localBox.HalfExtentX,
                localBox.HalfExtentY,
                localBox.HalfExtentZ);
        }

        public static bool TryDetectHit(
            ActiveAttackHitBox attackBox,
            BattleState targetState,
            CharacterDefinition targetDefinition,
            out BattleHitEvent hitEvent)
        {
            hitEvent = default;

            if (targetState == null
                || targetDefinition == null
                || targetDefinition.HurtBox == null)
            {
                return false;
            }

            // 无敌和起身期间不产生有效命中，避免表现层误播命中特效。
            if (targetState.LifeState == CharacterLifeState.Dead
                || targetState.ReactionState == CharacterReactionState.Getup
                || targetState.InvincibilityRemainingSeconds > 0f)
            {
                return false;
            }

            BattleBox targetHurtBox = CreateWorldBox(targetState, targetDefinition.HurtBox);

            if (!attackBox.WorldBox.Overlaps(targetHurtBox))
            {
                return false;
            }

            // 命中时读取目标的空间状态，生成本次命中实际使用的受击结果。
            HitReactionDefinition reaction;

            if (targetState.ReactionState == CharacterReactionState.Knockdown
                && attackBox.IsSweepAttack)
            {
                reaction = attackBox.KnockdownReaction;
            }
            else
            {
                reaction = targetState.BodyState == CharacterBodyState.Airborne
                    ? attackBox.AirborneReaction
                    : attackBox.GroundReaction;
            }

            if (reaction == null)
            {
                return false;
            }

            hitEvent = new BattleHitEvent(
                attackBox.AttackerId,
                targetState.Id,
                attackBox.AttackInstanceId,
                attackBox.AttackIndex,
                attackBox.HitWindowIndex,
                attackBox.AttackerFacingDirection,
                attackBox.Damage,
                reaction.HitStunSeconds,
                reaction.LaunchVelocityY,
                reaction.KnockbackDistanceX,
                reaction.KnockbackDistanceZ,
                reaction.KnockbackDurationSeconds,
                attackBox.IsSweepAttack);

            return true;
        }
    }
}
