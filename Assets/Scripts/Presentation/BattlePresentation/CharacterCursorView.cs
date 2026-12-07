using UnityEngine;
using Business.Battle;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 角色脚下定位光圈。
    /// X/Z 跟随角色逻辑位置，Y 始终固定。
    /// </summary>
    public class CharacterCursorView : MonoBehaviour
    {
        [Header("Cursor Settings")]
        [SerializeField] private float fixedWorldY = 0f;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color cursorColor = Color.white;
        //怎么还是直接进行state的引用？这对吗？我们是否应该修改，只让session持有state？还是其实表现层都可以持有state？
        private IBattleStateView _boundState;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = cursorColor;
            }
        }

        public void BindState(IBattleStateView state)
        {
            _boundState = state;
        }

        /// <summary>
        /// 由 BattleSceneController 使用与角色相同的渲染采样点刷新脚下光圈。
        /// </summary>
        public void RenderPosition(Vector3 renderPosition)
        {
            if (_boundState == null)
            {
                return;
            }

            transform.position = new Vector3(
                renderPosition.x,
                fixedWorldY,
                renderPosition.z
            );
        }
    }
}
