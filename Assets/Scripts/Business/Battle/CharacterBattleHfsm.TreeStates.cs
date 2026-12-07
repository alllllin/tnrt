using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private abstract class CharacterState : HfsmState
        {
            protected CharacterState(
                CharacterBattleHfsm owner,
                string name)
                : base(name)
            {
                Owner = owner;
            }

            protected CharacterBattleHfsm Owner { get; }

            internal bool HandleHit(BattleHitEvent hitEvent)
            {
                CharacterState child = ActiveChild as CharacterState;
                if (child != null && child.HandleHit(hitEvent))
                {
                    return true;
                }

                return OnHandleHit(hitEvent);
            }

            protected virtual bool OnHandleHit(BattleHitEvent hitEvent)
            {
                return false;
            }

            protected bool HandleHitThroughReaction(BattleHitEvent hitEvent)
            {
                if (!Owner._reaction.CanReceiveHit)
                {
                    return true;
                }

                Owner._attack.Cancel();
                CharacterReactionHitResult hitResult = Owner._reaction.ApplyHitForHfsm(
                    hitEvent);
                Owner._reaction.EnterHitReactionForHfsm(hitResult);
                Owner.RequestHitTransition(hitResult);
                return true;
            }
        }

        private abstract class CharacterBranchState : CharacterState
        {
            protected CharacterBranchState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

        }

        private sealed class RootState : CharacterBranchState
        {
            public RootState(CharacterBattleHfsm owner)
                : base(owner, "Root")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return Owner._state.LifeState == CharacterLifeState.Dead
                    ? Owner._dead
                    : Owner._alive;
            }

        }

        private sealed class AliveState : CharacterBranchState
        {
            private readonly CharacterSubstitutionLogic _logic =
                new CharacterSubstitutionLogic();

            public AliveState(CharacterBattleHfsm owner)
                : base(owner, "Alive")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            internal bool TryUseSubstitution(
                float deltaTime,
                BattleInput input,
                BattleState opponentState,
                SubstitutionRuleDefinition substitutionRules)
            {
                if (deltaTime <= 0f)
                {
                    return false;
                }

                Owner.ReconcileExternalState();
                Owner._state.SubstitutionCooldownRemainingSeconds = ReduceTimer(
                    Owner._state.SubstitutionCooldownRemainingSeconds,
                    deltaTime);

                if (!_logic.TryEvaluate(
                        Owner._state,
                        opponentState,
                        input,
                        substitutionRules,
                        out SubstitutionResult result))
                {
                    return false;
                }

                Owner._attack.Cancel();
                Owner._reaction.CancelForSubstitution();

                Owner._state.PositionX = Owner.ClampX(result.DestinationX);
                Owner._state.PositionY = 0f;
                Owner._state.PositionZ = Owner.ClampZ(result.DestinationZ);
                Owner._state.BodyState = CharacterBodyState.Grounded;
                Owner._state.ReactionState = CharacterReactionState.None;
                Owner._state.FacingDirection = result.FacingDirection;
                Owner._state.ActionState = CharacterActionState.Idle;
                Owner._state.AttackIndex = -1;
                Owner._state.ActionElapsedTime = 0f;
                Owner._state.VelocityX = 0f;
                Owner._state.VelocityY = 0f;
                Owner._state.VelocityZ = 0f;
                Owner.ClearMovementIntent();
                Owner._state.InvincibilityRemainingSeconds = Math.Max(
                    Owner._state.InvincibilityRemainingSeconds,
                    Math.Max(0f, substitutionRules.InvincibilityDurationSeconds));
                Owner._state.SubstitutionCooldownRemainingSeconds = Math.Max(
                    0f,
                    substitutionRules.CooldownSeconds);
                Owner._state.ReactionInstanceId++;

                Owner.RequestTransition(Owner._idle);
                Owner.ReconcileExternalState();
                return true;
            }

            private HfsmState SelectActiveBranch()
            {
                if (Owner._state.ReactionState != CharacterReactionState.None)
                {
                    return Owner._reaction;
                }

                return Owner._attack.IsActive
                    ? Owner._attack
                    : Owner._locomotion;
            }
        }

        private sealed class LocomotionState : CharacterBranchState
        {
            private readonly CharacterMovementLogic _logic;

            public LocomotionState(CharacterBattleHfsm owner, float moveSpeed)
                : base(owner, "Locomotion")
            {
                _logic = new CharacterMovementLogic(moveSpeed);
            }

            internal MovementIntent ReadIntent(BattleInput input)
            {
                return _logic.ReadIntent(input);
            }

            internal MovementResult EvaluateMovement(
                float deltaTime,
                float currentX,
                float currentZ,
                MovementIntent intent)
            {
                return _logic.Evaluate(deltaTime, currentX, currentZ, intent);
            }

            internal void ApplyMovementResult(
                float deltaTime,
                MovementIntent intent)
            {
                float oldX = Owner._state.PositionX;
                float oldZ = Owner._state.PositionZ;
                MovementResult result = EvaluateMovement(
                    deltaTime,
                    oldX,
                    oldZ,
                    intent);

                float newX = Owner.ClampX(result.DesiredX);
                float newZ = Owner.ClampZ(result.DesiredZ);

                Owner._state.PositionX = newX;
                Owner._state.PositionY = 0f;
                Owner._state.PositionZ = newZ;
                Owner._state.BodyState = CharacterBodyState.Grounded;
                Owner._state.VelocityX = (newX - oldX) / deltaTime;
                Owner._state.VelocityZ = (newZ - oldZ) / deltaTime;
                Owner._state.ActionState = intent.IsRequested
                    ? CharacterActionState.Run
                    : CharacterActionState.Idle;
                Owner._state.AttackIndex = -1;
                Owner._state.ActionElapsedTime = 0f;

                if (Math.Abs(intent.X) > 0.001f)
                {
                    Owner._state.FacingDirection = intent.X > 0f ? 1 : -1;
                }
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            private HfsmState SelectActiveBranch()
            {
                return Owner._state.BodyState == CharacterBodyState.Airborne
                    ? Owner._airborne
                    : Owner._grounded;
            }
        }

        private sealed class GroundedState : CharacterBranchState
        {
            public GroundedState(CharacterBattleHfsm owner)
                : base(owner, "Grounded")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            private HfsmState SelectActiveBranch()
            {
                return Owner._state.IsMoveRequested
                    ? Owner._run
                    : Owner._idle;
            }
        }

        private sealed class AirborneState : CharacterBranchState
        {
            public AirborneState(CharacterBattleHfsm owner)
                : base(owner, "Airborne")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            private HfsmState SelectActiveBranch()
            {
                return Owner._state.IsMoveRequested
                    ? Owner._airborneRun
                    : Owner._airborneIdle;
            }
        }

    }
}




