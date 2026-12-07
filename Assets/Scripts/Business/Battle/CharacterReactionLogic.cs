using System;

namespace Business.Battle
{
    internal enum CharacterReactionTickResult
    {
        None,
        Landed,
        KnockdownExpired,
        GetupExpired,
        HurtFinished
    }

    internal enum CharacterReactionHitResult
    {
        Ignored,
        GroundedHurt,
        AirborneHurt,
        Knockdown
    }

    internal enum CharacterReactionTickMode
    {
        LegacyStandalone,
        Hfsm
    }

    /// <summary>
    /// 单个角色的受击反应逻辑。
    /// 这里处理地面受击、基础击飞、空中受击表现阶段、倒地和起身。
    /// </summary>
    public sealed class CharacterReactionLogic
    {
        // 死亡仍由后续阶段接入；倒地、起身和起身无敌在这里闭环。
        // 避免多个 Tick 累加后的浮点误差阻止计时器正常结束。
        private const float TimerEpsilonSeconds = 0.00001f;

        private readonly BattleState _targetState;
        private readonly float _xMin;
        private readonly float _xMax;
        private readonly float _zMin;
        private readonly float _zMax;
        private readonly float _gravity;
        private readonly AirborneHurtPhaseTimingDefinition _airborneHurtPhaseTiming;
        private readonly AirborneReactionRuleDefinition _airborneReactionRules;
        private readonly CharacterRecoveryRuleDefinition _recoveryRules;
        private readonly CharacterLifeLogic _lifeLogic;

        private float _knockbackVelocityX;
        private float _knockbackVelocityZ;
        private bool _deferReactionStateResolution;

        public CharacterReactionLogic(
            BattleState targetState,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            float gravity,
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming = null,
            AirborneReactionRuleDefinition airborneReactionRules = null,
            CharacterRecoveryRuleDefinition recoveryRules = null)
        {
            if (float.IsNaN(gravity) || float.IsInfinity(gravity) || gravity >= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(gravity), "战斗重力必须是有限的负数。");
            }

            _targetState = targetState;
            _xMin = xMin;
            _xMax = xMax;
            _zMin = zMin;
            _zMax = zMax;
            _gravity = gravity;
            _airborneHurtPhaseTiming = airborneHurtPhaseTiming
                ?? new AirborneHurtPhaseTimingDefinition();
            _airborneReactionRules = airborneReactionRules
                ?? new AirborneReactionRuleDefinition();
            _recoveryRules = recoveryRules
                ?? new CharacterRecoveryRuleDefinition();
            _lifeLogic = new CharacterLifeLogic(targetState);
        }

        public bool IsActive =>
            _targetState.ReactionState != CharacterReactionState.None;

        public bool CanReceiveHit =>
            _targetState.LifeState == CharacterLifeState.Alive
            && _targetState.ReactionState != CharacterReactionState.Getup
            && _targetState.InvincibilityRemainingSeconds <= TimerEpsilonSeconds;

        /// <summary>
        /// 替身成功后清理当前受击反应，避免旧的击退和空中计时残留。
        /// </summary>
        public void CancelForSubstitution()
        {
            ClearAirborneReaction();
            _targetState.ReactionState = CharacterReactionState.None;
            _targetState.BodyState = CharacterBodyState.Grounded;
            _targetState.PositionY = 0f;
            _targetState.HitStunRemainingSeconds = 0f;
            _targetState.KnockbackRemainingSeconds = 0f;
            _targetState.KnockdownRemainingSeconds = 0f;
            _targetState.GetupRemainingSeconds = 0f;
            _targetState.VelocityX = 0f;
            _targetState.VelocityY = 0f;
            _targetState.VelocityZ = 0f;
            _knockbackVelocityX = 0f;
            _knockbackVelocityZ = 0f;
            SetAirborneHurtPhase(AirborneHurtPhase.None);
        }

        /// <summary>
        /// 应用一次已确认的命中，并创建新的受击实例。
        /// </summary>
        public void ApplyHit(BattleHitEvent hitEvent)
        {
            ApplyHitInternal(hitEvent, resolveReactionState: true);
        }

        internal CharacterReactionHitResult ApplyHitForHfsm(
            BattleHitEvent hitEvent)
        {
            return ApplyHitInternal(hitEvent, resolveReactionState: false);
        }

