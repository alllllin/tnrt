namespace Business.Battle
{
    /// <summary>
    /// 替身规则计算器，只判断是否可用并计算目标位置，不直接修改 BattleState。
    /// </summary>
    public sealed class CharacterSubstitutionLogic
    {
        public bool TryEvaluate(
            BattleState selfState,
            BattleState opponentState,
            BattleInput input,
            SubstitutionRuleDefinition rule,
            out SubstitutionResult result)
        {
            result = default;

            if (selfState == null
                || opponentState == null
                || rule == null
                || !input.substitutePressed
                || selfState.LifeState != CharacterLifeState.Alive
                || opponentState.LifeState == CharacterLifeState.Dead
                || selfState.ReactionState != CharacterReactionState.Hurt
                    && selfState.ReactionState != CharacterReactionState.Knockdown
                || selfState.SubstitutionCooldownRemainingSeconds > 0f
                || rule.TriggerDistanceXZ < 0f
                || rule.BehindOffsetX < 0f)
            {
                return false;
            }

            float offsetX = selfState.PositionX - opponentState.PositionX;
            float offsetZ = selfState.PositionZ - opponentState.PositionZ;
            float distanceSquared = offsetX * offsetX + offsetZ * offsetZ;
            float triggerDistanceSquared = rule.TriggerDistanceXZ * rule.TriggerDistanceXZ;

            bool shouldMoveBehind = distanceSquared < triggerDistanceSquared;
            float destinationX = shouldMoveBehind
                ? opponentState.PositionX - opponentState.FacingDirection * rule.BehindOffsetX
                : selfState.PositionX;
            float destinationZ = shouldMoveBehind
                ? opponentState.PositionZ
                : selfState.PositionZ;
            int facingDirection = shouldMoveBehind
                ? NormalizeFacingDirection(opponentState.FacingDirection)
                : NormalizeFacingDirection(selfState.FacingDirection);

            // 替身目标始终落在地面，敌人的 Y 只参与其他逻辑，不参与距离判断。
            result = new SubstitutionResult(
                true,
                destinationX,
                destinationZ,
                facingDirection);
            return true;
        }

        private static int NormalizeFacingDirection(int direction)
        {
            return direction < 0 ? -1 : 1;
        }
    }

    /// <summary>
    /// 替身计算结果，位置由 CharacterBattleLogic 按场景边界最终应用。
    /// </summary>
    public readonly struct SubstitutionResult
    {
        public readonly bool Accepted;
        public readonly float DestinationX;
        public readonly float DestinationZ;
        public readonly int FacingDirection;

        public SubstitutionResult(
            bool accepted,
            float destinationX,
            float destinationZ,
            int facingDirection)
        {
            Accepted = accepted;
            DestinationX = destinationX;
            DestinationZ = destinationZ;
            FacingDirection = facingDirection;
        }
    }
}
