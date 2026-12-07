#if UNITY_SERVER

using System;
using BattleControlProtocol;
using Applications.Battle;
using Applications.Battle.Network.Protocol;
using Business.Battle;
using Data.Config;
using UnityEngine;

namespace Server.Battle
{
    /// <summary>
    /// BattleServer 的启动入口。
    /// 负责建立 GameServer 控制连接、创建 BattleSession 和 Fusion 房间。
    /// </summary>
    public sealed class BattleServerBootstrap : MonoBehaviour
    {
        private const int DefaultControlPort = 8890;

        private BattleControlClient _controlClient;
        private string _matchId;
        private BattleMatchSetup _matchSetup;
        private bool _hasMatchSetup;
        private BattleFusionRoomHost _roomHost;
        private bool _roomStartRequested;
        private string _serverInstanceId;
        private BattleSession _battleSession;
        private bool _fusionRoomCreated;
        private bool _battleSessionInitialized;
        private bool _battleServerReadySent;
        private bool _battleFinishSent;
        private bool _battleFinishAckReceived;

        public bool HasMatchSetup => _hasMatchSetup;
        public BattleMatchSetup CurrentMatchSetup => _matchSetup;

        private void Start()
        {
            if (!TryReadOptions(
                    out string endpoint,
                    out int port,
                    out string matchId,
                    out string serverInstanceId,
                    out string controlToken))
            {
                Debug.LogError("[BattleControl] BattleServer 启动参数不完整");
                return;
            }

            _controlClient = new BattleControlClient();
            _matchId = matchId;
            _serverInstanceId = serverInstanceId;

            ControlHello hello = new ControlHello(
                BattleControlMessageId.CurrentProtocolVersion,
                matchId,
                serverInstanceId,
                controlToken);

            _controlClient.TrySendControlHello(endpoint, port, hello);
        }

        private void Update()
        {
            if (_controlClient == null)
            {
                return;
            }

            while (_controlClient.TryDequeueMessage(
                out ushort messageId,
                out byte[] body))
            {
                if (messageId == BattleControlMessageId.BattleFinishAck)
                {
                    HandleBattleFinishAck(body);
                    continue;
                }

                if (messageId != BattleControlMessageId.BattleMatchSetup)
                {
                    Debug.LogWarning($"[BattleControl] 忽略未知控制消息：{messageId}");
                    continue;
                }

                try
                {
                    BattleMatchSetup setup =
                        BattleControlCodec.DecodeBattleMatchSetup(body);

                    ValidateMatchSetup(setup);

                    if (_roomStartRequested)
                    {
                        Debug.LogWarning("[BattleControl] 已经请求过创建 Fusion 房间，忽略重复的 BattleMatchSetup。");
                        continue;
                    }

                    _matchSetup = setup;
                    _hasMatchSetup = true;
                    _roomStartRequested = true;

                    Debug.Log(
                        $"[BattleControl] BattleMatchSetup 接收成功：matchId={setup.MatchId}，" +
                        $"roomId={setup.RoomId}，playerA={setup.PlayerA.PlayerId}，" +
                        $"playerB={setup.PlayerB.PlayerId}");

                    StartFusionRoom(setup);
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        $"[BattleControl] BattleMatchSetup 解码或校验失败：{ex.Message}");
                }
            }
        }

        private async void StartFusionRoom(BattleMatchSetup setup)
        {
            if (!TryInitializeBattleSession(setup))
            {
                return;
            }

            _roomHost = new BattleFusionRoomHost();
            _roomHost.BothResultAcksReceived += HandleBothResultAcksReceived;
            bool started = await _roomHost.StartAsync(setup.RoomId, setup);

            if (!started)
            {
                Debug.LogError(
                    $"[BattleFusion] Fusion 房间创建失败：matchId={setup.MatchId}，roomId={setup.RoomId}");
                return;
            }

            Debug.Log(
                $"[BattleFusion] Fusion 房间创建成功：matchId={setup.MatchId}，roomId={setup.RoomId}");

            _fusionRoomCreated = true;
            _roomHost.InitializeBattleSession(_battleSession);
            TrySendBattleServerReady();
        }

