using System;
using Business.Battle.Hfsm;

namespace Business.Battle
{
    /// <summary>
    /// The character's deterministic battle state tree.
    ///
    /// State objects own the simulation entry point for their active behavior.
    /// The focused calculation modules are collaborators of this machine, not
    /// an alternate coordinator that can bypass the state tree.
    /// </summary>
    internal sealed partial class CharacterBattleHfsm
    {
        private readonly float _xMin;
        private readonly float _xMax;
        private readonly float _zMin;
        private readonly float _zMax;
        private readonly AirborneHurtPhaseTimingDefinition _airborneHurtPhaseTiming;
        private readonly BattleState _state;
        private BattleInput _currentInput;

        private readonly RootState _root;
        private readonly AliveState _alive;
        private readonly LocomotionState _locomotion;
        private readonly GroundedState _grounded;
        private readonly AirborneState _airborne;
        private readonly AttackState _attack;
        private readonly ReactionState _reaction;
        private readonly AirborneHurtState _airborneHurt;
        private readonly DeadState _dead;
        private readonly DeadAirborneState _deadAirborne;

        private readonly IdleState _idle;
        private readonly RunState _run;
        private readonly AirborneIdleState _airborneIdle;
        private readonly AirborneRunState _airborneRun;
        private readonly GroundedAttackState _groundedAttack;
        private readonly AirborneAttackState _airborneAttack;
        private readonly GroundedHurtState _groundedHurt;
        private readonly JifeiState _jifei0;
        private readonly JifeiState _jifei1;
        private readonly JifeiState _jifei2;
        private readonly JifeiState _jifei3;
        private readonly KnockdownState _knockdown;
        private readonly GetupState _getup;
        private readonly GroundedDeathState _groundedDeath;
        private readonly DeadJifeiState _deadJifei0;
        private readonly DeadJifeiState _deadJifei1;
        private readonly DeadJifeiState _deadJifei2;
        private readonly DeadJifeiState _deadJifei3;
        private StateTopologySnapshot _lastPublishedState;
        private bool _hasPublishedState;

        public CharacterBattleHfsm(
            float moveSpeed,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            BattleState state,
            CharacterDefinition characterDefinition,
            float gravity,
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming,
            AirborneReactionRuleDefinition airborneReactionRules,
            CharacterRecoveryRuleDefinition recoveryRules)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _xMin = xMin;
            _xMax = xMax;
            _zMin = zMin;
            _zMax = zMax;
            _airborneHurtPhaseTiming = airborneHurtPhaseTiming
                ?? new AirborneHurtPhaseTimingDefinition();
            StateTreeNodes tree = BuildStateTree(
                moveSpeed,
                state,
                characterDefinition,
                gravity,
                airborneReactionRules,
                recoveryRules);

            _root = tree.Root;
            _alive = tree.Alive;
            _locomotion = tree.Locomotion;
            _grounded = tree.Grounded;
            _airborne = tree.Airborne;
            _attack = tree.Attack;
            _reaction = tree.Reaction;
            _airborneHurt = tree.AirborneHurt;
            _dead = tree.Dead;
            _deadAirborne = tree.DeadAirborne;
            _idle = tree.Idle;
            _run = tree.Run;
            _airborneIdle = tree.AirborneIdle;
            _airborneRun = tree.AirborneRun;
            _groundedAttack = tree.GroundedAttack;
            _airborneAttack = tree.AirborneAttack;
            _groundedHurt = tree.GroundedHurt;
            _jifei0 = tree.Jifei0;
            _jifei1 = tree.Jifei1;
            _jifei2 = tree.Jifei2;
            _jifei3 = tree.Jifei3;
            _knockdown = tree.Knockdown;
            _getup = tree.Getup;
            _groundedDeath = tree.GroundedDeath;
            _deadJifei0 = tree.DeadJifei0;
            _deadJifei1 = tree.DeadJifei1;
            _deadJifei2 = tree.DeadJifei2;
            _deadJifei3 = tree.DeadJifei3;

            Machine = new HfsmStateMachine(_root);
            Machine.Start();
            CapturePublishedState();
        }

        public HfsmStateMachine Machine { get; }
        public string ActivePath => Machine.ActivePath;