        internal void EnterHitReactionForHfsm(
            CharacterReactionHitResult hitResult)
        {
            switch (hitResult)
            {
                case CharacterReactionHitResult.GroundedHurt:
                case CharacterReactionHitResult.AirborneHurt:
                    _targetState.ReactionState = CharacterReactionState.Hurt;
                    break;
                case CharacterReactionHitResult.Knockdown:
                    EnterKnockdown();
                    break;
            }
        }

        private CharacterReactionHitResult ApplyHitInternal(
            BattleHitEvent hitEvent,
            bool resolveReactionState)
        {
            if (!CanReceiveHit)
            {
                return CharacterReactionHitResult.Ignored;
            }

            _deferReactionStateResolution = !resolveReactionState;

            bool wasAirborne =
                _targetState.BodyState == CharacterBodyState.Airborne;

            _lifeLogic.ApplyDamage(hitEvent.Damage);

            if (_targetState.LifeState == CharacterLifeState.Dead
                && _targetState.ReactionState == CharacterReactionState.Knockdown)
            {
                // 倒地状态被致死时保持地面死亡表现，不再进入新的击飞或弹地流程。
                EnterKnockdown();
                _deferReactionStateResolution = false;
                return CharacterReactionHitResult.Knockdown;
            }

            // 倒地目标被普通攻击命中时只扣血；扫地攻击继续走击飞流程。
            if (_targetState.ReactionState == CharacterReactionState.Knockdown
                && !hitEvent.IsSweepAttack)
            {
                _deferReactionStateResolution = false;
                return CharacterReactionHitResult.Ignored;
            }

            if (_targetState.ReactionState == CharacterReactionState.Knockdown)
            {
                _targetState.KnockdownRemainingSeconds = 0f;
            }
            //这是在？
            _targetState.HitStunRemainingSeconds = Math.Max(_targetState.HitStunRemainingSeconds, hitEvent.HitStunSeconds);

            float duration = Math.Max(0f, hitEvent.KnockbackDurationSeconds);
            _targetState.KnockbackRemainingSeconds = duration;

            if (duration > 0f)
            {
                int direction = hitEvent.KnockbackDirectionX < 0 ? -1 : 1;
                _knockbackVelocityX =
                    direction * hitEvent.KnockbackDistanceX / duration;
                _knockbackVelocityZ =
                    hitEvent.KnockbackDistanceZ / duration;
            }
            else
            {
                _knockbackVelocityX = 0f;
                _knockbackVelocityZ = 0f;
            }

            float launchVelocityY = float.IsNaN(hitEvent.LaunchVelocityY)
                || float.IsInfinity(hitEvent.LaunchVelocityY)
                ? 0f
                : hitEvent.LaunchVelocityY;

            CharacterReactionHitResult result;

            // 受击会取消当前主动动作，具体受击表现由 ReactionState 决定。
            _targetState.ActionState = CharacterActionState.Idle;

            if (wasAirborne)
            {
                // 击飞只设置初速度，实际高度由后续 Tick 的重力积分推进。
                if (!_deferReactionStateResolution)
                {
                    _targetState.ReactionState = CharacterReactionState.Hurt;
                }
                _targetState.BodyState = CharacterBodyState.Airborne;
                _targetState.VelocityY = launchVelocityY;
                RegisterAirborneHit(hitEvent.Damage);
                SetAirborneHurtPhase(AirborneHurtPhase.Jifei1);
                result = CharacterReactionHitResult.AirborneHurt;
            }
            else if (launchVelocityY > 0f)
            {
                // 地面目标只有获得向上的速度时才进入空中状态。
                if (!_deferReactionStateResolution)
                {
                    _targetState.ReactionState = CharacterReactionState.Hurt;
                }
                _targetState.BodyState = CharacterBodyState.Airborne;
                _targetState.VelocityY = launchVelocityY;
                StartAirborneReaction(hitEvent.Damage);
                SetAirborneHurtPhase(AirborneHurtPhase.Jifei0);
                result = CharacterReactionHitResult.AirborneHurt;
            }
            else
            {
                //这个else表示？
                if (!_deferReactionStateResolution)
                {
                    _targetState.ReactionState = CharacterReactionState.Hurt;
                }
                _targetState.BodyState = CharacterBodyState.Grounded;
                _targetState.VelocityY = 0f;
                _targetState.PositionY = 0f;
                ClearAirborneReaction();
                SetAirborneHurtPhase(AirborneHurtPhase.None);

                if (_targetState.LifeState == CharacterLifeState.Dead)
                {
                    // 地面死亡沿用倒地表现，避免进入受击结束后重新站立。
                    EnterKnockdown();
                }

                result = _targetState.LifeState == CharacterLifeState.Dead
                    ? CharacterReactionHitResult.Knockdown
                    : CharacterReactionHitResult.GroundedHurt;
            }

            _targetState.AttackIndex = -1;
            _targetState.ActionElapsedTime = 0f;
            _targetState.VelocityX = 0f;
            _targetState.VelocityZ = 0f;
            _targetState.ReactionInstanceId++;
            _deferReactionStateResolution = false;
            return result;
        }

