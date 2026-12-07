#if !UNITY_SERVER

using System;
using System.Text;
using Fusion;
using UnityEngine;
using Infrastructure.EventSystem;
using Data.CommonData;
using Applications.Battle;
using Applications.Procedure;
using Presentation.BattlePresentation.Network;

namespace Applications.Battle.Network.Fusion
{
    /// <summary>
    /// Battle 客户端的 Fusion 加入适配器。
    /// 负责根据 GameServer 下发的 BattleReadyEvent 加入指定 Fusion 房间。
    /// 本类不运行 BattleSession，只负责连接。
    /// </summary>
    public sealed class BattleFusionClientConnector : MonoBehaviour
    {
        private NetworkRunner _runner;
        private bool _isJoining;
        private int _lastObservedPhase = -1;
        private int _lastObservedStartTick = -1;

        private void Awake()
        {
            EventBus.Subscribe<BattleReadyEvent>(this, OnBattleReady);
        }

        private void OnBattleReady(BattleReadyEvent evt)
        {
            if (evt == null
                || string.IsNullOrWhiteSpace(evt.RoomId)
                || string.IsNullOrWhiteSpace(evt.JoinToken)
                || string.IsNullOrWhiteSpace(evt.MatchId))
            {
                Debug.LogError("[BattleFusion] BattleReadyEvent 缺少必要字段。");
                return;
            }

            if (_isJoining || _runner != null)
            {
                Debug.LogWarning("[BattleFusion] 已经正在加入或已经加入 Fusion，忽略重复请求。");
                return;
            }

            EnterNetworkBattleProcedure(evt);
            StartClientAsync(evt);
        }

        private void EnterNetworkBattleProcedure(BattleReadyEvent ready)
        {
            if (ProcedureManager.Instance == null)
            {
                Debug.LogError("[BattleFusion] ProcedureManager 未初始化，无法进入战斗场景。");
                return;
            }

            if (ProcedureManager.Instance.IsInState(ProcedureType.Battle))
            {
                return;
            }

            bool isPlayerA = ready.PlayerSlot == 1;

            // 当前阶段双方默认使用角色 ID 1，Player B 使用相反出生位置。
            BattleContext context = new BattleContext(
                playerCharacterId: 1,
                opponentCharacterId: 1,
                playerSpawnX: isPlayerA ? 0f : 4f,
                playerSpawnY: 0f,
                playerSpawnZ: 0f,
                opponentSpawnX: isPlayerA ? 4f : 0f,
                opponentSpawnY: 0f,
                opponentSpawnZ: 0f,
                isNetworkBattle: true,
                matchId: ready.MatchId,
                playerSlot: ready.PlayerSlot);

            ProcedureManager.Instance.ChangeState(ProcedureType.Battle, context);

            Debug.Log(
                $"[BattleFusion] 已请求进入网络战斗场景：matchId={ready.MatchId}，slot={ready.PlayerSlot}");
        }

        private void Update()
        {
            if (_runner == null || !_runner.IsRunning)
            {
                return;
            }

            BattleFusionStateObject stateObject =
                FindObjectOfType<BattleFusionStateObject>();
            if (stateObject == null
                || stateObject.Runner != _runner
                || !stateObject.StateBufferIsValid)
            {
                return;
            }

            if (_lastObservedPhase != stateObject.Phase
                || _lastObservedStartTick != stateObject.StartTick)
            {
                _lastObservedPhase = stateObject.Phase;
                _lastObservedStartTick = stateObject.StartTick;
                Debug.Log(
                    $"[BattleFusion] 客户端收到战斗阶段：phase={stateObject.NetworkPhase}，" +
                    $"startTick={stateObject.StartTick}");
            }

        }

        private async void StartClientAsync(BattleReadyEvent ready)
        {
            _isJoining = true;
            _lastObservedPhase = -1;
            _lastObservedStartTick = -1;

            GameObject runnerObject =
                new GameObject($"BattleFusionClient_{ready.RoomId}");

            DontDestroyOnLoad(runnerObject);

            _runner = runnerObject.AddComponent<NetworkRunner>();
            _runner.ProvideInput = true;
            runnerObject.AddComponent<BattleFusionInputCallbacks>();

            NetworkSceneManagerDefault sceneManager =
                runnerObject.AddComponent<NetworkSceneManagerDefault>();

            NetworkObjectProviderDefault objectProvider =
                runnerObject.AddComponent<NetworkObjectProviderDefault>();

            try
            {
                StartGameResult result = await _runner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Client,
                    SessionName = ready.RoomId,
                    ConnectionToken = Encoding.UTF8.GetBytes(ready.JoinToken),
                    SceneManager = sceneManager,
                    ObjectProvider = objectProvider
                });

                if (!result.Ok)
                {
                    Debug.LogError(
                        $"[BattleFusion] 客户端加入 Fusion 失败：matchId={ready.MatchId}，" +
                        $"roomId={ready.RoomId}，reason={result.ShutdownReason}");

                    ShutdownRunner();
                    return;
                }

                Debug.Log(
                    $"[BattleFusion] 客户端加入 Fusion 成功：matchId={ready.MatchId}，" +
                    $"roomId={ready.RoomId}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleFusion] 客户端加入 Fusion 异常：{ex.Message}");
                ShutdownRunner();
            }
            finally
            {
                _isJoining = false;
            }
        }

        private void ShutdownRunner()
        {
            if (_runner == null)
            {
                return;
            }

            NetworkRunner runner = _runner;
            _runner = null;

            if (runner.IsRunning)
            {
                runner.Shutdown();
            }

            Destroy(runner.gameObject);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<BattleReadyEvent>(this, OnBattleReady);
            ShutdownRunner();
        }
    }
}

#endif
