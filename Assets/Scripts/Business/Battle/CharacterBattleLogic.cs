using System;

namespace Business.Battle
{
    /// <summary>
    /// Public facade for one character's deterministic battle simulation.
    ///
    /// The HFSM owns the character's active behavior and receives all external
    /// simulation commands. BattleState remains the serializable result used by
    /// BattleSession, networking and presentation.
    /// </summary>
    public sealed class CharacterBattleLogic
    {
        private readonly CharacterBattleHfsm _stateMachine;

        public CharacterBattleLogic(
            float moveSpeed,
            float xMin,
            float xMax,
            float zMin,
            float zMax,
            BattleState targetState,
            CharacterDefinition characterDefinition,
            float gravity,
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming = null,
            AirborneReactionRuleDefinition airborneReactionRules = null,
            CharacterRecoveryRuleDefinition recoveryRules = null)
        {
            if (targetState == null)
            {
                throw new ArgumentNullException(nameof(targetState));
            }

            _stateMachine = new CharacterBattleHfsm(
                moveSpeed,
                xMin,
                xMax,
                zMin,
                zMax,
                targetState,
                characterDefinition,
                gravity,
                airborneHurtPhaseTiming,
                airborneReactionRules,
                recoveryRules);
        }

        public string CurrentStatePath => _stateMachine.ActivePath;

        public bool TryUseSubstitution(
            float deltaTime,
            BattleInput input,
            BattleState opponentState,
            SubstitutionRuleDefinition substitutionRules)
        {
            return _stateMachine.TryUseSubstitution(
                deltaTime,
                input,
                opponentState,
                substitutionRules);
        }

        public int CurrentHitWindowCount => _stateMachine.CurrentHitWindowCount;

        public bool TryGetActiveAttackHitBox(
            int hitWindowIndex,
            out ActiveAttackHitBox hitBox)
        {
            return _stateMachine.TryGetActiveAttackHitBox(
                hitWindowIndex,
                out hitBox);
        }

        public void Tick(float deltaTime, BattleInput input)
        {
            _stateMachine.Tick(deltaTime, input);
        }

        public void ApplyHit(BattleHitEvent hitEvent)
        {
            _stateMachine.ApplyHit(hitEvent);
        }
    }
}
