#if UNITY_SERVER

using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using BattleControlProtocol;
using Applications.Battle;
using Applications.Battle.Network.Fusion;
using Applications.Battle.Network.Protocol;

namespace Server.Battle
{
    /// <summary>
    /// BattleServer 内部的 Fusion 房间生命周期管理器。
    /// 负责启动和关闭 Runner，并挂载服务器战斗模拟适配器。
    /// BattleSession 本身仍由 BattleServerBootstrap 创建和持有。
    /// </summary>
    public sealed class BattleFusionRoomHost : IDisposable
    {
        private NetworkRunner _runner;
        private bool _isStarting;
        private BattleFusionConnectionCallbacks _connectionCallbacks;
        private BattleFusionServerSimulation _serverSimulation;
        private BattleFusionStateObject _networkState;

        public event Action<BattleStateSnapshot> BothResultAcksReceived;

        public NetworkRunner Runner => _runner;
        public bool IsRunning => _runner != null && _runner.IsRunning;
        public BattleFusionStateObject NetworkState => _networkState;

        public async Task<bool> StartAsync(
            string roomId,
            BattleMatchSetup matchSetup)
        {
            if (_isStarting || IsRunning)
            {
                Debug.LogWarning("[BattleFusion] Fusion Runner 已经启动或正在启动。");
                return false;
            }

            if (string.IsNullOrWhiteSpace(roomId))
            {
                Debug.LogError("[BattleFusion] roomId 为空，无法创建 Fusion 房间。");
                return false;
            }

            _isStarting = true;

            try
            {
                GameObject runnerObject = new GameObject($"BattleFusionRoom_{roomId}");
                _runner = runnerObject.AddComponent<NetworkRunner>();
                _runner.ProvideInput = false;
                _serverSimulation = runnerObject.AddComponent<BattleFusionServerSimulation>();

                _connectionCallbacks =
                    new BattleFusionConnectionCallbacks(matchSetup);
                _runner.AddCallbacks(_connectionCallbacks);

                NetworkSceneManagerDefault sceneManager =
                    runnerObject.AddComponent<NetworkSceneManagerDefault>();
                NetworkObjectProviderDefault objectProvider =
                    runnerObject.AddComponent<NetworkObjectProviderDefault>();

                StartGameResult result = await _runner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Server,
                    SessionName = roomId,
                    PlayerCount = 2,
                    IsOpen = true,
                    IsVisible = false,
                    SceneManager = sceneManager,
                    ObjectProvider = objectProvider
                });

                if (!result.Ok)
                {
                    Debug.LogError(
                        $"[BattleFusion] Fusion Runner 启动失败：{result.ShutdownReason}");
                    Dispose();
                    return false;
                }

                NetworkObject statePrefab =
                    Resources.Load<NetworkObject>("BattleFusionStateObject");
                if (statePrefab == null)
                {
                    Debug.LogError(
                        "[BattleFusion] 找不到 Resources/BattleFusionStateObject 网络 Prefab。\n" +
                        "请创建包含 NetworkObject 和 BattleFusionStateObject 的 Prefab。 ");
                    Dispose();
                    return false;
                }

                NetworkObject stateObject =
                    _runner.Spawn(statePrefab, Vector3.zero, Quaternion.identity);
                _networkState = stateObject.GetComponent<BattleFusionStateObject>();
                if (_networkState == null)
                {
                    Debug.LogError("[BattleFusion] 网络 Prefab 缺少 BattleFusionStateObject。 ");
                    Dispose();
                    return false;
                }

                Debug.Log($"[BattleFusion] Server Runner 已启动：roomId={roomId}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleFusion] Fusion 房间启动异常：{ex.Message}");
                Dispose();
                return false;
            }
            finally
            {
                _isStarting = false;
            }
        }

        public void InitializeBattleSession(BattleSession battleSession)
        {
            if (_serverSimulation == null
                || _networkState == null
                || _connectionCallbacks == null)
            {
                Debug.LogError("[BattleFusion] 无法初始化服务器战斗模拟，网络对象尚未准备完成。 ");
                return;
            }

            _serverSimulation.InitializeServer(
                battleSession,
                _networkState,
                ResolvePlayerRef,
                () => _connectionCallbacks.BoundPlayerCount >= 2,
                ResolvePlayerSlot,
                HandleBothResultAcksReceived);
        }

        private void HandleBothResultAcksReceived(BattleStateSnapshot snapshot)
        {
            BothResultAcksReceived?.Invoke(snapshot);
        }

        private PlayerRef ResolvePlayerRef(byte playerSlot)
        {
            return _connectionCallbacks != null
                && _connectionCallbacks.TryGetPlayerRef(playerSlot, out PlayerRef player)
                ? player
                : PlayerRef.None;
        }

        private byte ResolvePlayerSlot(PlayerRef player)
        {
            return _connectionCallbacks != null
                && _connectionCallbacks.TryGetPlayerSlot(player, out byte playerSlot)
                ? playerSlot
                : (byte)0;
        }

        public void Dispose()
        {
            if (_runner == null)
            {
                return;
            }

            if (_connectionCallbacks != null)
            {
                _runner.RemoveCallbacks(_connectionCallbacks);
                _connectionCallbacks = null;
            }

            _runner.Shutdown();
            UnityEngine.Object.Destroy(_runner.gameObject);
            _runner = null;
            _serverSimulation = null;
            _networkState = null;
        }
    }
}

#endif
