using System;

namespace Business.Battle
{
    /// <summary>
    /// 负责角色生命值和死亡状态，不处理受击位移、动画或恢复流程。
    /// </summary>
    public sealed class CharacterLifeLogic
    {
        private readonly BattleState _state;

        public CharacterLifeLogic(BattleState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        public bool IsAlive => _state.LifeState == CharacterLifeState.Alive;

        /// <summary>
        /// 应用一次伤害。返回 false 表示角色已经死亡，未重复扣血。
        /// </summary>
        public bool ApplyDamage(float damage)
        {
            if (!IsAlive)
            {
                return false;
            }

            float safeDamage = float.IsNaN(damage) || float.IsInfinity(damage)
                ? 0f
                : Math.Max(0f, damage);

            _state.CurrentHealth = Math.Max(0f, _state.CurrentHealth - safeDamage);

            if (_state.CurrentHealth <= 0f)
            {
                _state.CurrentHealth = 0f;
                _state.LifeState = CharacterLifeState.Dead;
            }

            return true;
        }
    }
}