        public void Tick(float deltaTime, BattleInput input)
        {
            _currentInput = input;
            try
            {
                ReconcileExternalState();
                Machine.Tick(deltaTime);
                CapturePublishedState();
            }
            finally
            {
                _currentInput = default(BattleInput);
            }
        }

        public void Reconcile()
        {
            ReconcileExternalState();
        }

        /// <summary>
        /// Imports state changes made at the public compatibility seam before a
        /// simulation tick. Normal runtime transitions are still requested by
        /// the active leaf states and do not use this reconciliation path.
        /// </summary>
        internal void ReconcileExternalState()
        {
            if (HasExternalStateMutation())
            {
                HfsmState target = ResolveExternalStateTarget();
                if (target != null && target != Machine.ActiveLeaf)
                {
                    RequestTransition(target);
                }
            }

            Machine.Reconcile();
            CapturePublishedState();
        }

        private bool HasExternalStateMutation()
        {
            return !_hasPublishedState || !_lastPublishedState.Matches(_state);
        }

        private void CapturePublishedState()
        {
            _lastPublishedState = StateTopologySnapshot.From(_state);
            _hasPublishedState = true;
        }

        private HfsmState ResolveExternalStateTarget()
        {
            if (_state.LifeState == CharacterLifeState.Dead)
            {
                return _state.BodyState == CharacterBodyState.Airborne
                    ? ResolveDeadAirbornePhase()
                    : _groundedDeath;
            }

            switch (_state.ReactionState)
            {
                case CharacterReactionState.Hurt:
                    return _state.BodyState == CharacterBodyState.Airborne
                        ? ResolveAirborneHurtPhase()
                        : _groundedHurt;
                case CharacterReactionState.Knockdown:
                    return _knockdown;
                case CharacterReactionState.Getup:
                    return _getup;
            }

            if (_attack.IsActive)
            {
                return ResolveAttackLeaf();
            }

            return ResolveLocomotionLeaf();
        }

        private void RequestTransition(HfsmState target)
        {
            Machine.RequestTransition(target);
        }

        private void RequestHitTransition(CharacterReactionHitResult hitResult)
        {
            switch (hitResult)
            {
                case CharacterReactionHitResult.GroundedHurt:
                    RequestTransition(_groundedHurt);
                    break;
                case CharacterReactionHitResult.AirborneHurt:
                    RequestTransition(_state.LifeState == CharacterLifeState.Dead
                        ? _deadAirborne
                        : _airborneHurt);
                    break;
                case CharacterReactionHitResult.Knockdown:
                    RequestTransition(_state.LifeState == CharacterLifeState.Dead
                        ? _dead
                        : _knockdown);
                    break;
            }
        }

        private void RequestLandingTransition()
        {
            if (_state.LifeState == CharacterLifeState.Dead)
            {
                RequestTransition(_groundedDeath);
            }
            else if (_state.ReactionState == CharacterReactionState.Getup)
            {
                RequestTransition(_getup);
            }
            else if (_state.ReactionState == CharacterReactionState.Knockdown)
            {
                RequestTransition(_knockdown);
            }
            else
            {
                RequestTransition(_airborneHurt);
            }
        }

        private void RequestLocomotionLeafTransition()
        {
            RequestTransition(ResolveLocomotionLeaf());
        }

        private void RequestAttackLeafTransition()
        {
            RequestTransition(ResolveAttackLeaf());
        }

        private void RequestAirborneHurtPhaseTransition(AirborneHurtPhase phase)
        {
            RequestTransition(ResolveAirborneHurtPhase(phase));
        }

        private void RequestDeadAirbornePhaseTransition(AirborneHurtPhase phase)
        {
            RequestTransition(ResolveDeadAirbornePhase(phase));
        }

        private HfsmState ResolveLocomotionLeaf()
        {
            if (_state.BodyState == CharacterBodyState.Airborne)
            {
                return _state.IsMoveRequested ? _airborneRun : _airborneIdle;
            }

            return _state.IsMoveRequested ? _run : _idle;
        }

        private HfsmState ResolveAttackLeaf()
        {
            return _state.BodyState == CharacterBodyState.Airborne
                ? _airborneAttack
                : _groundedAttack;
        }

