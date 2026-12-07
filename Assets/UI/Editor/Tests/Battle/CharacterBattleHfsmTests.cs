using Business.Battle;
using Business.Battle.Hfsm;
using NUnit.Framework;

namespace Editor.Tests.Battle
{
    public sealed class CharacterBattleHfsmTests
    {
        [Test]
        public void CharacterBattleLogic_InitializesAndLocallyTransitionsLocomotionStates()
        {
            BattleState state = new BattleState();
            CharacterBattleLogic logic = CreateLogic(state);

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Locomotion/Grounded/Idle"));

            logic.Tick(
                0.1f,
                new BattleInput
                {
                    moveDirX = 1f
                });

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Locomotion/Grounded/Run"));

            logic.Tick(0.1f, default(BattleInput));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Locomotion/Grounded/Idle"));
        }

        [Test]
        public void CharacterBattleLogic_TransitionsToAttackReactionAndDeathStates()
        {
            BattleState state = new BattleState();
            CharacterBattleLogic logic = CreateLogic(
                state,
                new CharacterDefinition
                {
                    Attacks = new[]
                    {
                        new AttackDefinition
                        {
                            DurationSeconds = 1f
                        }
                    }
                });

            logic.Tick(
                0.02f,
                new BattleInput
                {
                    attackPressed = true,
                    attackDirectionX = 1f
                });

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Attack/GroundedAttack"));

            logic.ApplyHit(new BattleHitEvent(
                attackerId: 1,
                targetId: 2,
                attackInstanceId: 1,
                attackIndex: 0,
                hitWindowIndex: 0,
                knockbackDirectionX: 1,
                damage: 1f,
                hitStunSeconds: 0.5f,
                launchVelocityY: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/GroundedHurt"));

            logic.ApplyHit(new BattleHitEvent(
                attackerId: 1,
                targetId: 2,
                attackInstanceId: 2,
                attackIndex: 0,
                hitWindowIndex: 0,
                knockbackDirectionX: 1,
                damage: 100f,
                hitStunSeconds: 0.5f,
                launchVelocityY: 0f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Dead/GroundedDeath"));
        }

        [Test]
        public void CharacterBattleLogic_AirborneReactionTransitionsThroughPhasesAndLanding()
        {
            BattleState state = new BattleState();
            CharacterBattleLogic logic = CreateLogic(state);

            logic.ApplyHit(new BattleHitEvent(
                attackerId: 1,
                targetId: 2,
                attackInstanceId: 1,
                attackIndex: 0,
                hitWindowIndex: 0,
                knockbackDirectionX: 1,
                damage: 1f,
                hitStunSeconds: 0.5f,
                launchVelocityY: 10f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/AirborneHurt/Jifei0"));

            state.AirborneBounceCharges = 0;

            logic.Tick(0.1f, default(BattleInput));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/AirborneHurt/Jifei1"));

            logic.Tick(0.12f, default(BattleInput));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/AirborneHurt/Jifei2"));

            logic.Tick(1f, default(BattleInput));

            Assert.That(state.ReactionState, Is.EqualTo(CharacterReactionState.Knockdown));
            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/Knockdown"));
        }

        [Test]
        public void CharacterBattleLogic_LethalAirborneReactionUsesDeadStateTree()
        {
            BattleState state = new BattleState();
            CharacterBattleLogic logic = CreateLogic(state);

            logic.ApplyHit(new BattleHitEvent(
                attackerId: 1,
                targetId: 2,
                attackInstanceId: 1,
                attackIndex: 0,
                hitWindowIndex: 0,
                knockbackDirectionX: 1,
                damage: 100f,
                hitStunSeconds: 0.5f,
                launchVelocityY: 10f,
                knockbackDistanceX: 0f,
                knockbackDistanceZ: 0f,
                knockbackDurationSeconds: 0f));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Dead/AirborneDeath/Jifei0"));

            logic.Tick(0.1f, default(BattleInput));

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Dead/AirborneDeath/Jifei1"));
        }

        [Test]
        public void CharacterBattleLogic_KnockdownAndGetupReturnToLocomotion()
        {
            BattleState state = new BattleState
            {
                ReactionState = CharacterReactionState.Knockdown,
                KnockdownRemainingSeconds = 0.1f
            };
            CharacterBattleLogic logic = CreateLogic(state);

            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/Knockdown"));

            logic.Tick(0.1f, default(BattleInput));

            Assert.That(state.ReactionState, Is.EqualTo(CharacterReactionState.Getup));
            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Reaction/Getup"));

            logic.Tick(0.24f, default(BattleInput));

            Assert.That(state.ReactionState, Is.EqualTo(CharacterReactionState.None));
            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Locomotion/Grounded/Idle"));
        }

        [Test]
        public void CharacterBattleLogic_SubstitutionReconcilesToGroundedLocomotion()
        {
            BattleState state = new BattleState
            {
                PositionX = 0f,
                PositionZ = 0f,
                ReactionState = CharacterReactionState.Hurt,
                BodyState = CharacterBodyState.Airborne,
                CurrentAirborneHurtPhase = AirborneHurtPhase.Jifei1
            };
            BattleState opponent = new BattleState
            {
                PositionX = 1f,
                PositionZ = 0f,
                FacingDirection = 1
            };
            CharacterBattleLogic logic = CreateLogic(state);

            bool used = logic.TryUseSubstitution(
                0.1f,
                new BattleInput { substitutePressed = true },
                opponent,
                new SubstitutionRuleDefinition());

            Assert.That(used, Is.True);
            Assert.That(
                logic.CurrentStatePath,
                Is.EqualTo("Root/Alive/Locomotion/Grounded/Idle"));
        }

        [Test]
        public void TransitionUsesLowestCommonAncestorAndLifecycleOrder()
        {
            ProbeState root = new ProbeState("Root");
            ProbeState left = new ProbeState("Left");
            ProbeState right = new ProbeState("Right");
            ProbeState leftLeaf = new ProbeState("Leaf");
            ProbeState rightLeaf = new ProbeState("Leaf");

            root.Attach(left);
            root.Attach(right);
            left.Attach(leftLeaf);
            right.Attach(rightLeaf);

            HfsmStateMachine machine = new HfsmStateMachine(root);
            machine.StartAt(leftLeaf);
            machine.TransitionTo(rightLeaf);

            Assert.That(machine.ActivePath, Is.EqualTo("Root/Right/Leaf"));
            Assert.That(leftLeaf.ExitCount, Is.EqualTo(1));
            Assert.That(left.ExitCount, Is.EqualTo(1));
            Assert.That(right.EnterCount, Is.EqualTo(1));
            Assert.That(rightLeaf.EnterCount, Is.EqualTo(1));
        }

        [Test]
        public void StartIsIdempotentAndPathIsStable()
        {
            ProbeState root = new ProbeState("Root");
            ProbeState leaf = new ProbeState("Leaf");
            root.Attach(leaf);

            HfsmStateMachine machine = new HfsmStateMachine(root);
            machine.StartAt(leaf);
            machine.Start();

            Assert.That(machine.IsStarted, Is.True);
            Assert.That(machine.ActivePath, Is.EqualTo("Root/Leaf"));
            Assert.That(root.EnterCount, Is.EqualTo(1));
            Assert.That(leaf.EnterCount, Is.EqualTo(1));
        }

        [Test]
        public void ReconcileProcessesCascadingLocalTransitions()
        {
            ProbeState root = new ProbeState("Root");
            ProbeState first = new ProbeState("First");
            ProbeState second = new ProbeState("Second");
            ProbeState firstLeaf = new ProbeState("Leaf");
            ProbeState secondLeaf = new ProbeState("Leaf");

            root.Attach(first);
            root.Attach(second);
            first.Attach(firstLeaf);
            second.Attach(secondLeaf);

            HfsmStateMachine machine = new HfsmStateMachine(root);
            machine.StartAt(firstLeaf);
            root.RequestTransition(second);
            second.RequestTransition(secondLeaf);
            machine.Reconcile();

            Assert.That(machine.ActivePath, Is.EqualTo("Root/Second/Leaf"));
        }

        private static CharacterBattleLogic CreateLogic(
            BattleState state,
            CharacterDefinition definition = null)
        {
            return new CharacterBattleLogic(
                moveSpeed: 5f,
                xMin: -100f,
                xMax: 100f,
                zMin: -100f,
                zMax: 100f,
                targetState: state,
                characterDefinition: definition ?? new CharacterDefinition(),
                gravity: -30f);
        }

        private sealed class ProbeState : HfsmState
        {
            public ProbeState(string name) : base(name)
            {
            }

            public int EnterCount { get; private set; }
            public int ExitCount { get; private set; }

            public void Attach(ProbeState child)
            {
                AddChild(child);
            }

            protected override void OnEnter()
            {
                EnterCount++;
            }

            protected override void OnExit()
            {
                ExitCount++;
            }

            public void RequestTransition(ProbeState target)
            {
                _transition = target;
            }

            private ProbeState _transition;

            protected override HfsmState GetTransition()
            {
                return ActiveChild == _transition ? null : _transition;
            }
        }
    }
}
