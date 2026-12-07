using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using Applications.Battle.Network.Fusion;
using Business.Battle;
using Presentation.Inputs;

namespace Presentation.BattlePresentation.Network
{
    /// <summary>
    /// 客户端输入到 Fusion 的适配器。
    /// 它只提交本地输入，不创建或运行 BattleSession。
    /// </summary>
    public sealed class BattleFusionInputCallbacks : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField]
        private PlayerInputController _inputController;

        private NetworkRunner _runner;

        private void Awake()
        {
            _runner = GetComponent<NetworkRunner>();

            if (_runner == null)
            {
                Debug.LogError("[BattleFusion] 当前对象上没有 NetworkRunner。");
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

        public void BindInputController(PlayerInputController inputController)
        {
            _inputController = inputController;
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            BattleInput inputData = _inputController == null
                ? default
                : _inputController.ConsumeInput();

            input.Set(BattleFusionInput.FromBattleInput(inputData));
            NetworkDiagnosticsTelemetry.RecordInputSubmitted();
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }

        public void OnInputMissing(
            NetworkRunner runner,
            PlayerRef player,
            NetworkInput input)
        {
            NetworkDiagnosticsTelemetry.RecordInputMissing();
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }

        public void OnConnectRequest(
            NetworkRunner runner,
            NetworkRunnerCallbackArgs.ConnectRequest request,
            byte[] token) { }

        public void OnConnectFailed(
            NetworkRunner runner,
            NetAddress remoteAddress,
            NetConnectFailedReason reason) { }

        public void OnUserSimulationMessage(
            NetworkRunner runner,
            SimulationMessagePtr message) { }

        public void OnSessionListUpdated(
            NetworkRunner runner,
            List<SessionInfo> sessionList) { }

        public void OnCustomAuthenticationResponse(
            NetworkRunner runner,
            Dictionary<string, object> data) { }

        public void OnHostMigration(
            NetworkRunner runner,
            HostMigrationToken hostMigrationToken) { }

        public void OnReliableDataReceived(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            ArraySegment<byte> data) { }

        public void OnReliableDataProgress(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            float progress) { }

        public void OnObjectExitAOI(
            NetworkRunner runner,
            NetworkObject obj,
            PlayerRef player) { }

        public void OnObjectEnterAOI(
            NetworkRunner runner,
            NetworkObject obj,
            PlayerRef player) { }

        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
