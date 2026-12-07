using UnityEngine;
using Business.Battle;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 战斗框调试视图。
    /// 只负责绘制攻击框和受击框，不参与命中判定。
    /// </summary>
    public sealed class BattleBoxDebugView : MonoBehaviour
    {
        [Header("调试显示")]
        [SerializeField] private bool drawGizmos = true;
        [SerializeField] private bool drawOnlyActiveHitBoxes = true;
        [SerializeField] private bool drawInactiveHitBoxes = false;

        [Header("调试颜色")]
        [SerializeField] private Color hurtBoxColor = Color.green;
        [SerializeField] private Color activeHitBoxColor = Color.red;
        [SerializeField] private Color inactiveHitBoxColor = Color.yellow;

        private IBattleStateView _boundState;
        private CharacterDefinition _definition;

        /// <summary>
        /// 绑定逻辑状态和角色定义。
        /// 调试视图只读取数据，不修改战斗状态。
        /// </summary>
        public void BindState(IBattleStateView state, CharacterDefinition definition)
        {
            _boundState = state;
            _definition = definition;
        }

        private void OnDrawGizmos()
        {
            if (!drawGizmos
                || _boundState == null
                || _definition == null)
            {
                return;
            }

            DrawHurtBox();
            DrawHitBoxes();
        }

        private void DrawHurtBox()
        {
            if (_definition.HurtBox == null)
            {
                return;
            }

            BattleBox hurtBox = BattleHitDetectionLogic.CreateWorldBox(_boundState, _definition.HurtBox);

            DrawBox(hurtBox, hurtBoxColor);
        }

        private void DrawHitBoxes()
        {
            if (_definition.Attacks == null
                || _boundState.ActionState != CharacterActionState.Attack
                || _boundState.AttackIndex < 0
                || _boundState.AttackIndex >= _definition.Attacks.Length)
            {
                return;
            }

            AttackDefinition attack =
                _definition.Attacks[_boundState.AttackIndex];

            if (attack == null || attack.HitWindows == null)
            {
                return;
            }

            for (int i = 0; i < attack.HitWindows.Length; i++)
            {
                HitWindowDefinition hitWindow = attack.HitWindows[i];

                if (hitWindow == null || hitWindow.HitBox == null)
                {
                    continue;
                }

                bool isActive =
                    hitWindow.Contains(_boundState.ActionElapsedTime);

                if (drawOnlyActiveHitBoxes && !isActive)
                {
                    continue;
                }

                if (!isActive && !drawInactiveHitBoxes)
                {
                    continue;
                }

                BattleBox hitBox = BattleHitDetectionLogic.CreateWorldBox(_boundState, hitWindow.HitBox);

                DrawBox(
                    hitBox,
                    isActive ? activeHitBoxColor : inactiveHitBoxColor);
            }
        }

        private static void DrawBox(BattleBox box, Color color)
        {
            Color previousColor = Gizmos.color;
            Matrix4x4 previousMatrix = Gizmos.matrix;

            Gizmos.color = color;
            Gizmos.matrix = Matrix4x4.identity;

            Vector3 center = new Vector3(
                box.CenterX,
                box.CenterY,
                box.CenterZ);

            Vector3 size = new Vector3(
                box.HalfExtentX * 2f,
                box.HalfExtentY * 2f,
                box.HalfExtentZ * 2f);

            Gizmos.DrawWireCube(center, size);

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;
        }
    }
}
