#if UNITY_SERVER

using System;
using Fusion;
using Applications.Battle;
using Applications.Battle.Network.Fusion;
using Applications.Battle.Network.Protocol;
using Business.Battle;

namespace Server.Battle
{
    /// <summary>
    /// 服务器唯一的 BattleSession 宿主。
    /// UNITY_SERVER 之外的客户端构建不会编译这个服务器入口。
    /// </summary>
    public sealed class BattleFusionServerSimulation : SimulationBehaviour
    {
        private BattleSession _battleSession;
        private BattleFusionStateObject _networkState;
        private Func<byte, PlayerRef> _resolvePlayerRef;
        private Func<bool> _areBothPlayersBound;
        private PlayerRef _playerA = PlayerRef.None;
        private PlayerRef _playerB = PlayerRef.None;
        private int _simulationTick;
        private bool _simulationStartedLogged;
        private bool _resultAckCompletionLogged;
        private Action<BattleStateSnapshot> _onBothResultAcksReceived;

        public void InitializeServer(
            BattleSession battleSession,
            BattleFusionStateObject networkState,
            Func<byte, PlayerRef> resolvePlayerRef,
            Func<bool> areBothPlayersBound,
            Func<PlayerRef, byte> resolvePlayerSlot,
            Action<BattleStateSnapshot> onBothResultAcksReceived)
        {
            if (Runner == null || !Runner.IsServer)
            {
                return;
            }

            _battleSession = battleSession;
            _networkState = networkState;
            _resolvePlayerRef = resolvePlayerRef;
            _areBothPlayersBound = areBothPlayersBound;
            _onBothResultAcksReceived = onBothResultAcksReceived;
            _simulationStartedLogged = false;
            _resultAckCompletionLogged = false;

            _networkState.ConfigureServer(resolvePlayerSlot);
            _simulationTick = Runner.Tick.Raw;
            _networkState.WriteSnapshot(BattleStateSnapshot.CreateInitial(
                _simulationTick,
                BattleNetworkPhase.Waiting,
                _battleSession.PlayerState,
                _battleSession.OpponentState));
        }

        public override void FixedUpdateNetwork()
        {
            if (Runner == null
                || !Runner.IsServer
                || _battleSession == null
                || _networkState == null
                || _resolvePlayerRef == null
                || _areBothPlayersBound == null)
            {
                return;
            }

            RefreshPlayerRefs();

            if (_networkState.NetworkPhase == BattleNetworkPhase.Finished)
            {
                if (_networkState.AreBothResultAcksReceived
                    && !_resultAckCompletionLogged)
                {
                    _resultAckCompletionLogged = true;

                    // 双方都收到结算后，只通知上层结束流程一次。
                    _onBothResultAcksReceived?.Invoke(_networkState.ReadSnapshot());

                    UnityEngine.Debug.Log(
                        "[BattleFusion] 双方已确认战斗结果，BattleServer 进入结束等待状态。");
                }

                return;
            }

            if (_networkState.NetworkPhase == BattleNetworkPhase.Waiting)
            {
                if (_areBothPlayersBound())
                {
                    _networkState.SetNetworkPhase(BattleNetworkPhase.Preparing);
                    UnityEngine.Debug.Log("[BattleFusion] 双方已绑定，进入 Preparing。");
                }

                return;
            }

            if (_networkState.NetworkPhase == BattleNetworkPhase.Preparing)
            {
                if (_networkState.AreBothClientsReady)
                {
                    int startTick = Runner.Tick.Raw + 1;
                    _networkState.SetStartTick(startTick);
                    _networkState.SetNetworkPhase(BattleNetworkPhase.Running);
                    UnityEngine.Debug.Log(
                        $"[BattleFusion] 双方 Ready，进入 Running：startTick={startTick}");
                }

                return;
            }

            if (_networkState.NetworkPhase != BattleNetworkPhase.Running
                && _networkState.NetworkPhase != BattleNetworkPhase.Resolving)
            {
                return;
            }

            if (_networkState.NetworkPhase == BattleNetworkPhase.Running
                && Runner.Tick.Raw < _networkState.StartTick)
            {
                return;
            }

            BattleFusionInput playerInput = default;
            BattleFusionInput opponentInput = default;

            // Resolving 阶段不再接受新输入，但 BattleSession 仍需继续推进收尾动作。
            if (_networkState.NetworkPhase == BattleNetworkPhase.Running)
            {
                Runner.TryGetInputForPlayer(_playerA, out playerInput);
                Runner.TryGetInputForPlayer(_playerB, out opponentInput);
            }

            if (!_simulationStartedLogged)
            {
                _simulationStartedLogged = true;
                UnityEngine.Debug.Log(
                    $"[BattleFusion] 已越过 StartTick，开始推进 BattleSession：tick={Runner.Tick.Raw}");
            }

            BattleTickResult result = _battleSession.Tick(
                Runner.DeltaTime,
                playerInput.ToBattleInput(),
                opponentInput.ToBattleInput());

            _simulationTick = Runner.Tick.Raw;
            BattleNetworkPhase networkPhase = BattleNetworkPhase.Running;
            if (result.Phase == BattleSessionPhase.Resolving)
            {
                networkPhase = BattleNetworkPhase.Resolving;
            }
            else if (result.Phase == BattleSessionPhase.Finished)
            {
                networkPhase = BattleNetworkPhase.Finished;
            }

            BattleStateSnapshot snapshot =
                BattleStateSnapshot.FromResult(
                    _simulationTick,
                    networkPhase,
                    _networkState.StartTick,
                    result,
                    _battleSession.PlayerState,
                    _battleSession.OpponentState);

            _networkState.WriteSnapshot(snapshot);
        }

        private void RefreshPlayerRefs()
        {
            PlayerRef playerA = _resolvePlayerRef(1);
            PlayerRef playerB = _resolvePlayerRef(2);

            if (playerA != PlayerRef.None)
            {
                _playerA = playerA;
            }

            if (playerB != PlayerRef.None)
            {
                _playerB = playerB;
            }
        }
    }

    /// <summary>
    /// 持有一个玩家的 Fusion 输入权限，由服务器读取。
    /// </summary>
    public sealed class BattleFusionPlayerInput : NetworkBehaviour
    {
        public BattleInput ReadServerInput()
        {
            if (!HasStateAuthority)
            {
                return default;
            }

            if (!GetInput<BattleFusionInput>(
                    out BattleFusionInput networkInput))
            {
                // 当前约定：服务器本 Tick 没收到输入时使用空输入。
                return default;
            }

            return networkInput.ToBattleInput();
        }
    }
}

#endif
