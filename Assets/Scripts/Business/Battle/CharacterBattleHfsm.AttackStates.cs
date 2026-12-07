using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private sealed class AttackState : CharacterBranchState
        {
            private readonly CharacterAttackLogic _logic;
            private float _attackStartPositionX;
            private float _attackStartPositionY;
            private float _attackStartPositionZ;

            public AttackState(
                CharacterBattleHfsm owner,
                CharacterDefinition characterDefinition)
                : base(owner, "Attack")
            {
                _logic = new CharacterAttackLogic(characterDefinition);
            }

            internal bool IsActive => _logic.IsActive;

            internal void Cancel()
            {
                _logic.Cancel();
            }

            internal AttackResult TryStartFirstAttack(
                BattleInput input,
                int currentFacingDirection)
            {
                return _logic.TryStartFirstAttack(input, currentFacingDirection);
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            internal int CurrentHitWindowCount => _logic.CurrentHitWindowCount;

            internal bool TryGetActiveHitBox(
                int hitWindowIndex,
                out ActiveAttackHitBox hitBox)
            {
                hitBox = default(ActiveAttackHitBox);

                if (Owner._state.LifeState == CharacterLifeState.Dead
                    || !_logic.TryGetActiveHitWindow(
                        hitWindowIndex,
                        out HitWindowDefinition hitWindow)
                    || hitWindow.HitBox == null)
                {
                    return false;
                }

                BattleBox worldBox = BattleHitDetectionLogic.CreateWorldBox(
                    Owner._state,
                    hitWindow.HitBox);

                hitBox = new ActiveAttackHitBox(
                    Owner._state.Id,
                    Owner._state.AttackInstanceId,
                    Owner._state.AttackIndex,
                    hitWindowIndex,
                    Owner._state.FacingDirection,
                    hitWindow.GroundReaction,
                    hitWindow.AirborneReaction,
                    hitWindow.Damage,
                    worldBox,
                    hitWindow.KnockdownReaction,
                    hitWindow.IsSweepAttack);
                return true;
            }

            internal void SaveAttackStartPosition()
            {
                _attackStartPositionX = Owner._state.PositionX;
                _attackStartPositionY = Owner._state.PositionY;
                _attackStartPositionZ = Owner._state.PositionZ;
            }

            internal bool CanBeCancelledByMovement => _logic.CanBeCancelledByMovement;

            internal AttackResult AdvanceTimeline(float deltaTime, BattleInput input)
            {
                return _logic.Tick(deltaTime, input);
            }

            internal float AttackStartPositionX => _attackStartPositionX;
            internal float AttackStartPositionY => _attackStartPositionY;
            internal float AttackStartPositionZ => _attackStartPositionZ;

            private HfsmState SelectActiveBranch()
            {
                return Owner._state.BodyState == CharacterBodyState.Airborne
                    ? Owner._airborneAttack
                    : Owner._groundedAttack;
            }
        }
        private abstract class AttackLeafState : CharacterLeafState
        {
            protected AttackLeafState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected override bool OnHandleHit(BattleHitEvent hitEvent)
            {
                return HandleHitThroughReaction(hitEvent);
            }

            protected void TickAttackBehavior(float deltaTime)
            {
                Owner._reaction.TickShared(deltaTime);

                MovementIntent intent = Owner._locomotion.ReadIntent(Owner._currentInput);
                Owner.ApplyMovementIntent(intent);

                bool canMoveCancelAttack =
                    intent.IsRequested
                    && Owner._state.BodyState == CharacterBodyState.Grounded
                    && Owner._attack.CanBeCancelledByMovement;

                if (canMoveCancelAttack)
                {
                    CancelAttackForMovement();
                    Owner._locomotion.ApplyMovementResult(deltaTime, intent);
                    Owner.RequestLocomotionLeafTransition();
                    return;
                }

                AdvanceAttackTimeline(deltaTime, Owner._currentInput);
            }

            private void AdvanceAttackTimeline(float deltaTime, BattleInput input)
            {
                float oldX = Owner._state.PositionX;
                float oldZ = Owner._state.PositionZ;
                int previousAttackIndex = Owner._state.AttackIndex;

                AttackResult result = Owner._attack.AdvanceTimeline(deltaTime, input);

                if (!result.Accepted)
                {
                    Owner._state.VelocityX = 0f;
                    Owner._state.VelocityZ = 0f;
                    return;
                }

                if (result.Finished)
                {
                    FinishAttack();
                    Owner.RequestLocomotionLeafTransition();
                    return;
                }

                if (result.AttackIndex != previousAttackIndex)
                {
                    Owner._attack.SaveAttackStartPosition();
                    Owner._state.AttackInstanceId++;
                }

                ApplyAttackResult(result);
                ApplyAttackMotion(result);
                Owner.RequestAttackLeafTransition();

                Owner._state.VelocityX =
                    (Owner._state.PositionX - oldX) / deltaTime;
                Owner._state.VelocityZ =
                    (Owner._state.PositionZ - oldZ) / deltaTime;
            }

            private void ApplyAttackResult(AttackResult result)
            {
                Owner._state.ActionState = CharacterActionState.Attack;
                Owner._state.AttackIndex = result.AttackIndex;
                Owner._state.ActionElapsedTime = result.ElapsedTime;

                if (result.FacingDirection != 0)
                {
                    Owner._state.FacingDirection = result.FacingDirection;
                }
            }

            private void ApplyAttackMotion(AttackResult result)
            {
                float worldOffsetX = result.LocalOffset.X
                    * Owner._state.FacingDirection;
                float desiredX = Owner._attack.AttackStartPositionX + worldOffsetX;
                float desiredY = Owner._attack.AttackStartPositionY + result.LocalOffset.Y;
                float desiredZ = Owner._attack.AttackStartPositionZ + result.LocalOffset.Z;

                Owner._state.PositionX = Owner.ClampX(desiredX);
                Owner._state.PositionY = CharacterBattleHfsm.ClampY(desiredY);
                Owner._state.PositionZ = Owner.ClampZ(desiredZ);
                Owner._state.BodyState = Owner._state.PositionY > 0f
                    ? CharacterBodyState.Airborne
                    : CharacterBodyState.Grounded;
            }

            private void FinishAttack()
            {
                Owner._state.ActionState = Owner._state.IsMoveRequested
                    ? CharacterActionState.Run
                    : CharacterActionState.Idle;
                Owner._state.AttackIndex = -1;
                Owner._state.ActionElapsedTime = 0f;
                Owner._state.VelocityX = 0f;
                Owner._state.VelocityZ = 0f;
            }

            private void CancelAttackForMovement()
            {
                Owner._attack.Cancel();
                Owner._state.AttackIndex = -1;
                Owner._state.ActionElapsedTime = 0f;
                Owner._state.VelocityX = 0f;
                Owner._state.VelocityZ = 0f;
            }
        }

        private sealed class GroundedAttackState : AttackLeafState
        {
            public GroundedAttackState(CharacterBattleHfsm owner)
                : base(owner, "GroundedAttack")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickAttackBehavior(deltaTime);
            }
        }

        private sealed class AirborneAttackState : AttackLeafState
        {
            public AirborneAttackState(CharacterBattleHfsm owner)
                : base(owner, "AirborneAttack")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                TickAttackBehavior(deltaTime);
            }
        }
    }
}




