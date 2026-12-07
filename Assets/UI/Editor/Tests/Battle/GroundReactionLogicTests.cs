using System;
using NUnit.Framework;
using Applications.Battle;
using Business.Battle;

namespace Tnaruto.Tests.Battle
{
    [TestFixture]
    public sealed class GroundReactionLogicTests
    {
        private BattleState _state;
        private CharacterReactionLogic _reactionLogic;

        [SetUp]
        public void SetUp()
        {
            _state = new BattleState
            {
                Id = 2,
                PositionX = 0f,
                PositionY = 0f,
                PositionZ = 0f,
                MaxHealth = 100f,
                CurrentHealth = 100f,
                ActionState = CharacterActionState.Idle
            };

            _reactionLogic = new CharacterReactionLogic(
                _state,
                -100f,
                100f,
                -100f,
                100f,
                -10f);
        }

        [Test]
        public void CharacterLifeLogic_LethalDamageMarksCharacterDead()
        {
            CharacterLifeLogic lifeLogic = new CharacterLifeLogic(_state);

            bool applied = lifeLogic.ApplyDamage(150f);

            Assert.That(applied, Is.True);
            Assert.That(_state.CurrentHealth, Is.EqualTo(0f));
            Assert.That(_state.LifeState, Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(lifeLogic.IsAlive, Is.False);
        }

        [Test]
        public void TryDetectHit_UsesReactionByTargetBodyState()
        {
            HitReactionDefinition groundReaction = CreateReaction(
                hitStunSeconds: 0.2f,
                launchVelocityY: 0f,
                knockbackDistanceX: 1f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.1f);

            HitReactionDefinition airborneReaction = CreateReaction(
                hitStunSeconds: 0.8f,
                launchVelocityY: 12f,
                knockbackDistanceX: 4f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.4f);

            CharacterDefinition targetDefinition = new CharacterDefinition
            {
                HurtBox = CreateTestBox()
            };

            BattleState groundedTarget = new BattleState
            {
                Id = 2,
                PositionY = 0f,
                BodyState = CharacterBodyState.Grounded
            };

            bool groundedHit = BattleHitDetectionLogic.TryDetectHit(
                CreateActiveAttackHitBox(groundReaction, airborneReaction, 0f),
                groundedTarget,
                targetDefinition,
                out BattleHitEvent groundedEvent);

            Assert.That(groundedHit, Is.True);
            Assert.That(groundedEvent.HitStunSeconds, Is.EqualTo(0.2f));
            Assert.That(groundedEvent.LaunchVelocityY, Is.EqualTo(0f));
            Assert.That(groundedEvent.KnockbackDistanceX, Is.EqualTo(1f));

            BattleState airborneTarget = new BattleState
            {
                Id = 2,
                PositionY = 2f,
                BodyState = CharacterBodyState.Airborne
            };

            bool airborneHit = BattleHitDetectionLogic.TryDetectHit(
                CreateActiveAttackHitBox(groundReaction, airborneReaction, 2f),
                airborneTarget,
                targetDefinition,
                out BattleHitEvent airborneEvent);

            Assert.That(airborneHit, Is.True);
            Assert.That(airborneEvent.HitStunSeconds, Is.EqualTo(0.8f));
            Assert.That(airborneEvent.LaunchVelocityY, Is.EqualTo(12f));
            Assert.That(airborneEvent.KnockbackDistanceX, Is.EqualTo(4f));
        }

        [Test]
        public void TryDetectHit_KnockdownSweepUsesKnockdownReaction()
        {
            HitReactionDefinition groundReaction = CreateReaction(
                hitStunSeconds: 0.2f,
                launchVelocityY: 0f,
                knockbackDistanceX: 1f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.1f);
            HitReactionDefinition airborneReaction = CreateReaction(
                hitStunSeconds: 0.3f,
                launchVelocityY: 4f,
                knockbackDistanceX: 2f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f);
            HitReactionDefinition knockdownReaction = CreateReaction(
                hitStunSeconds: 0.4f,
                launchVelocityY: 13f,
                knockbackDistanceX: 6f,
                knockbackDistanceZ: 1f,
                knockbackDurationSeconds: 0.5f);

            BattleState targetState = new BattleState
            {
                Id = 2,
                BodyState = CharacterBodyState.Grounded,
                ReactionState = CharacterReactionState.Knockdown
            };

            bool hit = BattleHitDetectionLogic.TryDetectHit(
                CreateActiveAttackHitBox(
                    groundReaction,
                    airborneReaction,
                    0f,
                    isSweepAttack: true,
                    knockdownReaction: knockdownReaction),
                targetState,
                new CharacterDefinition { HurtBox = CreateTestBox() },
                out BattleHitEvent hitEvent);

            Assert.That(hit, Is.True);
            Assert.That(hitEvent.IsSweepAttack, Is.True);
            Assert.That(hitEvent.HitStunSeconds, Is.EqualTo(0.4f));
            Assert.That(hitEvent.LaunchVelocityY, Is.EqualTo(13f));
            Assert.That(hitEvent.KnockbackDistanceX, Is.EqualTo(6f));
            Assert.That(hitEvent.KnockbackDistanceZ, Is.EqualTo(1f));
        }

        [Test]
        public void TryDetectHit_KnockdownNormalAttackUsesGroundReaction()
        {
            HitReactionDefinition groundReaction = CreateReaction(
                hitStunSeconds: 0.2f,
                launchVelocityY: 0f,
                knockbackDistanceX: 1f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.1f);
            HitReactionDefinition airborneReaction = CreateReaction(
                hitStunSeconds: 0.3f,
                launchVelocityY: 4f,
                knockbackDistanceX: 2f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f);

            BattleState targetState = new BattleState
            {
                Id = 2,
                BodyState = CharacterBodyState.Grounded,
                ReactionState = CharacterReactionState.Knockdown
            };

            bool hit = BattleHitDetectionLogic.TryDetectHit(
                CreateActiveAttackHitBox(groundReaction, airborneReaction, 0f),
                targetState,
                new CharacterDefinition { HurtBox = CreateTestBox() },
                out BattleHitEvent hitEvent);

            Assert.That(hit, Is.True);
            Assert.That(hitEvent.IsSweepAttack, Is.False);
            Assert.That(hitEvent.HitStunSeconds, Is.EqualTo(0.2f));
            Assert.That(hitEvent.LaunchVelocityY, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_ReducesHealthAndEntersGroundHurt()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 25f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(_state.CurrentHealth, Is.EqualTo(75f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.HitStunRemainingSeconds, Is.EqualTo(0.5f));
            Assert.That(_state.ReactionInstanceId, Is.EqualTo(1));
        }

        [Test]
        public void ApplyHit_DoesNotAllowHealthBelowZero()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 150f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(_state.CurrentHealth, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_DeadCharacterDoesNotLoseHealthAgain()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 150f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            _reactionLogic.ApplyHit(CreateHit(
                damage: 25f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 2f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f));

            Assert.That(_state.CurrentHealth, Is.EqualTo(0f));
            Assert.That(_state.LifeState, Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Knockdown));
        }

        [Test]
        public void Tick_MovesKnockbackAcrossMultipleTicks()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 3f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.3f));

