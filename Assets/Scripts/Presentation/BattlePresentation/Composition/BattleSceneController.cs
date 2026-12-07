using UnityEngine;
using TMPro;
using Applications.Battle;
using Business.Battle;
using Presentation.Inputs;
using Presentation.BattlePresentation.Composition;
using Infrastructure.Common;
using Applications.Procedure;
using Data.CommonData;
using Infrastructure.EventSystem;
using Presentation.UI;
using Applications.Battle.Network.Fusion;
using Applications.Battle.Network.Protocol;
using Presentation.BattlePresentation.Network;
namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 战斗场景根控制器 - 表现层场景编排
    /// 职责：组装业务实例、注入配置、驱动会话步进、管理场景生命周期
    /// 挂载：场景根节点 BattleRoot
    /// </summary>
    public class BattleSceneController : MonoBehaviour
    {
        [Header("玩家配置（场景级，注入逻辑层）")]
        public float playerMoveSpeed = 10f;
        public float xMin = -16f;
        public float xMax = 16f;
        public float zMin = -3.5f;
        public float zMax = 2.5f;
        // 基础击飞使用的战斗重力，必须为负数。
        public float battleGravity = -30f;

        [Header("场景表现对象引用")]
        public PlayerInputController inputController;
        public PlayerInputController opponentInputController;

        public CharacterView playerView;
        public CharacterView opponentView;

        public CharacterCursorView playerCursorView;
        public CharacterCursorView opponentCursorView;

        public BattleCameraController battleCameraController;
        
        //这里直接持有战斗UI不会和UImanager冲突吗？按理来说不是UImanager管理battleHUD的初始化也好销毁也好吗？
        //如果这里的意思是要我手动在inspector里移进去，那是做不到的，因为UImanager管理整个UI界面的产生与销毁，battleHUD一开始都不存在
        [Header("战斗 HUD")]

        [Header("网络诊断")]
        [SerializeField] private TMP_FontAsset networkDiagnosticsFont;

        [Header("战斗框调试")]
        [SerializeField] private BattleBoxDebugView playerBoxDebugView;
        [SerializeField] private BattleBoxDebugView opponentBoxDebugView;
        [SerializeField] private bool logHitEvents = true;

        // 战斗会话实例
        private BattleSession _battleSession;

        // 终局完成后停止继续调用 BattleSession.Tick。
        private bool _battleSimulationComplete;

        private bool _isNetworkBattle;

        private BattleFusionStateObject _networkStateObject;
        private BattleState _networkP1State;
        private BattleState _networkP2State;
        private BattleState _networkSelfState;
        private BattleState _networkOpponentState;
        private byte _networkPlayerSlot;
        private bool _networkPresentationInitialized;
        private bool _networkClientReadySent;
        // 记录是否已经完成一次网络战斗开始条件，避免重复通知加载页。
        private bool _networkInputUnlocked;
        private string _networkMatchId;
        // 防止同一个 Finished 快照重复打开结算页面。
        private bool _networkFinishedHandled;
        // 防止同一个网络结算重复发送 ResultAck。
        private bool _networkResultAckSent;
        // Fusion Runner 关闭后停止读取已经失效的网络对象。
        private bool _networkSnapshotConsumptionStopped;

        // 表现层只在这里统一采样逻辑位置，避免角色、光圈和相机各自读取不同时间点的数据。
        private readonly BattleRenderPositionBuffer _playerRenderPosition =
            new BattleRenderPositionBuffer();
        private readonly BattleRenderPositionBuffer _opponentRenderPosition =
            new BattleRenderPositionBuffer();
        private readonly BattleRenderPositionBuffer _networkP1RenderPosition =
            new BattleRenderPositionBuffer();
        private readonly BattleRenderPositionBuffer _networkP2RenderPosition =
            new BattleRenderPositionBuffer();
        private readonly BattleFusionRenderPositionReader _networkRenderPositionReader =
            new BattleFusionRenderPositionReader();
        private int _lastNetworkRenderTick = -1;
        private bool _hasNetworkSnapshotTransition;
        private bool _hasNetworkFusionRenderPosition;
        private Vector3 _networkFusionP1RenderPosition;
        private Vector3 _networkFusionP2RenderPosition;

        // 保存已经确定的最终结果，供后续结算表现或事件通知使用。
        private BattleOutcome _finalBattleOutcome = BattleOutcome.Ongoing;
        
        private void Awake()
        {
            EventBus.Subscribe<ProcedureStateChangedEvent>(this, OnProcedureStateChanged);

            LogUtils.Info("[BattleSceneController] 已等待 ProcedureBattle 提供战斗上下文。");
        }

        private void Start()
        {
            // 兼容流程事件已经发布后，场景控制器才执行 Start 的情况。
            TryInitializeFromCurrentProcedure();
        }
        private void OnProcedureStateChanged(ProcedureStateChangedEvent evt)
        {
            if (evt.NewState != ProcedureType.Battle)
            {
                return;
            }
            BattleContext battleContext = evt.Context as BattleContext;
            if (battleContext == null)
            {
                LogUtils.Error("[BattleSceneController] 流程进入 Battle，但上下文不是 BattleContext。");
                    return;
            }
             InitializeBattleInstance(battleContext);
        }
        private void TryInitializeFromCurrentProcedure()
        {
             if (ProcedureManager.Instance == null || !ProcedureManager.Instance.IsInState(ProcedureType.Battle))
                return;
             BattleContext battleContext = ProcedureManager.Instance.CurrentContext as BattleContext;
            if (battleContext == null)
            {
                LogUtils.Error("[BattleSceneController] 当前已处于 Battle，但找不到 BattleContext。");
                return;
            }
            InitializeBattleInstance(battleContext);
        }
        /// <summary>
        /// 初始化战斗实例：创建状态、逻辑、会话，完成依赖注入
        /// </summary>
        private void InitializeBattleInstance(BattleContext context)
        {
            if (_battleSession != null)
            {
                return;
            }

            _isNetworkBattle = context.IsNetworkBattle;

            if (_isNetworkBattle)
            {
                InitializeNetworkBattleScene(context);
                return;
            }

            CharacterDefinition playerDefinition;
            CharacterDefinition opponentDefinition;
            CharacterAnimationDefinition playerAnimationDefinition;
            CharacterAnimationDefinition opponentAnimationDefinition;
            string error;
            if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                    context.PlayerCharacterId,
                    out playerDefinition,
                    out error))
            {       
                LogUtils.Error($"[BattleSceneController] 玩家角色配置组装失败：{error}");
                enabled = false;
                return;
            }
            if (!CharacterAnimationDefinitionAssembler.TryCreateCharacterAnimationDefinition(
                    context.PlayerCharacterId,
                    out playerAnimationDefinition,
                    out error))
            {
                LogUtils.Error($"[BattleSceneController] 玩家角色动画配置组装失败：{error}");
                enabled = false;
                return;
            }
            if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                    context.OpponentCharacterId,
                    out opponentDefinition,
                    out error))
            {
                LogUtils.Error($"[BattleSceneController] 对手角色配置组装失败：{error}");
                enabled = false;
                return;
            }
            if (!CharacterAnimationDefinitionAssembler.TryCreateCharacterAnimationDefinition(
                    context.OpponentCharacterId,
                    out opponentAnimationDefinition,
                    out error))
            {
                LogUtils.Error($"[BattleSceneController] 对手角色动画配置组装失败：{error}");
                enabled = false;
                return;
            }
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming;
            if (!BattleDefinitionAssembler.TryCreateAirborneHurtPhaseTimingDefinition(
                    out airborneHurtPhaseTiming,
                    out error))
            {
                LogUtils.Error($"[BattleSceneController] 空中受击阶段配置组装失败：{error}");
                enabled = false;
                return;
            }

            SubstitutionRuleDefinition substitutionRules;
            if (!BattleDefinitionAssembler.TryCreateSubstitutionRuleDefinition(
                    out substitutionRules,
                    out error))
            {
                LogUtils.Error($"[BattleSceneController] 替身配置组装失败：{error}");
                enabled = false;
                return;
            }

           BattleParticipantSetup playerSetup = new BattleParticipantSetup(
                                                    id: 1,
                                                    definition: playerDefinition,
                                                    spawnX: context.PlayerSpawnX,
                                                    spawnY: context.PlayerSpawnY,
                                                    spawnZ: context.PlayerSpawnZ,
                                                    facingDirection: 1);
            
            BattleParticipantSetup opponentSetup =new BattleParticipantSetup(
                                                    id: 2,
                                                    definition: opponentDefinition,
                                                    spawnX: context.OpponentSpawnX,
                                                    spawnY: context.OpponentSpawnY,
                                                    spawnZ: context.OpponentSpawnZ,
                                                    facingDirection: -1);

            _battleSimulationComplete = false;
            _finalBattleOutcome = BattleOutcome.Ongoing;

            _battleSession = BattleSessionFactory.Create(
                moveSpeed: playerMoveSpeed,
                xMin: xMin,
                xMax: xMax,
                zMin: zMin,
                zMax: zMax,
                playerSetup: playerSetup,
                opponentSetup: opponentSetup,
                gravity: battleGravity,
                airborneHurtPhaseTiming: airborneHurtPhaseTiming,
                substitutionRules: substitutionRules);
            _battleSession.StartBattle();

            _playerRenderPosition.Reset(
                GetStatePosition(_battleSession.PlayerState),
                Time.time);
            _opponentRenderPosition.Reset(
                GetStatePosition(_battleSession.OpponentState),
                Time.time);

            playerView.BindState(
                _battleSession.PlayerState,
                playerAnimationDefinition);
            opponentView.BindState(
                _battleSession.OpponentState,
                opponentAnimationDefinition);
            OpenBattleHUD();

            playerBoxDebugView?.BindState(_battleSession.PlayerState, playerDefinition);
            opponentBoxDebugView?.BindState(_battleSession.OpponentState, opponentDefinition);

            playerCursorView.BindState(_battleSession.PlayerState);
            opponentCursorView.BindState(_battleSession.OpponentState);

            battleCameraController.BindState(_battleSession.PlayerState);

            LogUtils.Info("[BattleSceneController] 正式战斗实例初始化完成。");
        }

        private void InitializeNetworkBattleScene(BattleContext context)
        {
            _networkPlayerSlot = context.PlayerSlot;
            _networkMatchId = context.MatchId;
            NetworkDiagnosticsTelemetry.Reset();
            NetworkDiagnosticsOverlay.Create(transform, networkDiagnosticsFont);
            _networkPresentationInitialized = false;
            _networkClientReadySent = false;
            _networkInputUnlocked = false;
            _networkFinishedHandled = false;
            _networkResultAckSent = false;
            _networkSnapshotConsumptionStopped = false;

            // 网络战斗开始前，输入由服务器的 StartTick 控制，因此先冻结本地输入。
            if (inputController != null)
            {
                inputController.enabled = false;
            }

            if (opponentInputController != null)
            {
                opponentInputController.enabled = false;
            }

            _battleSimulationComplete = false;
            _finalBattleOutcome = BattleOutcome.Ongoing;

            LogUtils.Info(
                $"[BattleSceneController] 网络战斗场景已进入，输入保持冻结：" +
                $"matchId={context.MatchId}，slot={context.PlayerSlot}");
        }

        private void Update()
        {
            if (!_isNetworkBattle)
            {
                return;
            }

            UpdateNetworkDiagnostics();
            TryInitializeNetworkPresentation();
            ConsumeNetworkSnapshot();
            TryHandleNetworkBattleFinished();
            TrySendNetworkResultAck();
            TrySendNetworkClientReady();
            UpdateNetworkInputGate();
        }

        private void UpdateNetworkDiagnostics()
        {
            if (!_networkPresentationInitialized
                || !TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                NetworkDiagnosticsTelemetry.RecordRunnerState(false, -1);
                return;
            }

            NetworkDiagnosticsTelemetry.RecordRunnerState(
                stateObject.Runner != null && stateObject.Runner.IsRunning,
                stateObject.Runner != null ? stateObject.Runner.Tick.Raw : -1);
        }

        private void TryInitializeNetworkPresentation()
        {
            if (_networkPresentationInitialized
                || _networkSnapshotConsumptionStopped)
            {
                return;
            }

            BattleFusionStateObject stateObject =
                FindObjectOfType<BattleFusionStateObject>();

            if (!IsNetworkStateObjectReady(stateObject))
            {
                return;
            }

            BattleStateSnapshot initialSnapshot = stateObject.ReadSnapshot();
            if (initialSnapshot.Player.Id == 0
                || initialSnapshot.Opponent.Id == 0)
            {
                return;
            }

            BattleContext context =
                ProcedureManager.Instance.CurrentContext as BattleContext;

            if (context == null)
            {
                LogUtils.Error(
                    "[BattleSceneController] 网络战斗缺少 BattleContext。");
                return;
            }

            CharacterDefinition playerDefinition;
            CharacterDefinition opponentDefinition;
            CharacterAnimationDefinition playerAnimationDefinition;
            CharacterAnimationDefinition opponentAnimationDefinition;
            string error;

            if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                    context.PlayerCharacterId,
                    out playerDefinition,
                    out error))
            {
                LogUtils.Error(
                    $"[BattleSceneController] 玩家表现配置加载失败：{error}");
                return;
            }

            if (!BattleDefinitionAssembler.TryCreateCharacterDefinition(
                    context.OpponentCharacterId,
                    out opponentDefinition,
                    out error))
            {
                LogUtils.Error(
                    $"[BattleSceneController] 对手表现配置加载失败：{error}");
                return;
            }

            if (!CharacterAnimationDefinitionAssembler
                    .TryCreateCharacterAnimationDefinition(
                        context.PlayerCharacterId,
                        out playerAnimationDefinition,
                        out error))
            {
                LogUtils.Error(
                    $"[BattleSceneController] 玩家动画配置加载失败：{error}");
                return;
            }

            if (!CharacterAnimationDefinitionAssembler
                    .TryCreateCharacterAnimationDefinition(
                        context.OpponentCharacterId,
                        out opponentAnimationDefinition,
                        out error))
            {
                LogUtils.Error(
                    $"[BattleSceneController] 对手动画配置加载失败：{error}");
                return;
            }

            _networkStateObject = stateObject;
            _networkP1State = new BattleState();
            _networkP2State = new BattleState();

            BattleFusionInputCallbacks inputCallbacks =
                FindObjectOfType<BattleFusionInputCallbacks>();

            if (inputCallbacks != null)
            {
                inputCallbacks.BindInputController(inputController);
            }

            ApplyNetworkSnapshot(initialSnapshot);

            float initialNetworkTime = stateObject.Runner.RemoteRenderTime;
            _networkP1RenderPosition.Reset(
                GetStatePosition(_networkP1State),
                initialNetworkTime);
            _networkP2RenderPosition.Reset(
                GetStatePosition(_networkP2State),
                initialNetworkTime);
            _lastNetworkRenderTick = initialSnapshot.SimulationTick;
            _hasNetworkSnapshotTransition = false;
            _hasNetworkFusionRenderPosition = false;

            CharacterAnimationDefinition selfAnimationDefinition =
                _networkPlayerSlot == 1
                    ? playerAnimationDefinition
                    : opponentAnimationDefinition;

            CharacterAnimationDefinition remoteAnimationDefinition =
                _networkPlayerSlot == 1
                    ? opponentAnimationDefinition
                    : playerAnimationDefinition;

            CharacterDefinition selfDefinition =
                _networkPlayerSlot == 1
                    ? playerDefinition
                    : opponentDefinition;

            CharacterDefinition remoteDefinition =
                _networkPlayerSlot == 1
                    ? opponentDefinition
                    : playerDefinition;

            playerView.BindState(
                _networkSelfState,
                selfAnimationDefinition);

            opponentView.BindState(
                _networkOpponentState,
                remoteAnimationDefinition);

            playerCursorView.BindState(_networkSelfState);
            opponentCursorView.BindState(_networkOpponentState);

            playerBoxDebugView?.BindState(
                _networkSelfState,
                selfDefinition);

            opponentBoxDebugView?.BindState(
                _networkOpponentState,
                remoteDefinition);

            // 相机绑定客户端自己的状态，而不是固定绑定 PlayerA。
            battleCameraController.BindState(_networkSelfState);

            OpenBattleHUD();

            _networkPresentationInitialized = true;

            LogUtils.Info(
                $"[BattleSceneController] 网络表现层初始化完成：slot={_networkPlayerSlot}");
        }

        private void ConsumeNetworkSnapshot()
        {
            if (!_networkPresentationInitialized
                || !TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                return;
            }

            BattleStateSnapshot snapshot = stateObject.ReadSnapshot();

            NetworkDiagnosticsTelemetry.RecordSnapshot(
                snapshot.SimulationTick,
                snapshot.Phase,
                stateObject.Runner.Tick.Raw,
                Time.realtimeSinceStartup);

            ApplyNetworkSnapshot(snapshot);
        }

        private void ApplyNetworkSnapshot(BattleStateSnapshot snapshot)
        {
            if (_networkP1State == null
                || _networkP2State == null)
            {
                return;
            }

            BattleSnapshotStateAdapter.Apply(
                _networkP1State,
                snapshot.Player);

            BattleSnapshotStateAdapter.Apply(
                _networkP2State,
                snapshot.Opponent);

            if (_networkPresentationInitialized
                && snapshot.SimulationTick != _lastNetworkRenderTick
                && _networkStateObject != null
                && _networkStateObject.Runner != null)
            {
                float snapshotTime = _networkStateObject.Runner.RemoteRenderTime;
                float snapshotInterval = _hasNetworkSnapshotTransition
                    ? (snapshot.SimulationTick - _lastNetworkRenderTick)
                        * _networkStateObject.Runner.DeltaTime
                    : _networkStateObject.Runner.DeltaTime;

                if (snapshotInterval <= 0f)
                {
                    snapshotInterval = _networkStateObject.Runner.DeltaTime;
                }

                _networkP1RenderPosition.Push(
                    GetStatePosition(_networkP1State),
                    snapshotTime,
                    snapshotInterval);
                _networkP2RenderPosition.Push(
                    GetStatePosition(_networkP2State),
                    snapshotTime,
                    snapshotInterval);
                _lastNetworkRenderTick = snapshot.SimulationTick;
                _hasNetworkSnapshotTransition = true;
            }

            if (_networkPlayerSlot == 1)
            {
                _networkSelfState = _networkP1State;
                _networkOpponentState = _networkP2State;
            }
            else if (_networkPlayerSlot == 2)
            {
                _networkSelfState = _networkP2State;
                _networkOpponentState = _networkP1State;
            }
        }

        private void TrySendNetworkClientReady()
        {
            if (!_networkPresentationInitialized
                || _networkClientReadySent
                || !TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                return;
            }

            if (stateObject.NetworkPhase
                != BattleNetworkPhase.Preparing)
            {
                return;
            }

            // 角色、动画、HUD、相机和初始快照都准备好后才发送 Ready。
            stateObject.RPC_ClientReady();
            _networkClientReadySent = true;

            LogUtils.Info(
                "[BattleSceneController] 网络表现层准备完成，已发送 ClientReady。");
        }

        private void TryHandleNetworkBattleFinished()
        {
            if (!_isNetworkBattle
                || !_networkPresentationInitialized
                || _networkFinishedHandled
                || !TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                return;
            }

            BattleStateSnapshot snapshot = stateObject.ReadSnapshot();
            if (snapshot.Phase != BattleNetworkPhase.Finished)
            {
                return;
            }

            if (UIManager.Instance == null)
            {
                LogUtils.Error(
                    "[BattleSceneController] 网络战斗已 Finished，但 UIManager 尚未初始化。");
                return;
            }

            _networkFinishedHandled = true;
            _finalBattleOutcome = ResolveLocalNetworkOutcome(snapshot.Outcome);

            LogUtils.Info(
                $"[BattleSceneController] 网络战斗结束：outcome={_finalBattleOutcome}");

            OpenBattleResultPanel();
        }

        private BattleOutcome ResolveLocalNetworkOutcome(
            BattleOutcome authoritativeOutcome)
        {
            if (_networkPlayerSlot != 2)
            {
                return authoritativeOutcome;
            }

            // 服务器结果按 P1/P2 计算，Slot 2 客户端需要转换为自身视角。
            switch (authoritativeOutcome)
            {
                case BattleOutcome.PlayerWin:
                    return BattleOutcome.OpponentWin;

                case BattleOutcome.OpponentWin:
                    return BattleOutcome.PlayerWin;

                default:
                    return authoritativeOutcome;
            }
        }

        private void TrySendNetworkResultAck()
        {
            if (!_isNetworkBattle
                || !_networkPresentationInitialized
                || !_networkFinishedHandled
                || _networkResultAckSent
                || !TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                return;
            }

            if (stateObject.NetworkPhase != BattleNetworkPhase.Finished)
            {
                return;
            }

            stateObject.RPC_ClientResultAck();
            _networkResultAckSent = true;

            LogUtils.Info(
                "[BattleSceneController] 已发送网络战斗结果确认 ResultAck。");
        }

        private void UpdateNetworkInputGate()
        {
            if (!_networkPresentationInitialized)
            {
                return;
            }

            if (!TryGetActiveNetworkStateObject(
                    out BattleFusionStateObject stateObject))
            {
                return;
            }

            bool canInput =
                _networkPresentationInitialized
                && stateObject.NetworkPhase
                    == BattleNetworkPhase.Running
                && stateObject.Runner.Tick.Raw
                    >= stateObject.StartTick;

            if (inputController != null
                && inputController.enabled != canInput)
            {
                inputController.enabled = canInput;

                LogUtils.Info(
                    canInput
                        ? "[BattleSceneController] 已达到 StartTick，解除本地输入冻结。"
                        : "[BattleSceneController] 当前未达到战斗开始条件，保持输入冻结。");
            }

            // 对手输入永远不能由本地采集。
            if (opponentInputController != null)
            {
                opponentInputController.enabled = false;
            }

            if (canInput && !_networkInputUnlocked)
            {
                _networkInputUnlocked = true;
                EventBus.Publish(new BattleNetworkReadyForPresentationEvent
                {
                    MatchId = _networkMatchId,
                    StartTick = stateObject.StartTick
                });

                LogUtils.Info(
                    "[BattleSceneController] 网络战斗已准备完成，通知加载页关闭。 ");
            }
        }

        private static bool IsNetworkStateObjectReady(
            BattleFusionStateObject stateObject)
        {
            return stateObject != null
                && stateObject.Runner != null
                && stateObject.Runner.IsRunning
                && stateObject.StateBufferIsValid;
        }

        private bool TryGetActiveNetworkStateObject(
            out BattleFusionStateObject stateObject)
        {
            stateObject = _networkStateObject;

            if (_networkSnapshotConsumptionStopped
                || !IsNetworkStateObjectReady(stateObject))
            {
                StopNetworkSnapshotConsumption();
                stateObject = null;
                return false;
            }

            return true;
        }

        private void StopNetworkSnapshotConsumption()
        {
            if (_networkSnapshotConsumptionStopped)
            {
                return;
            }

            _networkSnapshotConsumptionStopped = true;
            _networkStateObject = null;

            if (inputController != null)
            {
                inputController.enabled = false;
            }

            LogUtils.Info(
                "[BattleSceneController] Fusion Runner 已结束，停止读取网络战斗快照。");
        }

        /// <summary>
        /// 统一驱动逻辑步进
        /// </summary>
        private void OpenBattleHUD()
        {
            if (UIManager.Instance == null)
            {
                LogUtils.Error("[BattleSceneController] UIManager 尚未初始化，无法打开 BattleHUD。");
                return;
            }

            UIManager.Instance.OpenFullScreenUI<BattleHUD>(
                onOpened: hud =>
                {
                    if (hud == null)
                    {
                        return;
                    }

                    if (_isNetworkBattle)
                    {
                        if (_networkSelfState == null
                            || _networkOpponentState == null)
                        {
                            return;
                        }

                        hud.BindP1P2States(_networkP1State, _networkP2State);
                        return;
                    }

                    if (_battleSession == null)
                    {
                        return;
                    }

                    // HUD 只读取 BattleState，不参与血量计算。
                    hud.BindStates(_battleSession.PlayerState, _battleSession.OpponentState);
                });
        }

        private void FixedUpdate()
        {
            if (_isNetworkBattle)
            {
                // 网络模式下客户端不运行 BattleSession.Tick，后续改为消费服务器快照。
                return;
            }

            if (_battleSession == null || _battleSimulationComplete)
            {
                return;
            }   

            if (inputController == null)
            {
                LogUtils.Error("BattleSceneController.FixedUpdate: inputController 未绑定。");
                enabled = false;
                return;
            }

            if (opponentInputController == null)
            {
                LogUtils.Error("BattleSceneController.FixedUpdate: opponentInputController 未绑定。");
                enabled = false;
                return;
            }

            BattleInput playerInput = inputController.ConsumeInput();

            BattleInput opponentInput = opponentInputController.ConsumeInput();
            BattleTickResult tickResult = _battleSession.Tick(Time.fixedDeltaTime, playerInput, opponentInput);

            _playerRenderPosition.Push(
                GetStatePosition(_battleSession.PlayerState),
                Time.time,
                Time.fixedDeltaTime);
            _opponentRenderPosition.Push(
                GetStatePosition(_battleSession.OpponentState),
                Time.time,
                Time.fixedDeltaTime);

            LogHitEvents(tickResult);

            if (!tickResult.IsSimulationComplete)
            {
                return;
            }

            HandleBattleSimulationCompleted(tickResult);
        }

        private void LateUpdate()
        {
            if (_isNetworkBattle)
            {
                if (!_networkPresentationInitialized
                    || _networkSelfState == null
                    || _networkOpponentState == null)
                {
                    return;
                }

                BattleRenderPositionBuffer selfRenderPosition =
                    _networkPlayerSlot == 1
                        ? _networkP1RenderPosition
                        : _networkP2RenderPosition;
                BattleRenderPositionBuffer opponentRenderPosition =
                    _networkPlayerSlot == 1
                        ? _networkP2RenderPosition
                        : _networkP1RenderPosition;

                Vector3 networkP1RenderPosition;
                Vector3 networkP2RenderPosition;
                if (_networkRenderPositionReader.TryReadInterpolatedPositions(
                        _networkStateObject,
                        out networkP1RenderPosition,
                        out networkP2RenderPosition))
                {
                    _networkFusionP1RenderPosition = networkP1RenderPosition;
                    _networkFusionP2RenderPosition = networkP2RenderPosition;
                    _hasNetworkFusionRenderPosition = true;

                    Vector3 selfPosition = _networkPlayerSlot == 1
                        ? networkP1RenderPosition
                        : networkP2RenderPosition;
                    Vector3 opponentPosition = _networkPlayerSlot == 1
                        ? networkP2RenderPosition
                        : networkP1RenderPosition;

                    RenderStates(
                        selfPosition,
                        opponentPosition);
                }
                else if (_hasNetworkFusionRenderPosition)
                {
                    Vector3 selfPosition = _networkPlayerSlot == 1
                        ? _networkFusionP1RenderPosition
                        : _networkFusionP2RenderPosition;
                    Vector3 opponentPosition = _networkPlayerSlot == 1
                        ? _networkFusionP2RenderPosition
                        : _networkFusionP1RenderPosition;

                    // Fusion 时间线短暂不可读时保持上一帧的稳定位置，避免退回到另一套时钟。
                    RenderStates(
                        selfPosition,
                        opponentPosition);
                }
                else
                {
                    RenderStates(
                        selfRenderPosition,
                        opponentRenderPosition,
                        _networkStateObject != null && _networkStateObject.Runner != null
                            ? _networkStateObject.Runner.RemoteRenderTime
                            : Time.unscaledTime);
                }
                return;
            }

            if (_battleSession == null)
            {
                return;
            }

            RenderStates(
                _playerRenderPosition,
                _opponentRenderPosition,
                Time.time);
        }

        private void RenderStates(
            BattleRenderPositionBuffer playerPosition,
            BattleRenderPositionBuffer opponentPosition,
            float renderTime)
        {
            Vector3 playerRenderPosition = playerPosition.Sample(renderTime);
            Vector3 opponentRenderPosition = opponentPosition.Sample(renderTime);

            RenderStates(
                playerRenderPosition,
                opponentRenderPosition);
        }

        private void RenderStates(
            Vector3 playerRenderPosition,
            Vector3 opponentRenderPosition)
        {

            playerView.RenderPosition(playerRenderPosition);
            opponentView.RenderPosition(opponentRenderPosition);

            playerCursorView.RenderPosition(playerRenderPosition);
            opponentCursorView.RenderPosition(opponentRenderPosition);

            battleCameraController.RenderPosition(
                playerRenderPosition);
        }

        private static Vector3 GetStatePosition(IBattleStateView state)
        {
            return new Vector3(state.PositionX, state.PositionY, state.PositionZ);
        }

        private void HandleBattleSimulationCompleted(
            BattleTickResult tickResult)
        {
            if (_battleSimulationComplete)
            {
                return;
            }

            _battleSimulationComplete = true;
            _finalBattleOutcome = tickResult.Outcome;

            switch (_finalBattleOutcome)
            {
                case BattleOutcome.PlayerWin:
                    LogUtils.Info("[BattleSceneController] 战斗结束：玩家胜利。");
                    break;

                case BattleOutcome.OpponentWin:
                    LogUtils.Info("[BattleSceneController] 战斗结束：对手胜利。");
                    break;

                case BattleOutcome.Draw:
                    LogUtils.Info("[BattleSceneController] 战斗结束：平局。");
                    break;

                default:
                    LogUtils.Error(
                        "[BattleSceneController] 战斗模拟结束，但没有合法的胜负结果。");
                    break;
            }

            if (_finalBattleOutcome != BattleOutcome.Ongoing)
            {
                OpenBattleResultPanel();
            }
        }

        private void OpenBattleResultPanel()
        {
            if (UIManager.Instance == null)
            {
                LogUtils.Error(
                    "[BattleSceneController] UIManager 未初始化，无法打开 BattleResultPanel。");
                return;
            }

            UIManager.Instance.OpenFullScreenUI<BattleResultPanel>(
                onOpened: panel =>
                {
                    if (panel == null)
                    {
                        return;
                    }

                    if (!_isNetworkBattle && _battleSession == null)
                    {
                        return;
                    }

                    panel.BindOutcome(_finalBattleOutcome);
                });
        }

        private void LogHitEvents(BattleTickResult tickResult)
        {
            if (!logHitEvents || !tickResult.HasHits)
            {
                return;
            }

            foreach (BattleHitEvent hitEvent in tickResult.HitEvents)
            {
                LogUtils.Info(
                    $"[BattleDebug] 攻击者 {hitEvent.AttackerId} 命中目标 " +
                    $"{hitEvent.TargetId}，攻击段: {hitEvent.AttackIndex}，" +
                    $"伤害窗口: {hitEvent.HitWindowIndex}");
            }
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ProcedureStateChangedEvent>(this, OnProcedureStateChanged);
            //同时结束battlesession。注意看有没有endbattle函数？
            _battleSession?.EndBattle();
            _battleSession = null;
        }
    }
}