        /// <summary>
        /// Compatibility entry point for callers that own the whole reaction loop.
        /// The HFSM uses TickForHfsm instead and owns the resulting transitions.
        /// </summary>
        public void Tick(float deltaTime)
        {
            TickInternal(deltaTime, CharacterReactionTickMode.LegacyStandalone);
        }

        internal void TickShared(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _targetState.InvincibilityRemainingSeconds = ReduceTimer(
                _targetState.InvincibilityRemainingSeconds,
                deltaTime);
        }

        internal CharacterReactionTickResult TickForHfsm(
            float deltaTime)
        {
            return TickInternal(deltaTime, CharacterReactionTickMode.Hfsm);
        }

        internal AirborneHurtPhase AdvanceAirborneHurtPhaseForHfsm(float deltaTime)
        {
            TickAirborneHurtPhase(deltaTime);
            return _targetState.CurrentAirborneHurtPhase;
        }

        internal void ResolveLandingForHfsm()
        {
            ResolveLanding();
        }

        internal void EnterGetupForHfsm()
        {
            EnterGetup();
        }

        internal void FinishGetupForHfsm()
        {
            FinishGetup();
        }

        internal void FinishReactionForHfsm()
        {
            FinishReaction();
        }

        internal bool IsKnockdownExpiredForHfsm =>
            _targetState.LifeState == CharacterLifeState.Alive
            && _targetState.ReactionState == CharacterReactionState.Knockdown
            && _targetState.KnockdownRemainingSeconds <= 0f;

