namespace Business.Battle
{
    /// <summary>
    /// Read-only view of battle state for presentation and inspection modules.
    /// </summary>
    public interface IBattleStateView
    {
        int Id { get; }
        float PositionX { get; }
        float PositionY { get; }
        float PositionZ { get; }
        int FacingDirection { get; }

        CharacterActionState ActionState { get; }
        CharacterBodyState BodyState { get; }
        CharacterReactionState ReactionState { get; }
        AirborneHurtPhase CurrentAirborneHurtPhase { get; }
        CharacterLifeState LifeState { get; }

        float MaxHealth { get; }
        float CurrentHealth { get; }
        float InvincibilityRemainingSeconds { get; }
        int ReactionInstanceId { get; }
        int AttackIndex { get; }
        float ActionElapsedTime { get; }
    }
}
