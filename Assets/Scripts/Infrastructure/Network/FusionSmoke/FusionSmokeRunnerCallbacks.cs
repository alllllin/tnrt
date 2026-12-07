using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Infrastructure.Network.FusionSmoke
{
    /// <summary>
    /// 负责把本地键盘输入交给 Fusion，并在服务器端为每个玩家生成测试对象。
    /// </summary>
    public class FusionSmokeRunnerCallbacks : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField]
        private NetworkObject _playerPrefab;

        private NetworkRunner _runner;

        private void Awake()
        {
            _runner = GetComponent<NetworkRunner>();

            if (_runner == null)
            {
                Debug.LogError("[FusionSmoke] 当前对象上没有 NetworkRunner。");
                return;
            }

            _runner.AddCallbacks(this);
        }

        private void OnDestroy()
        {
            if (_runner != null)
            {
                _runner.RemoveCallbacks(this);
            }
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            var smokeInput = new FusionSmokeInput();
            smokeInput.Buttons.Set(
                FusionSmokeInput.PulseButton,
                Input.GetKey(KeyCode.Space));

            input.Set(smokeInput);
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
            {
                return;
            }

            if (_playerPrefab == null)
            {
                Debug.LogError("[FusionSmoke] 没有配置测试玩家 Prefab。");
                return;
            }

            if (runner.GetPlayerObject(player) != null)
            {
                return;
            }

            var playerObject = runner.Spawn(
                _playerPrefab,
                Vector3.zero,
                Quaternion.identity,
                player);

            runner.SetPlayerObject(player, playerObject);

            Debug.Log($"[FusionSmoke] 服务器为 {player} 生成测试对象。");
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
            {
                return;
            }

            var playerObject = runner.GetPlayerObject(player);
            if (playerObject != null)
            {
                runner.Despawn(playerObject);
            }
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            Debug.Log("[FusionSmoke] 已连接到 Fusion Server 或 Host。");
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[FusionSmoke] Runner 已关闭：{shutdownReason}");
        }

        public void OnInputMissing(
            NetworkRunner runner,
            PlayerRef player,
            NetworkInput input)
        {
        }

        public void OnDisconnectedFromServer(
            NetworkRunner runner,
            NetDisconnectReason reason)
        {
            Debug.Log($"[FusionSmoke] 与服务器断开连接：{reason}");
        }

        public void OnConnectRequest(
            NetworkRunner runner,
            NetworkRunnerCallbackArgs.ConnectRequest request,
            byte[] token)
        {
        }

        public void OnConnectFailed(
            NetworkRunner runner,
            NetAddress remoteAddress,
            NetConnectFailedReason reason)
        {
            Debug.LogError($"[FusionSmoke] 连接失败：{reason}");
        }

        public void OnUserSimulationMessage(
            NetworkRunner runner,
            SimulationMessagePtr message)
        {
        }

        public void OnSessionListUpdated(
            NetworkRunner runner,
            List<SessionInfo> sessionList)
        {
        }

        public void OnCustomAuthenticationResponse(
            NetworkRunner runner,
            Dictionary<string, object> data)
        {
        }

        public void OnHostMigration(
            NetworkRunner runner,
            HostMigrationToken hostMigrationToken)
        {
        }

        public void OnReliableDataReceived(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            ArraySegment<byte> data)
        {
        }

        public void OnReliableDataProgress(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            float progress)
        {
        }

        public void OnObjectExitAOI(
            NetworkRunner runner,
            NetworkObject obj,
            PlayerRef player)
        {
        }

        public void OnObjectEnterAOI(
            NetworkRunner runner,
            NetworkObject obj,
            PlayerRef player)
        {
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
        }

        public void OnSceneLoadStart(NetworkRunner runner)
        {
        }
    }
}
