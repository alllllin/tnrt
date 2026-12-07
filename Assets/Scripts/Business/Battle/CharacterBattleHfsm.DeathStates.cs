using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private sealed class AirborneHurtState : CharacterBranchState
        {
            public AirborneHurtState(CharacterBattleHfsm owner)
                : base(owner, "AirborneHurt")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActivePhase();
            }

            private HfsmState SelectActivePhase()
            {
                switch (Owner._state.CurrentAirborneHurtPhase)
                {
                    case AirborneHurtPhase.Jifei1:
                        return Owner._jifei1;
                    case AirborneHurtPhase.Jifei2:
                        return Owner._jifei2;
                    case AirborneHurtPhase.Jifei3:
                        return Owner._jifei3;
                    default:
                        return Owner._jifei0;
                }
            }
        }

        private sealed class DeadState : CharacterBranchState
        {
            public DeadState(CharacterBattleHfsm owner)
                : base(owner, "Dead")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActiveBranch();
            }

            private HfsmState SelectActiveBranch()
            {
                return Owner._state.BodyState == CharacterBodyState.Airborne
                    ? Owner._deadAirborne
                    : Owner._groundedDeath;
            }
        }

        private sealed class DeadAirborneState : CharacterBranchState
        {
            public DeadAirborneState(CharacterBattleHfsm owner)
                : base(owner, "AirborneDeath")
            {
            }

            protected override HfsmState GetInitialState()
            {
                return SelectActivePhase();
            }

            private HfsmState SelectActivePhase()
            {
                switch (Owner._state.CurrentAirborneHurtPhase)
                {
                    case AirborneHurtPhase.Jifei1:
                        return Owner._deadJifei1;
                    case AirborneHurtPhase.Jifei2:
                        return Owner._deadJifei2;
                    case AirborneHurtPhase.Jifei3:
                        return Owner._deadJifei3;
                    default:
                        return Owner._deadJifei0;
                }
            }
        }
        private abstract class DeadLeafState : CharacterLeafState
        {
            protected DeadLeafState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected void ClearDeadInput()
            {
                Owner.ClearMovementIntent();
            }
        }

        private sealed class GroundedDeathState : DeadLeafState
        {
            public GroundedDeathState(CharacterBattleHfsm owner)
                : base(owner, "GroundedDeath")
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearDeadInput();
                TickDeathBehavior(deltaTime);
            }

            private void TickDeathBehavior(float deltaTime)
            {
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.Landed)
                {
                    Owner._reaction.ResolveLandingForHfsm();
                    Owner.RequestLandingTransition();
                    return;
                }
            }
        }

        private sealed class DeadJifeiState : DeadLeafState
        {
            public DeadJifeiState(
                CharacterBattleHfsm owner,
                string name)
                : base(owner, name)
            {
            }

            protected override void OnUpdate(float deltaTime)
            {
                ClearDeadInput();
                CharacterReactionTickResult result = Owner._reaction.TickForHfsm(
                    deltaTime);
                if (result == CharacterReactionTickResult.Landed)
                {
                    Owner._reaction.ResolveLandingForHfsm();
                    Owner.RequestLandingTransition();
                    return;
                }

                AirborneHurtPhase nextPhase =
                    Owner._reaction.AdvanceAirborneHurtPhaseForHfsm(deltaTime);
                Owner.RequestDeadAirbornePhaseTransition(nextPhase);
            }
        }
    }
}