        /// <summary>
        /// BattleServer 使用自身构建资源加载权威配置并创建唯一 BattleSession。
        /// 这里只组装运行时定义，不让 BattleSession 依赖配置模块或 Fusion。
        /// </summary>
        private bool TryInitializeBattleSession(BattleMatchSetup setup)
        {
            try
            {
                ConfigManager.Instance.Init();
                if (!ConfigManager.Instance.IsInitialized)
                {
                    Debug.LogError("[BattleServer] 配置初始化失败，不能创建 BattleSession");
                    return false;
                }

                if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                        setup.PlayerA.CharacterId,
                        out CharacterDefinition playerDefinition,
                        out string error))
                {
                    Debug.LogError($"[BattleServer] Player A 配置组装失败：{error}");
                    return false;
                }

                if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                        setup.PlayerB.CharacterId,
                        out CharacterDefinition opponentDefinition,
                        out error))
                {
                    Debug.LogError($"[BattleServer] Player B 配置组装失败：{error}");
                    return false;
                }

                if (!BattleDefinitionAssembler.TryCreateAirborneHurtPhaseTimingDefinition(
                        out AirborneHurtPhaseTimingDefinition hurtTiming,
                        out error))
                {
                    Debug.LogError($"[BattleServer] 空中受击配置组装失败：{error}");
                    return false;
                }

                if (!BattleDefinitionAssembler.TryCreateSubstitutionRuleDefinition(
                        out SubstitutionRuleDefinition substitutionRules,
                        out error))
                {
                    Debug.LogError($"[BattleServer] 替身配置组装失败：{error}");
                    return false;
                }

                Applications.Battle.BattleParticipantSetup playerSetup =
                    new Applications.Battle.BattleParticipantSetup(
                    1, playerDefinition, 0f, 0f, 0f, 1);
                Applications.Battle.BattleParticipantSetup opponentSetup =
                    new Applications.Battle.BattleParticipantSetup(
                    2, opponentDefinition, 4f, 0f, 0f, -1);

                _battleSession = BattleSessionFactory.Create(
                    10f, -16f, 16f, -3.5f, 2.5f,
                    playerSetup, opponentSetup, -30f,
                    hurtTiming, substitutionRules: substitutionRules);
                _battleSession.StartBattle();
                _battleSessionInitialized = true;

                Debug.Log($"[BattleServer] BattleSession 创建成功：matchId={setup.MatchId}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleServer] BattleSession 创建异常：{ex.Message}");
                return false;
            }
        }

        private void HandleBothResultAcksReceived(BattleStateSnapshot snapshot)
        {
            if (_battleFinishSent || !_hasMatchSetup || _controlClient == null)
            {
                return;
            }

            BattleFinish finish = new BattleFinish(
                BattleControlMessageId.CurrentProtocolVersion,
                _matchSetup.MatchId,
                _matchSetup.RoomId,
                _serverInstanceId,
                (int)snapshot.Outcome,
                snapshot.SimulationTick);

            byte[] body = BattleControlCodec.EncodeBattleFinish(finish);
            if (!_controlClient.TrySendControlMessage(
                    BattleControlMessageId.BattleFinish,
                    body))
            {
                Debug.LogError(
                    $"[BattleControl] BattleFinish 发送失败：matchId={finish.MatchId}");
                return;
            }

            _battleFinishSent = true;
            Debug.Log(
                $"[BattleControl] BattleFinish 已发送：matchId={finish.MatchId}，tick={finish.SimulationTick}");
        }

        private void HandleBattleFinishAck(byte[] body)
        {
            try
            {
                BattleFinishAck ack = BattleControlCodec.DecodeBattleFinishAck(body);

                if (ack.ProtocolVersion != BattleControlMessageId.CurrentProtocolVersion
                    || !string.Equals(ack.MatchId, _matchSetup.MatchId, StringComparison.Ordinal)
                    || !string.Equals(ack.RoomId, _matchSetup.RoomId, StringComparison.Ordinal)
                    || !string.Equals(ack.ServerInstanceId, _serverInstanceId, StringComparison.Ordinal))
                {
                    Debug.LogError("[BattleControl] BattleFinishAck 校验失败");
                    return;
                }

                if (!ack.Accepted)
                {
                    Debug.LogError(
                        $"[BattleControl] GameServer 未接受 BattleFinish：matchId={ack.MatchId}");
                    return;
                }

                if (!_battleFinishSent || _battleFinishAckReceived)
                {
                    Debug.LogWarning("[BattleControl] 忽略时机不正确或重复的 BattleFinishAck");
                    return;
                }

                _battleFinishAckReceived = true;
                Debug.Log(
                    $"[BattleControl] BattleFinishAck 已收到：matchId={ack.MatchId}");
                ShutdownAfterBattleFinish();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleControl] BattleFinishAck 解码失败：{ex.Message}");
            }
        }

        private void ShutdownAfterBattleFinish()
        {
            Debug.Log("[BattleServer] GameServer 已确认战斗结束，准备关闭 Fusion Runner 并退出进程");
            _roomHost?.Dispose();
            _controlClient?.Dispose();
            _battleSession?.EndBattle();
            _battleSession = null;
            Application.Quit();
        }

        private void TrySendBattleServerReady()
        {
            if (_battleServerReadySent
                || !_fusionRoomCreated
                || !_battleSessionInitialized
                || !_hasMatchSetup)
            {
                return;
            }

            BattleServerReady ready = new BattleServerReady(
                BattleControlMessageId.CurrentProtocolVersion,
                _matchSetup.MatchId,
                _matchSetup.RoomId,
                _serverInstanceId);

            byte[] body = BattleControlCodec.EncodeBattleServerReady(ready);
            if (!_controlClient.TrySendControlMessage(
                    BattleControlMessageId.BattleServerReady,
                    body))
            {
                Debug.LogError(
                    $"[BattleControl] BattleServerReady 发送失败：matchId={_matchSetup.MatchId}");
                return;
            }

            _battleServerReadySent = true;
            Debug.Log(
                $"[BattleControl] BattleServerReady 已发送：matchId={_matchSetup.MatchId}，" +
                $"roomId={_matchSetup.RoomId}");
        }

        private void ValidateMatchSetup(BattleMatchSetup setup)
        {
            if (setup.ProtocolVersion != BattleControlMessageId.CurrentProtocolVersion)
            {
                throw new InvalidOperationException(
                    $"BattleMatchSetup 协议版本不支持：{setup.ProtocolVersion}");
            }

            if (!string.Equals(setup.MatchId, _matchId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("BattleMatchSetup 的 matchId 不匹配");
            }

            if (string.IsNullOrWhiteSpace(setup.RoomId)
                || string.IsNullOrWhiteSpace(setup.PlayerA.PlayerId)
                || string.IsNullOrWhiteSpace(setup.PlayerB.PlayerId)
                || string.IsNullOrWhiteSpace(setup.PlayerA.JoinToken)
                || string.IsNullOrWhiteSpace(setup.PlayerB.JoinToken))
            {
                throw new InvalidOperationException(
                    "BattleMatchSetup 缺少房间、玩家身份或 joinToken");
            }

            if (setup.PlayerA.CharacterId != 1
                || setup.PlayerB.CharacterId != 1)
            {
                throw new InvalidOperationException(
                    "当前阶段只允许使用 characterId=1");
            }

            if (string.Equals(
                    setup.PlayerA.JoinToken,
                    setup.PlayerB.JoinToken,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Player A 和 Player B 不能使用相同的 joinToken");
            }
        }

        private static bool TryReadOptions(
            out string endpoint,
            out int port,
            out string matchId,
            out string serverInstanceId,
            out string controlToken)
        {
            endpoint = ReadArgument("controlEndpoint") ?? "127.0.0.1";
            port = ReadIntArgument("controlPort", DefaultControlPort);
            matchId = ReadArgument("matchId");
            serverInstanceId = ReadArgument("serverInstanceId");
            controlToken = ReadArgument("controlToken");

            return port > 0
                && port <= ushort.MaxValue
                && !string.IsNullOrWhiteSpace(matchId)
                && !string.IsNullOrWhiteSpace(serverInstanceId)
                && !string.IsNullOrWhiteSpace(controlToken);
        }

        private static string ReadArgument(string name)
        {
            string prefix = $"--{name}=";
            string[] args = Environment.GetCommandLineArgs();

            foreach (string arg in args)
            {
                if (arg.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return arg.Substring(prefix.Length);
                }
            }

            return null;
        }

        private static int ReadIntArgument(string name, int defaultValue)
        {
            string value = ReadArgument(name);
            return int.TryParse(value, out int result) ? result : defaultValue;
        }

        private void OnDestroy()
        {
            _roomHost?.Dispose();
            _controlClient?.Dispose();
            _battleSession?.EndBattle();
            _battleSession = null;
        }
    }
}

#endif

#if !UNITY_SERVER

using UnityEngine;

namespace Server.Battle
{
    /// <summary>
    /// 客户端和 Unity 编辑器中的占位类型。
    /// 服务器实现只在 UNITY_SERVER 构建中编译，避免 Server.unity 的脚本引用变成 Missing。
    /// </summary>
    public sealed class BattleServerBootstrap : MonoBehaviour
    {
    }
}

#endif