        private CharacterReactionTickResult TickInternal(
            float deltaTime,
            CharacterReactionTickMode mode)
        {
            bool advanceAirborneHurtPhase =
                mode == CharacterReactionTickMode.LegacyStandalone;
            bool resolveTransitions =
                mode == CharacterReactionTickMode.LegacyStandalone;

            if (deltaTime <= 0f)
            {
                return CharacterReactionTickResult.None;
            }

            TickShared(deltaTime);

            if (!IsActive)
            {
                return CharacterReactionTickResult.None;
            }

            float oldX = _targetState.PositionX;
            float oldY = _targetState.PositionY;
            float oldZ = _targetState.PositionZ;
            bool wasAirborne = _targetState.BodyState == CharacterBodyState.Airborne;
            bool landedThisTick = false;

            float movementTime = Math.Min(
                deltaTime,
                _targetState.KnockbackRemainingSeconds);

            if (movementTime > 0f)
            {
                _targetState.PositionX = ClampX(oldX + _knockbackVelocityX * movementTime);
                _targetState.PositionZ = ClampZ(oldZ + _knockbackVelocityZ * movementTime);
            }

            if (wasAirborne)
            {
                // VelocityY 是本 Tick 的起点速度，计算结束后写回本 Tick 的终点速度。
                float startVelocityY = _targetState.VelocityY;
                float nextVelocityY = startVelocityY + _gravity * deltaTime;
                float nextPositionY = oldY
                    + startVelocityY * deltaTime
                    + 0.5f * _gravity * deltaTime * deltaTime;

                if (nextPositionY <= 0f)
                {
                    _targetState.PositionY = 0f;
                    _targetState.BodyState = CharacterBodyState.Grounded;
                    _targetState.VelocityY = 0f;
                    landedThisTick = true;
                }
                else
                {
                    _targetState.PositionY = nextPositionY;
                    _targetState.VelocityY = nextVelocityY;
                }
            }
            else
            {
                _targetState.PositionY = 0f;
                _targetState.BodyState = CharacterBodyState.Grounded;
                _targetState.VelocityY = 0f;
            }

            _targetState.KnockbackRemainingSeconds = ReduceTimer(
                _targetState.KnockbackRemainingSeconds,
                deltaTime);
            _targetState.HitStunRemainingSeconds = ReduceTimer(
                _targetState.HitStunRemainingSeconds,
                deltaTime);
            _targetState.KnockdownRemainingSeconds = _targetState.ReactionState
                == CharacterReactionState.Knockdown
                ? ReduceTimer(_targetState.KnockdownRemainingSeconds, deltaTime)
                : 0f;
            _targetState.GetupRemainingSeconds = _targetState.ReactionState
                == CharacterReactionState.Getup
                ? ReduceTimer(_targetState.GetupRemainingSeconds, deltaTime)
                : 0f;
            _targetState.VelocityX =
                (_targetState.PositionX - oldX) / deltaTime;
            _targetState.VelocityZ =
                (_targetState.PositionZ - oldZ) / deltaTime;
            // VelocityY 已在上面的垂直积分中写入本 Tick 结束时的瞬时速度，不能再用平均速度覆盖。

            if (landedThisTick)
            {
                PrepareLanding();
            }
            else if (wasAirborne && advanceAirborneHurtPhase)
            {
                TickAirborneHurtPhase(deltaTime);
            }

            if (resolveTransitions)
            {
                if (landedThisTick)
                {
                    ResolveLanding();
                }

                ResolveExpiredRecovery();
                FinishReactionIfReady();
                return landedThisTick
                    ? CharacterReactionTickResult.Landed
                    : CharacterReactionTickResult.None;
            }

            if (landedThisTick)
            {
                return CharacterReactionTickResult.Landed;
            }

            if (IsKnockdownExpiredForHfsm)
            {
                return CharacterReactionTickResult.KnockdownExpired;
            }

            if (_targetState.ReactionState == CharacterReactionState.Getup
                && _targetState.GetupRemainingSeconds <= 0f)
            {
                return CharacterReactionTickResult.GetupExpired;
            }

            if (IsHurtFinished())
            {
                return CharacterReactionTickResult.HurtFinished;
            }

            return CharacterReactionTickResult.None;
        }

        private void PrepareLanding()
        {
            SetAirborneHurtPhase(AirborneHurtPhase.None);
            _targetState.HitStunRemainingSeconds = 0f;
        }

        private void ResolveLanding()
        {

            if (_targetState.LifeState == CharacterLifeState.Alive && CanBounce())
            {
                // 弹地消耗一次机会，并重新从 jifei0 开始播放击飞表现。
                _targetState.AirborneBounceCharges--;
                _targetState.BodyState = CharacterBodyState.Airborne;
                _targetState.ReactionState = CharacterReactionState.Hurt;
                _targetState.VelocityY = _airborneReactionRules.AirborneBounceLaunchVelocityY;
                SetAirborneHurtPhase(AirborneHurtPhase.Jifei0);
                return;
            }

            EnterKnockdown();
        }

        private void ResolveExpiredRecovery()
        {
            if (IsKnockdownExpiredForHfsm)
            {
                EnterGetup();
            }
            else if (_targetState.ReactionState == CharacterReactionState.Getup
                && _targetState.GetupRemainingSeconds <= 0f)
            {
                FinishGetup();
            }
        }

        private void FinishReactionIfReady()
        {
            if (IsHurtFinished())
            {
                FinishReaction();
            }
        }

        private bool IsHurtFinished()
        {
            return _targetState.ReactionState == CharacterReactionState.Hurt
                && _targetState.BodyState == CharacterBodyState.Grounded
                && _targetState.HitStunRemainingSeconds <= 0f
                && _targetState.KnockbackRemainingSeconds <= 0f;
        }