        private HfsmState ResolveAirborneHurtPhase(
            AirborneHurtPhase phase)
        {
            switch (phase)
            {
                case AirborneHurtPhase.Jifei1:
                    return _jifei1;
                case AirborneHurtPhase.Jifei2:
                    return _jifei2;
                case AirborneHurtPhase.Jifei3:
                    return _jifei3;
                default:
                    return _jifei0;
            }
        }

        private HfsmState ResolveAirborneHurtPhase()
        {
            return ResolveAirborneHurtPhase(_state.CurrentAirborneHurtPhase);
        }

        private HfsmState ResolveDeadAirbornePhase(
            AirborneHurtPhase phase)
        {
            switch (phase)
            {
                case AirborneHurtPhase.Jifei1:
                    return _deadJifei1;
                case AirborneHurtPhase.Jifei2:
                    return _deadJifei2;
                case AirborneHurtPhase.Jifei3:
                    return _deadJifei3;
                default:
                    return _deadJifei0;
            }
        }

        private HfsmState ResolveDeadAirbornePhase()
        {
            return ResolveDeadAirbornePhase(_state.CurrentAirborneHurtPhase);
        }

        public int CurrentHitWindowCount => _attack.CurrentHitWindowCount;

        public bool TryGetActiveAttackHitBox(
            int hitWindowIndex,
            out ActiveAttackHitBox hitBox)
        {
            return _attack.TryGetActiveHitBox(hitWindowIndex, out hitBox);
        }

        public bool TryUseSubstitution(
            float deltaTime,
            BattleInput input,
            BattleState opponentState,
            SubstitutionRuleDefinition substitutionRules)
        {
            return _alive.TryUseSubstitution(
                deltaTime,
                input,
                opponentState,
                substitutionRules);
        }

        public void ApplyHit(BattleHitEvent hitEvent)
        {
            ReconcileExternalState();

            _root.HandleHit(hitEvent);
            Machine.Reconcile();
            CapturePublishedState();
        }

        private static float ReduceTimer(float remainingSeconds, float deltaTime)
        {
            return Math.Max(0f, remainingSeconds - deltaTime);
        }

        private void ClearMovementIntent()
        {
            _state.MoveIntentX = 0f;
            _state.MoveIntentZ = 0f;
            _state.IsMoveRequested = false;
        }

        private void ApplyMovementIntent(MovementIntent intent)
        {
            _state.MoveIntentX = intent.X;
            _state.MoveIntentZ = intent.Z;
            _state.IsMoveRequested = intent.IsRequested;
        }

        private float ClampX(float value)
        {
            return Math.Clamp(value, _xMin, _xMax);
        }

        private float ClampZ(float value)
        {
            return Math.Clamp(value, _zMin, _zMax);
        }

        private static float ClampY(float value)
        {
            return Math.Max(0f, value);
        }

        private readonly struct StateTopologySnapshot
        {
            private readonly CharacterLifeState _lifeState;
            private readonly CharacterBodyState _bodyState;
            private readonly CharacterReactionState _reactionState;
            private readonly AirborneHurtPhase _airborneHurtPhase;
            private readonly CharacterActionState _actionState;
            private readonly int _attackIndex;
            private readonly bool _isMoveRequested;

            private StateTopologySnapshot(BattleState state)
            {
                _lifeState = state.LifeState;
                _bodyState = state.BodyState;
                _reactionState = state.ReactionState;
                _airborneHurtPhase = state.CurrentAirborneHurtPhase;
                _actionState = state.ActionState;
                _attackIndex = state.AttackIndex;
                _isMoveRequested = state.IsMoveRequested;
            }

            internal static StateTopologySnapshot From(BattleState state)
            {
                return new StateTopologySnapshot(state);
            }

            internal bool Matches(BattleState state)
            {
                return _lifeState == state.LifeState
                    && _bodyState == state.BodyState
                    && _reactionState == state.ReactionState
                    && _airborneHurtPhase == state.CurrentAirborneHurtPhase
                    && _actionState == state.ActionState
                    && _attackIndex == state.AttackIndex
                    && _isMoveRequested == state.IsMoveRequested;
            }
        }

    }
}