            _reactionLogic.Tick(0.1f);

            Assert.That(_state.PositionX, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(_state.VelocityX, Is.EqualTo(10f).Within(0.0001f));
            Assert.That(_state.KnockbackRemainingSeconds, Is.EqualTo(0.2f).Within(0.0001f));

            _reactionLogic.Tick(0.2f);

            Assert.That(_state.PositionX, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(_state.VelocityX, Is.EqualTo(10f).Within(0.0001f));
            Assert.That(_state.KnockbackRemainingSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void Tick_KnockbackAndHitStunUseIndependentTimers()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 3f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f));

            _reactionLogic.Tick(0.2f);

            Assert.That(_state.KnockbackRemainingSeconds, Is.EqualTo(0f));
            Assert.That(_state.HitStunRemainingSeconds, Is.EqualTo(0.3f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            _reactionLogic.Tick(0.2f);

            Assert.That(_state.PositionX, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(_state.VelocityX, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            _reactionLogic.Tick(0.1f);

            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.None));
        }

        [Test]
        public void Tick_LaunchesAndLandsUsingGravity()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.VelocityY, Is.EqualTo(10f).Within(0.0001f));

            _reactionLogic.Tick(0.5f);

            Assert.That(_state.PositionY, Is.EqualTo(3.75f).Within(0.0001f));
            // 验证 BattleState 保存的是本 Tick 结束时的瞬时速度。
            Assert.That(_state.VelocityY, Is.EqualTo(5f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            _reactionLogic.Tick(0.5f);

            Assert.That(_state.PositionY, Is.EqualTo(5f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            _reactionLogic.Tick(0.5f);

            Assert.That(_state.PositionY, Is.EqualTo(3.75f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            _reactionLogic.Tick(0.5f);

            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.VelocityY, Is.EqualTo(13f).Within(0.0001f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.Jifei0));
        }

        [Test]
        public void Tick_FirstLandingConsumesBounceAndSecondLandingEntersKnockdown()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            // 初次落地会消耗默认的一次弹地机会，并重新从 jifei0 开始。
            _reactionLogic.Tick(2f);

            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.Jifei0));
            Assert.That(_state.AirborneBounceCharges, Is.EqualTo(0));
            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.VelocityY, Is.EqualTo(13f).Within(0.0001f));

            // 第二次落地没有剩余机会，因此进入倒地而不是恢复 Idle。
            _reactionLogic.Tick(1.6f);

            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Knockdown));
            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.None));
            Assert.That(_state.KnockdownRemainingSeconds,
                Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void ApplyHit_GroundedLaunchStartsAtJifei0()
        {
            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.Jifei0));
            Assert.That(_state.AirborneHurtPhaseElapsedSeconds,
                Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_AirborneTargetRestartsAtJifei1()
        {
            _state.PositionY = 2f;
            _state.BodyState = CharacterBodyState.Airborne;
            _state.CurrentAirborneHurtPhase = AirborneHurtPhase.Jifei2;
            _state.AirborneHurtPhaseElapsedSeconds = 0.1f;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 0f));

            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.Jifei1));
            Assert.That(_state.AirborneHurtPhaseElapsedSeconds,
                Is.EqualTo(0f));
            Assert.That(_state.PositionY, Is.EqualTo(2f));
        }

        [Test]
        public void ApplyHit_AirborneTargetRefreshesBounceChargeUntilThreshold()
        {
            AirborneReactionRuleDefinition rules =
                new AirborneReactionRuleDefinition
                {
                    InitialAirborneBounceCharges = 0,
                    AirborneHitRefreshCharges = 1,
                    AirborneBounceDamageThreshold = 50f,
                    AirborneBounceLaunchVelocityY = 8f
                };
            CharacterReactionLogic reactionLogic = new CharacterReactionLogic(
                _state,
                -100f,
                100f,
                -100f,
                100f,
                -10f,
                airborneReactionRules: rules);

            _state.PositionY = 2f;
            _state.BodyState = CharacterBodyState.Airborne;
            reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(_state.AirborneReactionDamage, Is.EqualTo(10f));
            Assert.That(_state.AirborneBounceCharges, Is.EqualTo(1));

            reactionLogic.ApplyHit(CreateHit(
                damage: 40f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(_state.AirborneReactionDamage, Is.EqualTo(50f));
            Assert.That(_state.AirborneBounceCharges, Is.EqualTo(0));
        }

        [Test]
        public void ApplyHit_KnockdownOnlyReducesHealth()
        {
            _state.ReactionState = CharacterReactionState.Knockdown;
            _state.KnockdownRemainingSeconds = 0.8f;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 25f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 3f,
                knockbackDistanceZ: 1f,
                knockbackDurationSeconds: 0.2f,
                launchVelocityY: 10f));

            Assert.That(_state.CurrentHealth, Is.EqualTo(75f));
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Knockdown));
            Assert.That(_state.KnockdownRemainingSeconds,
                Is.EqualTo(0.8f));
            Assert.That(_state.VelocityY, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_KnockdownSweepStartsAirborneReaction()
        {
            _state.ReactionState = CharacterReactionState.Knockdown;
            _state.KnockdownRemainingSeconds = 0.5f;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 25f,
                hitStunSeconds: 0.4f,
                knockbackDistanceX: 6f,
                knockbackDistanceZ: 1f,
                knockbackDurationSeconds: 0.5f,
                launchVelocityY: 13f,
                isSweepAttack: true));

            Assert.That(_state.CurrentHealth, Is.EqualTo(75f));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.VelocityY, Is.EqualTo(13f));
            Assert.That(_state.CurrentAirborneHurtPhase, Is.EqualTo(AirborneHurtPhase.Jifei0));
            Assert.That(_state.KnockdownRemainingSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_LethalKnockdownSweepKeepsDeadCharacterGrounded()
        {
            _state.ReactionState = CharacterReactionState.Knockdown;
            _state.KnockdownRemainingSeconds = 0.5f;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 100f,
                hitStunSeconds: 0.4f,
                knockbackDistanceX: 6f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.5f,
                launchVelocityY: 13f,
                isSweepAttack: true));

            Assert.That(_state.LifeState, Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Knockdown));
            Assert.That(_state.BodyState,
                Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.VelocityY, Is.EqualTo(0f));
            Assert.That(_state.AirborneBounceCharges, Is.EqualTo(0));
        }

        [Test]
        public void Tick_KnockdownTransitionsToGetupAndKeepsInvincibilityAfterGetup()
        {
            CharacterRecoveryRuleDefinition recoveryRules =
                new CharacterRecoveryRuleDefinition
                {
                    KnockdownDurationSeconds = 0.5f,
                    GetupDurationSeconds = 0.24f,
                    GetupInvincibilityDurationSeconds = 1f
                };
            CharacterReactionLogic reactionLogic = new CharacterReactionLogic(
                _state,
                -100f,
                100f,
                -100f,
                100f,
                -10f,
                recoveryRules: recoveryRules);

            _state.ReactionState = CharacterReactionState.Knockdown;
            _state.KnockdownRemainingSeconds = 0.5f;

            reactionLogic.Tick(0.5f);

            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Getup));
            Assert.That(_state.GetupRemainingSeconds,
                Is.EqualTo(0.24f).Within(0.0001f));
            Assert.That(_state.InvincibilityRemainingSeconds,
                Is.EqualTo(1f).Within(0.0001f));
            Assert.That(_state.BodyState,
                Is.EqualTo(CharacterBodyState.Grounded));

            reactionLogic.Tick(0.24f);

            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.None));
            Assert.That(_state.GetupRemainingSeconds, Is.EqualTo(0f));
            Assert.That(_state.InvincibilityRemainingSeconds,
                Is.EqualTo(0.76f).Within(0.0001f));
        }

        [Test]
        public void ApplyHit_DoesNotReduceHealthDuringGetupInvincibility()
        {
            _state.ReactionState = CharacterReactionState.Getup;
            _state.GetupRemainingSeconds = 0.24f;
            _state.InvincibilityRemainingSeconds = 1f;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 25f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 3f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f));

            Assert.That(_state.CurrentHealth, Is.EqualTo(100f));
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Getup));
            Assert.That(_state.GetupRemainingSeconds,
                Is.EqualTo(0.24f).Within(0.0001f));
        }

        [Test]
        public void CharacterBattleLogic_DoesNotAcceptInputDuringGetup()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f
                    }
                }
            };
            CharacterRecoveryRuleDefinition recoveryRules =
                new CharacterRecoveryRuleDefinition
                {
                    KnockdownDurationSeconds = 0.5f,
                    GetupDurationSeconds = 0.24f,
                    GetupInvincibilityDurationSeconds = 1f
                };
            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -10f,
                recoveryRules: recoveryRules);

            _state.ReactionState = CharacterReactionState.Knockdown;
            _state.KnockdownRemainingSeconds = 0.5f;

            battleLogic.Tick(0.5f, new BattleInput { attackPressed = true });
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Getup));
            Assert.That(_state.AttackIndex, Is.EqualTo(-1));

            battleLogic.Tick(0.24f, new BattleInput { attackPressed = true });
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.None));
            Assert.That(_state.AttackIndex, Is.EqualTo(-1));

            battleLogic.Tick(0.02f, new BattleInput { attackPressed = true });
            Assert.That(_state.ActionState,
                Is.EqualTo(CharacterActionState.Attack));
        }

        [Test]
        public void Tick_AirborneHurtPhaseMovesToJifei3()
        {
            AirborneHurtPhaseTimingDefinition timing =
                new AirborneHurtPhaseTimingDefinition
                {
                    Jifei0DurationSeconds = 0.1f,
                    Jifei1DurationSeconds = 0.2f,
                    Jifei2DurationSeconds = 0.3f
                };
            CharacterReactionLogic reactionLogic = new CharacterReactionLogic(
                _state,
                -100f,
                100f,
                -100f,
                100f,
                -10f,
                timing);

            reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            reactionLogic.Tick(0.6f);

            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.Jifei3));
            Assert.That(_state.AirborneHurtPhaseElapsedSeconds,
                Is.EqualTo(0f));
        }

        [Test]
        public void Tick_LandingClearsAirborneHurtPhase()
        {
            AirborneReactionRuleDefinition rules =
                new AirborneReactionRuleDefinition
                {
                    InitialAirborneBounceCharges = 0,
                    AirborneHitRefreshCharges = 0,
                    AirborneBounceLaunchVelocityY = 8f
                };
            CharacterReactionLogic reactionLogic = new CharacterReactionLogic(
                _state,
                -100f,
                100f,
                -100f,
                100f,
                -10f,
                airborneReactionRules: rules);

            reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            reactionLogic.Tick(2f);

            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.CurrentAirborneHurtPhase,
                Is.EqualTo(AirborneHurtPhase.None));
            Assert.That(_state.AirborneHurtPhaseElapsedSeconds,
                Is.EqualTo(0f));
            Assert.That(_state.ReactionState,
                Is.EqualTo(CharacterReactionState.Knockdown));
        }

        [Test]
        public void ApplyHit_AirborneTargetKeepsPositionWhenLaunchVelocityIsZero()
        {
            _state.PositionY = 2f;
            _state.BodyState = CharacterBodyState.Airborne;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 0f));

            Assert.That(_state.PositionY, Is.EqualTo(2f));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.VelocityY, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyHit_AirborneTargetAcceptsNegativeVerticalVelocity()
        {
            _state.PositionY = 2f;
            _state.BodyState = CharacterBodyState.Airborne;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: -8f));

            Assert.That(_state.PositionY, Is.EqualTo(2f));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.VelocityY, Is.EqualTo(-8f));

            _reactionLogic.Tick(0.1f);

            Assert.That(_state.PositionY, Is.EqualTo(1.15f).Within(0.0001f));
            Assert.That(_state.VelocityY, Is.EqualTo(-9f).Within(0.0001f));
        }

        [Test]
        public void CharacterBattleLogic_DoesNotAcceptInputDuringGroundHurt()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            battleLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            battleLogic.Tick(
                0.1f,
                new BattleInput
                {
                    moveDirX = 1f,
                    moveDirZ = 0f,
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.AttackIndex, Is.EqualTo(-1));
            Assert.That(_state.IsMoveRequested, Is.False);
        }

        [Test]
        public void CharacterBattleLogic_DeadCharacterDoesNotMoveOrAttack()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f,
                        HitWindows = new[]
                        {
                            new HitWindowDefinition
                            {
                                StartSeconds = 0f,
                                EndSeconds = 1f,
                                HitBox = CreateTestBox()
                            }
                        }
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            _state.LifeState = CharacterLifeState.Dead;
            battleLogic.Tick(0.1f, new BattleInput
            {
                moveDirX = 1f,
                attackPressed = true,
                attackDirectionX = 1f
            });

            bool hasAttackHitBox = battleLogic.TryGetActiveAttackHitBox(0, out _);

            Assert.That(hasAttackHitBox, Is.False);
            Assert.That(_state.PositionX, Is.EqualTo(0f));
            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.IsMoveRequested, Is.False);
        }

        [Test]
        public void Tick_DeadAirborneCharacterLandsWithoutBounceOrGetup()
        {
            _state.PositionY = 2f;
            _state.BodyState = CharacterBodyState.Airborne;

            _reactionLogic.ApplyHit(CreateHit(
                damage: 150f,
                hitStunSeconds: 0.5f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 0f));

            Assert.That(_state.LifeState, Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.PositionY, Is.EqualTo(2f));

            _reactionLogic.Tick(1f);

            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Knockdown));
            Assert.That(_state.AirborneBounceCharges, Is.EqualTo(0));

            _reactionLogic.Tick(1f);

            Assert.That(_state.LifeState, Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Knockdown));
        }

        [Test]
        public void CharacterBattleLogic_DoesNotAcceptInputDuringAirborne()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            battleLogic.ApplyHit(CreateHit(
                damage: 10f,
                hitStunSeconds: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f,
                launchVelocityY: 10f));

            battleLogic.Tick(
                0.1f,
                new BattleInput
                {
                    moveDirX = 1f,
                    moveDirZ = 0f,
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(_state.AttackIndex, Is.EqualTo(-1));
            Assert.That(_state.IsMoveRequested, Is.False);
            Assert.That(_state.PositionX, Is.EqualTo(0f));
        }

        [Test]
        public void CharacterBattleLogic_AttackMotionUpdatesVelocity()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f,
                        MotionKeys = new[]
                        {
                            new AttackMotionKey
                            {
                                TimeSeconds = 0f,
                                OffsetX = 0f
                            },
                            new AttackMotionKey
                            {
                                TimeSeconds = 1f,
                                OffsetX = 2f
                            }
                        }
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            battleLogic.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            battleLogic.Tick(0.5f, default(BattleInput));

            Assert.That(_state.PositionX, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(_state.VelocityX, Is.EqualTo(2f).Within(0.0001f));
        }

        [Test]
        public void CharacterBattleLogic_MovementCancelWindowInterruptsAttack()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f,
                        MovementCancelWindowStartSeconds = 0.5f,
                        MovementCancelWindowEndSeconds = 1f
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            battleLogic.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            battleLogic.Tick(0.48f, default(BattleInput));

            Assert.That(_state.ActionState,
                Is.EqualTo(CharacterActionState.Attack));

            battleLogic.Tick(
                0.02f,
                new BattleInput
                {
                    moveDirX = 1f
                });

            Assert.That(_state.ActionState,
                Is.EqualTo(CharacterActionState.Attack));

            battleLogic.Tick(
                0.02f,
                new BattleInput
                {
                    moveDirX = 1f
                });

            Assert.That(_state.AttackIndex, Is.EqualTo(-1));
            Assert.That(_state.ActionState,
                Is.EqualTo(CharacterActionState.Run));
            Assert.That(_state.PositionX, Is.EqualTo(0.1f).Within(0.0001f));
        }

        [Test]
        public void CharacterBattleLogic_AttackMotionUpdatesBodyState()
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                Attacks = new[]
                {
                    new AttackDefinition
                    {
                        DurationSeconds = 1f,
                        MotionKeys = new[]
                        {
                            new AttackMotionKey
                            {
                                TimeSeconds = 0f,
                                OffsetY = 0f
                            },
                            new AttackMotionKey
                            {
                                TimeSeconds = 1f,
                                OffsetY = 2f
                            }
                        }
                    }
                }
            };

            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: _state,
                characterDefinition: definition,
                gravity: -30f);

            battleLogic.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            battleLogic.Tick(0.5f, default(BattleInput));

            Assert.That(_state.ActionState, Is.EqualTo(CharacterActionState.Attack));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Airborne));
            Assert.That(_state.PositionY, Is.EqualTo(1f).Within(0.0001f));
        }

        // 通过公开的 BattleSession.Tick 验证攻击、命中检测、命中应用和结果返回的完整链路。
        [Test]
        public void BattleSession_TickAppliesHitAndReturnsResult()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(result.HasHits, Is.True);
            Assert.That(result.HitEvents.Length, Is.EqualTo(1));
            Assert.That(result.HitEvents[0].AttackerId, Is.EqualTo(session.PlayerState.Id));
            Assert.That(result.HitEvents[0].TargetId, Is.EqualTo(session.OpponentState.Id));
            Assert.That(result.HitEvents[0].Damage, Is.EqualTo(10f));

            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(90f));
            Assert.That(session.OpponentState.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(session.OpponentState.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(session.PlayerState.ActionState, Is.EqualTo(CharacterActionState.Attack));
            Assert.That(result.Outcome, Is.EqualTo(BattleOutcome.Ongoing));
            Assert.That(result.IsOutcomeDecided, Is.False);
            Assert.That(result.Phase,
                Is.EqualTo(BattleSessionPhase.Running));
            Assert.That(result.IsBattleOver, Is.False);
        }

        [Test]
        public void BattleSession_LethalHitReturnsPlayerWin()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true, damage: 100f),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(session.OpponentState.LifeState,
                Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(result.Outcome, Is.EqualTo(BattleOutcome.PlayerWin));
            Assert.That(result.IsOutcomeDecided, Is.True);
            Assert.That(result.IsSimulationComplete, Is.False);
            Assert.That(result.Phase,
                Is.EqualTo(BattleSessionPhase.Resolving));
        }

        [Test]
        public void BattleSession_LethalHitReturnsOpponentWin()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: false),
                CreateCharacterDefinition(withAttack: true, damage: 100f));

            BattleTickResult result = session.Tick(
                0.02f,
                default(BattleInput),
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = -1f
                });

            Assert.That(session.PlayerState.LifeState,
                Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(result.Outcome, Is.EqualTo(BattleOutcome.OpponentWin));
            Assert.That(result.IsOutcomeDecided, Is.True);
            Assert.That(result.IsSimulationComplete, Is.False);
            Assert.That(result.Phase,
                Is.EqualTo(BattleSessionPhase.Resolving));
        }

        [Test]
        public void BattleSession_SimultaneousLethalHitsReturnDraw()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true, damage: 100f),
                CreateCharacterDefinition(withAttack: true, damage: 100f));

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = -1f
                });

            Assert.That(session.PlayerState.LifeState,
                Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(session.OpponentState.LifeState,
                Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(result.Outcome, Is.EqualTo(BattleOutcome.Draw));
            Assert.That(result.IsOutcomeDecided, Is.True);
            Assert.That(result.IsSimulationComplete, Is.True);
            Assert.That(result.IsBattleOver, Is.True);
            Assert.That(result.Phase,
                Is.EqualTo(BattleSessionPhase.Finished));
        }

        [Test]
        public void BattleSession_AirborneDeathContinuesUntilLanding()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(
                    withAttack: true,
                    damage: 100f,
                    launchVelocityY: 10f),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult firstResult = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(firstResult.Outcome,
                Is.EqualTo(BattleOutcome.PlayerWin));
            Assert.That(firstResult.IsOutcomeDecided, Is.True);
            Assert.That(firstResult.IsSimulationComplete, Is.False);
            Assert.That(firstResult.Phase,
                Is.EqualTo(BattleSessionPhase.Resolving));
            Assert.That(session.OpponentState.LifeState,
                Is.EqualTo(CharacterLifeState.Dead));
            Assert.That(session.OpponentState.BodyState,
                Is.EqualTo(CharacterBodyState.Airborne));

            BattleTickResult resolvingResult = session.Tick(
                0.5f,
                default(BattleInput),
                default(BattleInput));

            Assert.That(resolvingResult.HasHits, Is.False);
            Assert.That(resolvingResult.IsSimulationComplete, Is.False);
            Assert.That(session.OpponentState.BodyState,
                Is.EqualTo(CharacterBodyState.Airborne));

            BattleTickResult finishedResult = session.Tick(
                1f,
                default(BattleInput),
                default(BattleInput));

            Assert.That(finishedResult.HasHits, Is.False);
            Assert.That(finishedResult.Outcome,
                Is.EqualTo(BattleOutcome.PlayerWin));
            Assert.That(finishedResult.IsSimulationComplete, Is.True);
            Assert.That(finishedResult.IsBattleOver, Is.True);
            Assert.That(finishedResult.Phase,
                Is.EqualTo(BattleSessionPhase.Finished));
            Assert.That(session.OpponentState.BodyState,
                Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(session.OpponentState.ReactionState,
                Is.EqualTo(CharacterReactionState.Knockdown));

            float playerPositionX = session.PlayerState.PositionX;
            float playerPositionZ = session.PlayerState.PositionZ;
            float playerActionElapsedTime = session.PlayerState.ActionElapsedTime;

            BattleTickResult terminalResult = session.Tick(
                1f,
                new BattleInput
                {
                    moveDirX = 1f,
                    attackPressed = true
                },
                default(BattleInput));

            Assert.That(terminalResult.HasHits, Is.False);
            Assert.That(terminalResult.IsSimulationComplete, Is.True);
            Assert.That(session.PlayerState.PositionX,
                Is.EqualTo(playerPositionX));
            Assert.That(session.PlayerState.PositionZ,
                Is.EqualTo(playerPositionZ));
            Assert.That(session.PlayerState.ActionElapsedTime,
                Is.EqualTo(playerActionElapsedTime));
        }

        [Test]
        public void BattleSession_DeadTargetDoesNotCreateHitResult()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true),
                CreateCharacterDefinition(withAttack: false));

            session.OpponentState.LifeState = CharacterLifeState.Dead;
            session.OpponentState.CurrentHealth = 0f;

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(result.HasHits, Is.False);
            Assert.That(result.HitEvents.Length, Is.EqualTo(0));
            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(0f));
        }

        [Test]
        public void BattleSession_TickAppliesLaunchVelocityToTarget()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true, launchVelocityY: 10f),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(result.HitEvents.Length, Is.EqualTo(1));
            Assert.That(result.HitEvents[0].LaunchVelocityY, Is.EqualTo(10f));
            Assert.That(session.OpponentState.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(session.OpponentState.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));

            session.Tick(0.7f, default(BattleInput), default(BattleInput));

            Assert.That(session.OpponentState.PositionY, Is.EqualTo(0f));
            Assert.That(session.OpponentState.ActionState, Is.EqualTo(CharacterActionState.Idle));
        }

        [Test]
        public void BattleSession_TickAppliesSweepReactionToKnockdownTarget()
        {
            CharacterDefinition attackerDefinition = CreateCharacterDefinition(
                withAttack: true,
                hitStunSeconds: 0.4f,
                launchVelocityY: 13f);
            HitWindowDefinition hitWindow = attackerDefinition.Attacks[0].HitWindows[0];
            hitWindow.IsSweepAttack = true;
            hitWindow.KnockdownReaction = CreateReaction(
                hitStunSeconds: 0.4f,
                launchVelocityY: 13f,
                knockbackDistanceX: 4f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0.2f);

            BattleSession session = CreateSession(
                attackerDefinition,
                CreateCharacterDefinition(withAttack: false));
            session.OpponentState.ReactionState = CharacterReactionState.Knockdown;
            session.OpponentState.KnockdownRemainingSeconds = 0.5f;

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(result.HitEvents.Length, Is.EqualTo(1));
            Assert.That(result.HitEvents[0].IsSweepAttack, Is.True);
            Assert.That(result.HitEvents[0].LaunchVelocityY, Is.EqualTo(13f));
            Assert.That(session.OpponentState.ReactionState,
                Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(session.OpponentState.BodyState,
                Is.EqualTo(CharacterBodyState.Airborne));
        }

        [Test]
        public void BattleSession_SameAttackWindowHitsOnlyOnce()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true, hitStunSeconds: 0.5f),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult firstResult = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            BattleTickResult secondResult = session.Tick(
                0.02f,
                default(BattleInput),
                default(BattleInput));

            Assert.That(firstResult.HitEvents.Length, Is.EqualTo(1));
            Assert.That(secondResult.HasHits, Is.False);
            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(90f));
        }

        [Test]
        public void BattleSession_NewAttackInstanceCanHitAgain()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true),
                CreateCharacterDefinition(withAttack: false));

            BattleTickResult firstResult = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            // 推进到第一段攻击结束，同时让受击状态恢复。
            session.Tick(0.5f, default(BattleInput), default(BattleInput));

            BattleTickResult secondResult = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(firstResult.HitEvents.Length, Is.EqualTo(1));
            Assert.That(secondResult.HitEvents.Length, Is.EqualTo(1));
            Assert.That(secondResult.HitEvents[0].AttackInstanceId, Is.EqualTo(2));
            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(80f));
        }

        [Test]
        public void BattleSession_MissDoesNotCreateHitResult()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true),
                CreateCharacterDefinition(withAttack: false),
                playerSpawnX: 0f,
                opponentSpawnX: 10f);

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                default(BattleInput));

            Assert.That(result.HasHits, Is.False);
            Assert.That(result.HitEvents.Length, Is.EqualTo(0));
            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(100f));
            Assert.That(session.OpponentState.ActionState, Is.EqualTo(CharacterActionState.Idle));
        }

        [Test]
        public void BattleSession_BothParticipantsCanHitInSameTick()
        {
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: true),
                CreateCharacterDefinition(withAttack: true));

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                },
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = -1f
                });

            Assert.That(result.HitEvents.Length, Is.EqualTo(2));

            Assert.That(session.PlayerState.CurrentHealth, Is.EqualTo(90f));
            Assert.That(session.OpponentState.CurrentHealth, Is.EqualTo(90f));

            // 双方本 Tick 都已经完成命中收集，之后分别进入受击状态。
            Assert.That(session.PlayerState.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(session.PlayerState.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(session.OpponentState.ActionState, Is.EqualTo(CharacterActionState.Idle));
            Assert.That(session.OpponentState.ReactionState, Is.EqualTo(CharacterReactionState.Hurt));
            Assert.That(session.PlayerState.AttackIndex, Is.EqualTo(-1));
            Assert.That(session.OpponentState.AttackIndex, Is.EqualTo(-1));
        }

        [Test]
        public void CharacterBattleLogic_SubstitutionMovesHurtCharacterBehindOpponent()
        {
            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                5f,
                -100f,
                100f,
                -100f,
                100f,
                _state,
                CreateCharacterDefinition(withAttack: false),
                -30f);
            BattleState opponentState = new BattleState
            {
                Id = 1,
                PositionX = 5f,
                PositionY = 4f,
                PositionZ = 2f,
                FacingDirection = -1,
                LifeState = CharacterLifeState.Alive
            };
            SubstitutionRuleDefinition rules = new SubstitutionRuleDefinition
            {
                TriggerDistanceXZ = 10f,
                BehindOffsetX = 1.5f,
                CooldownSeconds = 15f,
                InvincibilityDurationSeconds = 1f
            };
            _state.PositionX = 4f;
            _state.PositionY = 2f;
            _state.PositionZ = 2f;
            _state.BodyState = CharacterBodyState.Airborne;
            _state.ReactionState = CharacterReactionState.Hurt;

            bool used = battleLogic.TryUseSubstitution(
                0.02f,
                new BattleInput { substitutePressed = true },
                opponentState,
                rules);

            Assert.That(used, Is.True);
            Assert.That(_state.PositionX, Is.EqualTo(6.5f).Within(0.0001f));
            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.PositionZ, Is.EqualTo(2f));
            Assert.That(_state.FacingDirection, Is.EqualTo(-1));
            Assert.That(_state.BodyState, Is.EqualTo(CharacterBodyState.Grounded));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.None));
            Assert.That(_state.InvincibilityRemainingSeconds, Is.EqualTo(1f));
            Assert.That(_state.SubstitutionCooldownRemainingSeconds, Is.EqualTo(15f));
        }

        [Test]
        public void CharacterBattleLogic_SubstitutionKeepsFarCharacterInPlace()
        {
            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                5f,
                -100f,
                100f,
                -100f,
                100f,
                _state,
                CreateCharacterDefinition(withAttack: false),
                -30f);
            BattleState opponentState = new BattleState
            {
                Id = 1,
                PositionX = 10f,
                PositionZ = 10f,
                FacingDirection = 1,
                LifeState = CharacterLifeState.Alive
            };
            _state.PositionX = 0f;
            _state.PositionZ = 0f;
            _state.ReactionState = CharacterReactionState.Knockdown;
            SubstitutionRuleDefinition rules = new SubstitutionRuleDefinition
            {
                TriggerDistanceXZ = 3f
            };

            bool used = battleLogic.TryUseSubstitution(
                0.02f,
                new BattleInput { substitutePressed = true },
                opponentState,
                rules);

            Assert.That(used, Is.True);
            Assert.That(_state.PositionX, Is.EqualTo(0f));
            Assert.That(_state.PositionZ, Is.EqualTo(0f));
            Assert.That(_state.PositionY, Is.EqualTo(0f));
            Assert.That(_state.ReactionState, Is.EqualTo(CharacterReactionState.None));
        }

        [Test]
        public void CharacterBattleLogic_SubstitutionCannotBeUsedDuringGetupOrCooldown()
        {
            CharacterBattleLogic battleLogic = new CharacterBattleLogic(
                5f,
                -100f,
                100f,
                -100f,
                100f,
                _state,
                CreateCharacterDefinition(withAttack: false),
                -30f);
            BattleState opponentState = new BattleState
            {
                Id = 1,
                PositionX = 1f,
                LifeState = CharacterLifeState.Alive
            };
            SubstitutionRuleDefinition rules = new SubstitutionRuleDefinition();
            BattleInput input = new BattleInput { substitutePressed = true };

            _state.ReactionState = CharacterReactionState.Getup;
            bool duringGetup = battleLogic.TryUseSubstitution(
                0.02f,
                input,
                opponentState,
                rules);

            _state.ReactionState = CharacterReactionState.Hurt;
            _state.SubstitutionCooldownRemainingSeconds = 1f;
            bool duringCooldown = battleLogic.TryUseSubstitution(
                0.02f,
                input,
                opponentState,
                rules);

            Assert.That(duringGetup, Is.False);
            Assert.That(duringCooldown, Is.False);
        }

        [Test]
        public void BattleSession_SubstitutionTakesPriorityOverSameTickAttackHit()
        {
            SubstitutionRuleDefinition rules = new SubstitutionRuleDefinition
            {
                TriggerDistanceXZ = 3f,
                BehindOffsetX = 0f,
                CooldownSeconds = 15f,
                InvincibilityDurationSeconds = 1f
            };
            BattleSession session = CreateSession(
                CreateCharacterDefinition(withAttack: false),
                CreateCharacterDefinition(withAttack: true, hitStunSeconds: 0.5f),
                substitutionRules: rules);
            session.PlayerState.ReactionState = CharacterReactionState.Hurt;

            BattleTickResult result = session.Tick(
                0.02f,
                new BattleInput { substitutePressed = true },
                new BattleInput { attackPressed = true });

            Assert.That(result.HasHits, Is.False);
            Assert.That(session.PlayerState.CurrentHealth, Is.EqualTo(100f));
            Assert.That(session.PlayerState.ReactionState,
                Is.EqualTo(CharacterReactionState.None));
            Assert.That(session.PlayerState.InvincibilityRemainingSeconds,
                Is.EqualTo(1f).Within(0.0001f));
        }

        private static BattleHitEvent CreateHit(
            float damage,
            float hitStunSeconds,
            float knockbackDistanceX,
            float knockbackDistanceZ,
            float knockbackDurationSeconds,
            float launchVelocityY = 0f,
            bool isSweepAttack = false)
        {
            return new BattleHitEvent(
                attackerId: 1,
                targetId: 2,
                attackInstanceId: 1,
                attackIndex: 0,
                hitWindowIndex: 0,
                knockbackDirectionX: 1,
                damage: damage,
                hitStunSeconds: hitStunSeconds,
                launchVelocityY: launchVelocityY,
                knockbackDistanceX: knockbackDistanceX,
                knockbackDistanceZ: knockbackDistanceZ,
                knockbackDurationSeconds: knockbackDurationSeconds,
                isSweepAttack: isSweepAttack);
        }

        private static BattleSession CreateSession(
            CharacterDefinition playerDefinition,
            CharacterDefinition opponentDefinition,
            float playerSpawnX = 0f,
            float opponentSpawnX = 0f,
            SubstitutionRuleDefinition substitutionRules = null)
        {
            BattleSession session = new BattleSession(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                playerSetup: new BattleParticipantSetup(
                    id: 1,
                    definition: playerDefinition,
                    spawnX: playerSpawnX,
                    spawnY: 0f,
                    spawnZ: 0f,
                    facingDirection: 1),
                opponentSetup: new BattleParticipantSetup(
                    id: 2,
                    definition: opponentDefinition,
                    spawnX: opponentSpawnX,
                    spawnY: 0f,
                    spawnZ: 0f,
                    facingDirection: -1),
                gravity: -30f,
                substitutionRules: substitutionRules);

            session.StartBattle();
            return session;
        }

        private static CharacterDefinition CreateCharacterDefinition(
            bool withAttack,
            float damage = 10f,
            float hitStunSeconds = 0f,
            float launchVelocityY = 0f)
        {
            CharacterDefinition definition = new CharacterDefinition
            {
                CharacterId = withAttack ? "TestAttacker" : "TestTarget",
                MaxHealth = 100f,
                HurtBox = CreateTestBox()
            };

            if (!withAttack)
            {
                definition.Attacks = Array.Empty<AttackDefinition>();
                return definition;
            }

            definition.Attacks = new[]
            {
                new AttackDefinition
                {
                    DurationSeconds = 0.5f,
                    HitWindows = new[]
                    {
                        new HitWindowDefinition
                        {
                            StartSeconds = 0f,
                            EndSeconds = 0.25f,
                            Damage = damage,
                            GroundReaction = CreateReaction(
                                hitStunSeconds,
                                launchVelocityY,
                                0f,
                                0f,
                                0f),
                            AirborneReaction = CreateReaction(
                                hitStunSeconds,
                                launchVelocityY,
                                0f,
                                0f,
                                0f),
                            HitBox = CreateTestBox()
                        }
                    }
                }
            };

            return definition;
        }

        private static HitReactionDefinition CreateReaction(
            float hitStunSeconds,
            float launchVelocityY,
            float knockbackDistanceX,
            float knockbackDistanceZ,
            float knockbackDurationSeconds)
        {
            return new HitReactionDefinition
            {
                HitStunSeconds = hitStunSeconds,
                LaunchVelocityY = launchVelocityY,
                KnockbackDistanceX = knockbackDistanceX,
                KnockbackDistanceZ = knockbackDistanceZ,
                KnockbackDurationSeconds = knockbackDurationSeconds
            };
        }

        private static ActiveAttackHitBox CreateActiveAttackHitBox(
            HitReactionDefinition groundReaction,
            HitReactionDefinition airborneReaction,
            float centerY,
            bool isSweepAttack = false,
            HitReactionDefinition knockdownReaction = null)
        {
            return new ActiveAttackHitBox(
                attackerId: 1,
                attackInstanceId: 1,
                attackIndex: 0,
                hitWindowIndex: 0,
                attackerFacingDirection: 1,
                groundReaction: groundReaction,
                airborneReaction: airborneReaction,
                damage: 10f,
                worldBox: new BattleBox(0f, centerY, 0f, 1f, 1f, 1f),
                knockdownReaction: knockdownReaction,
                isSweepAttack: isSweepAttack);
        }

        private static BattleBoxDefinition CreateTestBox()
        {
            return new BattleBoxDefinition
            {
                OffsetX = 0f,
                OffsetY = 0f,
                OffsetZ = 0f,
                HalfExtentX = 1f,
                HalfExtentY = 1f,
                HalfExtentZ = 1f
            };
        }
    }
}