        private bool CanBounce()
        {
            return _targetState.AirborneBounceCharges > 0
                && _targetState.AirborneReactionDamage
                    < _airborneReactionRules.AirborneBounceDamageThreshold
                && _airborneReactionRules.AirborneBounceLaunchVelocityY > 0f;
        }

        private void EnterKnockdown()
        {
            // 倒地保持 Grounded，但不能再被当作普通站立状态处理。
            _targetState.BodyState = CharacterBodyState.Grounded;
            if (!_deferReactionStateResolution)
            {
                _targetState.ReactionState = CharacterReactionState.Knockdown;
            }
            ClearAirborneReaction();
            _targetState.PositionY = 0f;
            _targetState.VelocityY = 0f;
            _targetState.HitStunRemainingSeconds = 0f;
            _targetState.ActionState = CharacterActionState.Idle;
            _targetState.AttackIndex = -1;
            _targetState.ActionElapsedTime = 0f;
            _targetState.KnockdownRemainingSeconds =
                Math.Max(0f, _recoveryRules.KnockdownDurationSeconds);
            _targetState.GetupRemainingSeconds = 0f;
            SetAirborneHurtPhase(AirborneHurtPhase.None);
        }

        private void EnterGetup()
        {
            _targetState.ReactionState = CharacterReactionState.Getup;
            _targetState.BodyState = CharacterBodyState.Grounded;
            _targetState.PositionY = 0f;
            _targetState.VelocityX = 0f;
            _targetState.VelocityY = 0f;
            _targetState.VelocityZ = 0f;
            _targetState.ActionState = CharacterActionState.Idle;
            _targetState.AttackIndex = -1;
            _targetState.ActionElapsedTime = 0f;
            _targetState.KnockdownRemainingSeconds = 0f;
            _targetState.GetupRemainingSeconds = Math.Max(
                0f,
                _recoveryRules.GetupDurationSeconds);
            _targetState.InvincibilityRemainingSeconds = Math.Max(
                _targetState.InvincibilityRemainingSeconds,
                Math.Max(0f, _recoveryRules.GetupInvincibilityDurationSeconds));
        }

        private void StartAirborneReaction(float damage)
        {
            _targetState.AirborneReactionDamage = Math.Max(0f, damage);
            //AirborneBounceCharges设置两次？在本函数内有设置，在registerairborneHit里也有设置？
            //这是否合理？
            _targetState.AirborneBounceCharges =
                _targetState.AirborneReactionDamage
                    < _airborneReactionRules.AirborneBounceDamageThreshold
                    ? Math.Max(0, _airborneReactionRules.InitialAirborneBounceCharges)
                    : 0;
        }

        private void RegisterAirborneHit(float damage)
        {
            _targetState.AirborneReactionDamage += Math.Max(0f, damage);

            if (_targetState.AirborneReactionDamage
                >= _airborneReactionRules.AirborneBounceDamageThreshold)
            {
                _targetState.AirborneBounceCharges = 0;
                return;
            }

            _targetState.AirborneBounceCharges = Math.Max(
                _targetState.AirborneBounceCharges,
                Math.Max(0, _airborneReactionRules.AirborneHitRefreshCharges));
        }

        private void ClearAirborneReaction()
        {
            _targetState.AirborneReactionDamage = 0f;
            _targetState.AirborneBounceCharges = 0;
        }

        private void FinishReaction()
        {
            ClearAirborneReaction();
            _targetState.KnockdownRemainingSeconds = 0f;
            _targetState.GetupRemainingSeconds = 0f;
            SetAirborneHurtPhase(AirborneHurtPhase.None);
            _targetState.ActionState = CharacterActionState.Idle;
            _targetState.ReactionState = CharacterReactionState.None;
            _targetState.BodyState = CharacterBodyState.Grounded;
            _targetState.ActionElapsedTime = 0f;
            _targetState.VelocityX = 0f;
            _targetState.VelocityZ = 0f;
            _targetState.VelocityY = 0f;
            _knockbackVelocityX = 0f;
            _knockbackVelocityZ = 0f;
        }

