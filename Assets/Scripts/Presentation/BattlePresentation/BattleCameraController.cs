using UnityEngine;
using Business.Battle;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 战斗相机控制器 - 纯表现层
    /// 职责：仅X轴跟随角色状态，Y/Z固定，边界钳制
    /// 规则：只能读取战斗状态，绝对不能修改逻辑数据
    /// 扩展：后续加相机震动、平滑、边界都在内部加
    /// </summary>
    public class BattleCameraController : MonoBehaviour
    {
        [Header("跟随设置")]
        public float smoothSpeed = 10f;
        public float fixedY = 9f;
        public float fixedZ = -10f;

        [Header("前瞻设置")]
        [Tooltip("角色朝向前方的相机偏移量，越大前方视野越多")]
        public float lookAheadOffset = 3f;
        [Header("X轴边界")]
        public float xMin = -8.1f;
        public float xMax = 7.2f;

        // 绑定的战斗状态 - 唯一数据源
        private IBattleStateView _targetState;
        private float _cameraVelocityX;
        private bool _hasRenderedPosition;

        /// <summary>
        /// 绑定目标状态 - 由场景控制器统一调用
        /// </summary>
        public void BindState(IBattleStateView state)
        {
            _targetState = state;
            _cameraVelocityX = 0f;
            _hasRenderedPosition = false;
        }

        /// <summary>
        /// 使用角色的渲染位置计算相机目标，避免相机重新读取未插值的逻辑位置。
        /// </summary>
        public void RenderPosition(Vector3 renderPosition)
        {
            if (_targetState == null)
            {
                return;
            }

            // 只取角色渲染位置中的X轴坐标，Y/Z固定
            float targetX = renderPosition.x
                + _targetState.FacingDirection * lookAheadOffset;
            targetX = Mathf.Clamp(targetX, xMin, xMax);
            Vector3 targetPos = new Vector3(targetX, fixedY, fixedZ);

            // 平滑跟随
            if (!_hasRenderedPosition)
            {
                // 第一次渲染时对齐相机，避免从场景旧位置滑向新的战斗位置。
                transform.position = targetPos;
                _hasRenderedPosition = true;
                return;
            }

            float smoothTime = 1f / Mathf.Max(smoothSpeed, 0.01f);
            float smoothedX = Mathf.SmoothDamp(
                transform.position.x,
                targetX,
                ref _cameraVelocityX,
                smoothTime,
                Mathf.Infinity,
                Time.deltaTime);

            transform.position = new Vector3(smoothedX, fixedY, fixedZ);
        }
    }
}
