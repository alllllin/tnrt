using UnityEngine;
using Applications.SceneLoader;
using Data.CommonData;
using Infrastructure.Common;
using Infrastructure.EventSystem;

namespace Presentation.UI
{
    /// <summary>
    /// 协调场景加载和 Battle 网络准备状态，统一决定加载页何时关闭。
    /// 该类只依赖通用事件，不直接引用 Fusion 或 BattleSession。
    /// </summary>
    public sealed class LoadingTransitionCoordinator : MonoBehaviour
    {
        private const string MainHallSceneKey = "MainHall";
        private const string BattleSceneKey = "Battle";
        private const float MinimumDisplaySeconds = 2f;

        private string _targetScene;
        private float _showTime;
        private bool _sceneLoaded;
        private bool _battleNetworkReady;
        private bool _battleLoadingRequested;
        // 玩家资产加载期间保持全屏遮罩，避免用户提前操作主界面。
        private bool _playerAssetLoading;

        public void Initialize()
        {
            EventBus.Subscribe<SceneLoadStartEvent>(this, OnSceneLoadStart);
            EventBus.Subscribe<SceneLoadCompleteEvent>(this, OnSceneLoadComplete);
            EventBus.Subscribe<SceneLoadFailedEvent>(this, OnSceneLoadFailed);
            EventBus.Subscribe<BattleLoadingRequestedEvent>(
                this,
                OnBattleLoadingRequested);
            EventBus.Subscribe<BattleNetworkReadyForPresentationEvent>(
                this,
                OnBattleNetworkReady);
            EventBus.Subscribe<PlayerAssetLoadStartedEvent>(
                this,
                OnPlayerAssetLoadStarted);
            EventBus.Subscribe<PlayerAssetLoadCompletedEvent>(
                this,
                OnPlayerAssetLoadCompleted);
            EventBus.Subscribe<PlayerAssetLoadFailedEvent>(
                this,
                OnPlayerAssetLoadFailed);
        }

        private void Update()
        {
            TryHideLoadingOverlay();
        }

        private void OnSceneLoadStart(SceneLoadStartEvent evt)
        {
            _targetScene = evt.SceneKey;
            _sceneLoaded = false;
            _battleNetworkReady = false;

            bool isBattleScene = string.Equals(
                evt.SceneKey,
                BattleSceneKey,
                System.StringComparison.Ordinal);

            // Battle 正常路径已经在匹配弹窗关闭后显示加载页，这里只保留其他场景的入口。
            if (!isBattleScene || !_battleLoadingRequested)
            {
                _showTime = Time.unscaledTime;
                UIManager.Instance?.ShowLoadingOverlay();
            }
        }

        private void OnBattleLoadingRequested(BattleLoadingRequestedEvent evt)
        {
            _battleLoadingRequested = true;
            _showTime = Time.unscaledTime;
            UIManager.Instance?.ShowLoadingOverlay();
        }

        private void OnSceneLoadComplete(SceneLoadCompleteEvent evt)
        {
            if (!string.Equals(evt.SceneKey, _targetScene, System.StringComparison.Ordinal))
            {
                return;
            }

            _sceneLoaded = true;
            TryHideLoadingOverlay();
        }

        private void OnBattleNetworkReady(BattleNetworkReadyForPresentationEvent evt)
        {
            if (!string.Equals(_targetScene, BattleSceneKey, System.StringComparison.Ordinal))
            {
                return;
            }

            _battleNetworkReady = true;
            TryHideLoadingOverlay();
        }

        private void OnPlayerAssetLoadStarted(PlayerAssetLoadStartedEvent evt)
        {
            _playerAssetLoading = true;

            if (string.IsNullOrEmpty(_targetScene))
            {
                _showTime = Time.unscaledTime;
            }

            UIManager.Instance?.ShowLoadingOverlay();
        }

        private void OnPlayerAssetLoadCompleted(
            PlayerAssetLoadCompletedEvent evt)
        {
            _playerAssetLoading = false;

            // 资产加载通常发生在场景切换之外，完成后直接解除遮罩。
            if (string.IsNullOrEmpty(_targetScene))
            {
                UIManager.Instance?.HideLoadingOverlay();
                return;
            }

            TryHideLoadingOverlay();
        }

        private void OnPlayerAssetLoadFailed(PlayerAssetLoadFailedEvent evt)
        {
            _playerAssetLoading = false;
            LogUtils.Error(
                $"[LoadingTransitionCoordinator] 玩家资产加载失败: {evt.ErrorMessage}");

            // 当前阶段不实现重试和超时，仅记录日志并解除遮罩。
            UIManager.Instance?.HideLoadingOverlay();
        }

        private void OnSceneLoadFailed(SceneLoadFailedEvent evt)
        {
            if (!string.Equals(evt.SceneKey, _targetScene, System.StringComparison.Ordinal))
            {
                return;
            }

            // 加载失败时释放遮挡，交由上层已有的失败流程处理。
            UIManager.Instance?.HideLoadingOverlay();
            ResetState();
            UIManager.Instance?.HideLoadingOverlay();
        }

        private void TryHideLoadingOverlay()
        {
            if (_playerAssetLoading
                || !_sceneLoaded
                || !HasMinimumDisplayTimeElapsed())
            {
                return;
            }

            if (string.Equals(_targetScene, MainHallSceneKey, System.StringComparison.Ordinal)
                || (string.Equals(_targetScene, BattleSceneKey, System.StringComparison.Ordinal)
                    && _battleNetworkReady))
            {
                UIManager.Instance?.HideLoadingOverlay();
                ResetState();
            }
        }

        private bool HasMinimumDisplayTimeElapsed()
        {
            return Time.unscaledTime - _showTime >= MinimumDisplaySeconds;
        }

        private void ResetState()
        {
            _targetScene = null;
            _sceneLoaded = false;
            _battleNetworkReady = false;
            _battleLoadingRequested = false;
        }

        private void OnDestroy()
        {
            EventBus.UnsubscribeAll(this);
        }
    }
}
