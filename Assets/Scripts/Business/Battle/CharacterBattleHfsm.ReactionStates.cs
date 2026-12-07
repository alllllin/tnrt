using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private sealed class ReactionState : CharacterBranchState
        {
            private readonly CharacterReactionLogic _logic;

            public ReactionState(
                CharacterBattleHfsm owner,
                BattleState state,
                float xMin,
                float xMax,
                float zMin,
                float zMax,
                float gravity,
                AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming,
                AirborneReactionRuleDefinition airborneReactionRules,
                CharacterRecoveryRuleDefinition recoveryRules)
                : base(owner, "Reaction")
            {
                _logic = new CharacterReactionLogic(
                    state,
                    xMin,
                    xMax,
                    zMin,
                    zMax,
                    gravity,
                    airborneHurtPhaseTiming,
                    airborneReactionRules,
                    recoveryRules);
            }

            internal bool CanReceiveHit => _logic.CanReceiveHit;

            internal CharacterReactionHitResult ApplyHitForHfsm(
                BattleHitEvent hitEvent)
            {
                return _logic.ApplyHitForHfsm(hitEvent);
            }

            internal void EnterHitReactionForHfsm(
                CharacterReactionHitResult hitResult)
            {
                _logic.EnterHitReactionForHfsm(hitResult);
            }

            internal void CancelForSubstitution()
            {
                _logic.CancelForSubstitution();
            }

            internal void TickShared(float deltaTime)
            {
                _logic.TickShared(deltaTime);
            }

            internal CharacterReactionTickResult TickForHfsm(
                float deltaTime)
            {
                return _logic.TickForHfsm(deltaTime);
            }

            internal AirborneHurtPhase AdvanceAirborneHurtPhaseForHfsm(float deltaTime)
            {
                return _logic.AdvanceAirborneHurtPhaseForHfsm(deltaTime);
            }

            internal void ResolveLandingForHfsm()
            {
                _logic.ResolveLandingForHfsm();

                if (_logic.IsKnockdownExpiredForHfsm)
                {
                    _logic.EnterGetupForHfsm();
                }
            }

            internal void EnterGetupForHfsm()
            {
                _logic.EnterGetupForHfsm();
            }

            internal void FinishGetupForHfsm()
            {
                _logic.FinishGetupForHfsm();
            }

            internal void FinishReactionForHfsm()
            {
                _logic.FinishReactionForHfsm();
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            private HfsmState SelectActiveBranch()
            {
                switch (Owner._state.ReactionState)
                {
                    case CharacterReactionState.Hurt:
                        return Owner._state.BodyState == CharacterBodyState.Airborne
                            ? Owner._airborneHurt
                            : Owner._groundedHurt;
                    case CharacterReactionState.Knockdown:
                        return Owner._knockdown;
                    default:
                        return Owner._getup;
                }
            }
        }

        private abstract class ReactionLeafState : CharacterLeafState
        {
            protected ReactionLeafState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected override bool OnHandleHit(BattleHitEvent hitEvent)
            {
                return HandleHitThroughReaction(hitEvent);
            }

            protected void ClearReactionInput()
            {
                Owner.ClearMovementIntent();
            }
        }

        private sealed class GroundedHurtState : ReactionLeafState
        {
            public GroundedHurtState(CharacterBattleHfsm owner)
                : base(owner, "GroundedHurt")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearReactionInput();
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.HurtFinished)
                {
                    Owner._reaction.FinishReactionForHfsm();
                    Owner.RequestTransition(Owner._idle);
                }
            }
        }

        private sealed class JifeiState : ReactionLeafState
        {
            public JifeiState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearReactionInput();
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.Landed)
                {
                    Owner._reaction.ResolveLandingForHfsm();
                    Owner.RequestLandingTransition();
                    return;
                }

                if (result != CharacterReactionTickResult.None)
                {
                    return;
                }

                AirborneHurtPhase nextPhase =
                    Owner._reaction.AdvanceAirborneHurtPhaseForHfsm(deltaTime);
                Owner.RequestAirborneHurtPhaseTransition(nextPhase);
            }
        }

        private sealed class KnockdownState : ReactionLeafState
        {
            public KnockdownState(CharacterBattleHfsm owner)
                : base(owner, "Knockdown")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearReactionInput();
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.KnockdownExpired)
                {
                    Owner._reaction.EnterGetupForHfsm();
                    Owner.RequestTransition(Owner._getup);
                }
            }
        }

        private sealed class GetupState : ReactionLeafState
        {
            public GetupState(CharacterBattleHfsm owner)
                : base(owner, "Getup")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearReactionInput();
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.GetupExpired)
                {
                    Owner._reaction.FinishGetupForHfsm();
                    Owner.RequestTransition(Owner._idle);
                }
            }
        }

    }
}




