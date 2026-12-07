using UnityEngine;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 保存相邻两个逻辑采样点，供表现层在渲染帧之间进行位置插值。
    /// 不参与战斗计算，也不修改 BattleState。
    /// </summary>
    public sealed class BattleRenderPositionBuffer
    {
        private Vector3 _previousPosition;
        private Vector3 _currentPosition;
        private float _transitionStartTime;
        private float _transitionDuration;
        private bool _initialized;

        public void Reset(Vector3 position, float timestamp)
        {
            _previousPosition = position;
            _currentPosition = position;
            _transitionStartTime = timestamp;
            _transitionDuration = 0f;
            _initialized = true;
        }

        public void Push(Vector3 position, float timestamp, float duration)
        {
            if (!_initialized)
            {
                Reset(position, timestamp);
                return;
            }

            // 从当前已经显示的位置开始过渡，避免新快照到达时出现回跳。
            _previousPosition = Sample(timestamp);
            _currentPosition = position;
            _transitionStartTime = timestamp;
            _transitionDuration = Mathf.Max(duration, 0.0001f);
        }

        public Vector3 Sample(float timestamp)
        {
            if (!_initialized)
            {
                return Vector3.zero;
            }

            if (_transitionDuration <= 0f)
            {
                return _currentPosition;
            }

            float interpolation =
                (timestamp - _transitionStartTime) / _transitionDuration;

            return Vector3.Lerp(
                _previousPosition,
                _currentPosition,
                Mathf.Clamp01(interpolation));
        }
    }
}
