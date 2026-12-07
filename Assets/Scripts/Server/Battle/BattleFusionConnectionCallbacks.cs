#if UNITY_SERVER

using System;
using System.Collections.Generic;
using System.Text;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using BattleControlProtocol;

namespace Server.Battle
{
    /// <summary>
    /// BattleServer 的 Fusion 连接校验回调。
    /// 负责校验 joinToken，并将 Fusion PlayerRef 绑定到 Player A 或 Player B。
    /// </summary>
    public sealed class BattleFusionConnectionCallbacks : INetworkRunnerCallbacks
    {
        private static readonly Encoding Utf8 =
            new UTF8Encoding(false, true);

        private readonly string _playerAToken;
        private readonly string _playerBToken;

        private readonly HashSet<byte> _reservedSlots =
            new HashSet<byte>();

        private readonly HashSet<byte> _usedSlots =
            new HashSet<byte>();

        private readonly HashSet<string> _reservedTokens =
            new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<PlayerRef, byte> _boundSlots =
            new Dictionary<PlayerRef, byte>();

        public BattleFusionConnectionCallbacks(BattleMatchSetup setup)
        {
            _playerAToken = setup.PlayerA.JoinToken;
            _playerBToken = setup.PlayerB.JoinToken;
        }

        public int BoundPlayerCount => _boundSlots.Count;

        public bool TryGetPlayerSlot(PlayerRef player, out byte playerSlot)
        {
            return _boundSlots.TryGetValue(player, out playerSlot);
        }

        public bool TryGetPlayerRef(byte playerSlot, out PlayerRef player)
        {
            foreach (KeyValuePair<PlayerRef, byte> pair in _boundSlots)
            {
                if (pair.Value == playerSlot)
                {
                    player = pair.Key;
                    return true;
                }
            }

            player = PlayerRef.None;
            return false;
        }

        public void OnConnectRequest(
            NetworkRunner runner,
            NetworkRunnerCallbackArgs.ConnectRequest request,
            byte[] token)
        {
            if (!TryResolveSlot(token, out byte playerSlot, out string joinToken))
            {
                Debug.LogWarning("[BattleFusion] 拒绝连接：joinToken 无效。");
                request.Refuse();
                return;
            }

            if (_usedSlots.Contains(playerSlot)
                || _reservedSlots.Contains(playerSlot)
                || _reservedTokens.Contains(joinToken))
            {
                Debug.LogWarning(
                    $"[BattleFusion] 拒绝连接：joinToken 重复使用或玩家槽位已占用，slot={playerSlot}");
                request.Refuse();
                return;
            }

            if (_usedSlots.Count + _reservedSlots.Count >= 2)
            {
                Debug.LogWarning("[BattleFusion] 拒绝连接：Fusion 房间已满。");
                request.Refuse();
                return;
            }

            _reservedSlots.Add(playerSlot);
            _reservedTokens.Add(joinToken);

            request.Accept();

            Debug.Log(
                $"[BattleFusion] Fusion 连接请求校验成功，等待加入：slot={playerSlot}");
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            byte[] token = runner.GetPlayerConnectionToken(player);

            if (!TryResolveSlot(token, out byte playerSlot, out string joinToken))
            {
                Debug.LogError(
                    $"[BattleFusion] PlayerJoined 无法解析 joinToken：player={player}");
                return;
            }

            _reservedSlots.Remove(playerSlot);
            _reservedTokens.Remove(joinToken);

            if (_usedSlots.Contains(playerSlot))
            {
                Debug.LogError(
                    $"[BattleFusion] PlayerJoined 槽位重复绑定：player={player}，slot={playerSlot}");
                return;
            }

            _usedSlots.Add(playerSlot);
            _boundSlots[player] = playerSlot;

            Debug.Log(
                $"[BattleFusion] Fusion 玩家加入成功：player={player}，slot={playerSlot}");
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (_boundSlots.TryGetValue(player, out byte playerSlot))
            {
                _boundSlots.Remove(player);
                _usedSlots.Remove(playerSlot);

                Debug.Log(
                    $"[BattleFusion] Fusion 玩家离开：player={player}，slot={playerSlot}");
                return;
            }

            Debug.LogWarning(
                $"[BattleFusion] Fusion 玩家离开，但没有找到槽位绑定：player={player}");
        }

        private bool TryResolveSlot(
            byte[] tokenBytes,
            out byte playerSlot,
            out string joinToken)
        {
            playerSlot = 0;
            joinToken = string.Empty;

            if (tokenBytes == null || tokenBytes.Length == 0)
            {
                return false;
            }

            try
            {
                joinToken = Utf8.GetString(tokenBytes);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }

            if (string.Equals(
                    joinToken,
                    _playerAToken,
                    StringComparison.Ordinal))
            {
                playerSlot = 1;
                return true;
            }

            if (string.Equals(
                    joinToken,
                    _playerBToken,
                    StringComparison.Ordinal))
            {
                playerSlot = 2;
                return true;
            }

            return false;
        }

        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }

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

#endif