        private void FinishGetup()
        {
            ClearAirborneReaction();
            _targetState.GetupRemainingSeconds = 0f;
            _targetState.ActionState = CharacterActionState.Idle;
            _targetState.ReactionState = CharacterReactionState.None;
            _targetState.BodyState = CharacterBodyState.Grounded;
            _targetState.PositionY = 0f;
            _targetState.ActionElapsedTime = 0f;
            _targetState.VelocityX = 0f;
            _targetState.VelocityY = 0f;
            _targetState.VelocityZ = 0f;
            _knockbackVelocityX = 0f;
            _knockbackVelocityZ = 0f;
        }

        private void SetAirborneHurtPhase(AirborneHurtPhase phase)
        {
            _targetState.CurrentAirborneHurtPhase = phase;
            _targetState.AirborneHurtPhaseElapsedSeconds = 0f;
        }

        private void TickAirborneHurtPhase(float deltaTime)
        {
            AirborneHurtPhaseProgressionLogic.Advance(
                _targetState,
                _airborneHurtPhaseTiming,
                deltaTime);
        }

        private static float ReduceTimer(float remainingSeconds, float deltaTime)
        {
            float reducedSeconds = Math.Max(0f, remainingSeconds - deltaTime);
            return reducedSeconds <= TimerEpsilonSeconds ? 0f : reducedSeconds;
        }

        private float ClampX(float value)
        {
            return Math.Clamp(value, _xMin, _xMax);
        }

        private float ClampZ(float value)
        {
            return Math.Clamp(value, _zMin, _zMax);
        }
    }

    /// <summary>
    /// Advances the deterministic airborne hurt phase.
    /// The caller owns when this progression is allowed to run.
    /// </summary>
    internal static class AirborneHurtPhaseProgressionLogic
    {
        private const float TimerEpsilonSeconds = 0.00001f;

        public static void Advance(
            BattleState state,
            AirborneHurtPhaseTimingDefinition timing,
            float deltaTime)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (timing == null)
            {
                throw new ArgumentNullException(nameof(timing));
            }

            float remainingTime = deltaTime;

            while (remainingTime > TimerEpsilonSeconds
                && state.CurrentAirborneHurtPhase != AirborneHurtPhase.None
                && state.CurrentAirborneHurtPhase != AirborneHurtPhase.Jifei3)
            {
                float phaseDuration = GetPhaseDuration(
                    timing,
                    state.CurrentAirborneHurtPhase);

                if (phaseDuration <= TimerEpsilonSeconds)
                {
                    MoveToNextPhase(state);
                    continue;
                }

                float phaseRemainingTime = phaseDuration
                    - state.AirborneHurtPhaseElapsedSeconds;

                if (phaseRemainingTime <= TimerEpsilonSeconds)
                {
                    MoveToNextPhase(state);
                    continue;
                }

                float consumedTime = Math.Min(remainingTime, phaseRemainingTime);
                state.AirborneHurtPhaseElapsedSeconds += consumedTime;
                remainingTime -= consumedTime;

                if (phaseRemainingTime - consumedTime <= TimerEpsilonSeconds)
                {
                    MoveToNextPhase(state);
                }
            }
        }

        private static float GetPhaseDuration(
            AirborneHurtPhaseTimingDefinition timing,
            AirborneHurtPhase phase)
        {
            switch (phase)
            {
                case AirborneHurtPhase.Jifei0:
                    return timing.Jifei0DurationSeconds;
                case AirborneHurtPhase.Jifei1:
                    return timing.Jifei1DurationSeconds;
                case AirborneHurtPhase.Jifei2:
                    return timing.Jifei2DurationSeconds;
                default:
                    return 0f;
            }
        }

        private static void MoveToNextPhase(BattleState state)
        {
            switch (state.CurrentAirborneHurtPhase)
            {
                case AirborneHurtPhase.Jifei0:
                    SetPhase(state, AirborneHurtPhase.Jifei1);
                    break;
                case AirborneHurtPhase.Jifei1:
                    SetPhase(state, AirborneHurtPhase.Jifei2);
                    break;
                case AirborneHurtPhase.Jifei2:
                    SetPhase(state, AirborneHurtPhase.Jifei3);
                    break;
            }
        }

        private static void SetPhase(
            BattleState state,
            AirborneHurtPhase phase)
        {
            state.CurrentAirborneHurtPhase = phase;
            state.AirborneHurtPhaseElapsedSeconds = 0f;
        }
    }
}
