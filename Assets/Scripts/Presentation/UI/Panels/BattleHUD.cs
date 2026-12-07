using UnityEngine;
using UnityEngine.UI;
using Business.Battle;

namespace Presentation.UI
{
    /// <summary>
    /// 战斗屏幕 HUD，只负责显示双方当前生命值。
    /// 血量的计算和修改仍由战斗业务层完成。
    /// </summary>
    public sealed class BattleHUD : UIBase
    {
        [Header("战斗血条")]
        [SerializeField] private Slider playerHealthBar;
        [SerializeField] private Slider opponentHealthBar;

        private IBattleStateView _p1State;
        private IBattleStateView _p2State;

        /// <summary>
        /// 由战斗场景组合器绑定状态，HUD 不持有 BattleSession。
        /// </summary>
        public void BindStates(
            IBattleStateView playerState,
            IBattleStateView opponentState)
        {
            BindP1P2States(playerState, opponentState);
        }

        /// <summary>
        /// 按固定的 P1/P2 位置绑定血条，左侧始终显示 P1，右侧始终显示 P2。
        /// </summary>
        public void BindP1P2States(
            IBattleStateView p1State,
            IBattleStateView p2State)
        {
            _p1State = p1State;
            _p2State = p2State;
            RefreshHealthBars();
        }

        private void Update()
        {
            RefreshHealthBars();
        }

        private void RefreshHealthBars()
        {
            UpdateHealthBar(playerHealthBar, _p1State);
            UpdateHealthBar(opponentHealthBar, _p2State);
        }

        private static void UpdateHealthBar(
            Slider healthBar,
            IBattleStateView state)
        {
            if (healthBar == null || state == null)
            {
                return;
            }

            healthBar.minValue = 0f;
            healthBar.maxValue = Mathf.Max(0f, state.MaxHealth);
            healthBar.value = Mathf.Clamp(state.CurrentHealth, 0f, healthBar.maxValue);
        }
    }
}
