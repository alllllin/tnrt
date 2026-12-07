using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private abstract class CharacterLeafState : CharacterState
        {
            protected CharacterLeafState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }
        }

        private abstract class LocomotionLeafState : CharacterLeafState
        {
            protected LocomotionLeafState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected override bool OnHandleHit(BattleHitEvent hitEvent)
            {
                return HandleHitThroughReaction(hitEvent);
            }

            protected void TickLocomotionBehavior(float deltaTime)
            {
                Owner._reaction.TickShared(deltaTime);

                MovementIntent intent = Owner._locomotion.ReadIntent(Owner._currentInput);
                Owner.ApplyMovementIntent(intent);

                if (Owner._currentInput.attackPressed)
                {
                    AttackResult result = Owner._attack.TryStartFirstAttack(
                        Owner._currentInput,
                        Owner._state.FacingDirection);

                    if (!result.Accepted)
                    {
                        return;
                    }

                    Owner._attack.SaveAttackStartPosition();
                    Owner._state.AttackInstanceId++;
                    ApplyInitialAttackResult(result);
                    Owner._state.VelocityX = 0f;
                    Owner._state.VelocityZ = 0f;
                    Owner.RequestTransition(Owner._attack);
                    return;
                }

                Owner._locomotion.ApplyMovementResult(deltaTime, intent);
                Owner.RequestLocomotionLeafTransition();
            }

            private void ApplyInitialAttackResult(AttackResult result)
            {
                Owner._state.ActionState = CharacterActionState.Attack;
                Owner._state.AttackIndex = result.AttackIndex;
                Owner._state.ActionElapsedTime = result.ElapsedTime;

                if (result.FacingDirection != 0)
                {
                    Owner._state.FacingDirection = result.FacingDirection;
                }
            }
        }

        private sealed class IdleState : LocomotionLeafState
        {
            public IdleState(CharacterBattleHfsm owner)
                : base(owner, "Idle")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickLocomotionBehavior(deltaTime);
            }
        }

        private sealed class RunState : LocomotionLeafState
        {
            public RunState(CharacterBattleHfsm owner)
                : base(owner, "Run")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickLocomotionBehavior(deltaTime);
            }
        }

        private sealed class AirborneIdleState : LocomotionLeafState
        {
            public AirborneIdleState(CharacterBattleHfsm owner)
                : base(owner, "AirborneIdle")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickLocomotionBehavior(deltaTime);
            }
        }

        private sealed class AirborneRunState : LocomotionLeafState
        {
            public AirborneRunState(CharacterBattleHfsm owner)
                : base(owner, "AirborneRun")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickLocomotionBehavior(deltaTime);
            }
        }
    }
}




