using System;
using System.Collections.Generic;
using Business.Battle;

namespace Applications.Battle
{

    /// <summary>
    /// 战斗会话当前所处的推进阶段。
    /// </summary>
    public enum BattleSessionPhase
    {
        Running,
        Resolving,
        Finished
    }

    /// <summary>
    /// 当前 Tick 结算后的战斗结果。
    /// </summary>
    public enum BattleOutcome
    {
        Ongoing,
        PlayerWin,
        OpponentWin,
        Draw
    }

    public readonly struct BattleTickResult
    {
        public readonly BattleHitEvent[] HitEvents;
        public readonly BattleOutcome Outcome;
        public readonly BattleSessionPhase Phase;

        public bool HasHits =>
            HitEvents != null && HitEvents.Length > 0;

        public bool IsOutcomeDecided =>
            Outcome != BattleOutcome.Ongoing;

        public bool IsSimulationComplete =>
            Phase == BattleSessionPhase.Finished;

        public bool IsBattleOver => IsSimulationComplete;

        public BattleTickResult(
            BattleHitEvent[] hitEvents,
            BattleOutcome outcome,
            BattleSessionPhase phase)
        {
            HitEvents = hitEvents ?? Array.Empty<BattleHitEvent>();
            Outcome = outcome;
            Phase = phase;
        }
    }

    /// <summary>
    /// 一个角色进入战斗时所需的初始化数据。
    /// 不包含 BattleState，BattleState 由 BattleSession 创建。
    /// </summary>
    public readonly struct BattleParticipantSetup
    {
        public readonly int Id;
        public readonly CharacterDefinition Definition;
        public readonly float SpawnX;
        public readonly float SpawnY;
        public readonly float SpawnZ;
        public readonly int FacingDirection;

        public BattleParticipantSetup(
            int id,
            CharacterDefinition definition,
            float spawnX,
            float spawnY,
            float spawnZ,
            int facingDirection)
        {
            Id = id;
            Definition = definition;
            SpawnX = spawnX;
            SpawnY = spawnY;
            SpawnZ = spawnZ;
            FacingDirection = facingDirection;
        }
    }
    /// <summary>
    /// 战斗会话 - 应用编排层
    /// 职责：管理战斗逻辑实例，驱动逻辑步进，编排战斗全流程
    /// 规则：不访问渲染组件，不接触场景对象，纯业务编排
    /// </summary>
    public class BattleSession
    {
        // 玩家战斗逻辑实例
        private readonly CharacterBattleLogic _playerLogic;
        private readonly CharacterBattleLogic _opponentLogic;
        private readonly CharacterDefinition _playerDefinition;
        private readonly CharacterDefinition _opponentDefinition;
        private readonly float _gravity;
        private readonly SubstitutionRuleDefinition _substitutionRules;

        // 胜负确定后进入 Resolving，等待已有动作和位移完成。
        private BattleSessionPhase _phase = BattleSessionPhase.Running;
        private BattleOutcome _battleOutcome = BattleOutcome.Ongoing;

        // 用于保证同一攻击窗口对同一目标只产生一次命中事件。
        private readonly HashSet<BattleHitKey> _registeredHitKeys =
            new HashSet<BattleHitKey>();
        
        /// <summary>
        /// BattleState 由 BattleSession 创建并在本场战斗期间持有。
        /// 表现层只读取这些状态。
        /// </summary>
        public BattleState PlayerState { get; }
        public BattleState OpponentState { get; }

        /// <summary>
        /// 构造函数：注入玩家逻辑与对应状态
        /// </summary>
        public BattleSession(
            float moveSpeed,
            float xMin, float xMax,
            float zMin, float zMax,
            BattleParticipantSetup playerSetup,
            BattleParticipantSetup opponentSetup,
            float gravity,
            AirborneHurtPhaseTimingDefinition airborneHurtPhaseTiming = null,
            AirborneReactionRuleDefinition airborneReactionRules = null,
            CharacterRecoveryRuleDefinition recoveryRules = null,
            SubstitutionRuleDefinition substitutionRules = null)
        {
           if (playerSetup.Definition == null)
            {
                throw new System.ArgumentNullException(nameof(playerSetup.Definition), "玩家角色定义不能为空。");
            }
            if (opponentSetup.Definition == null)
            {
                throw new System.ArgumentNullException(nameof(opponentSetup.Definition), "对手角色定义不能为空。");
            }

            _playerDefinition = playerSetup.Definition;
            _opponentDefinition = opponentSetup.Definition;
            _gravity = gravity;
            _substitutionRules = substitutionRules ?? new SubstitutionRuleDefinition();

             // 状态由 Session 统一创建，场景控制器不再创建 BattleState。
            PlayerState = CreateState(playerSetup);
            OpponentState = CreateState(opponentSetup);
            _playerLogic = new CharacterBattleLogic(
                moveSpeed,
                xMin,xMax,zMin,zMax,
                PlayerState, playerSetup.Definition, _gravity,
                airborneHurtPhaseTiming,
                airborneReactionRules,
                recoveryRules);

            _opponentLogic = new CharacterBattleLogic(
                moveSpeed,
                xMin,xMax,zMin,zMax,
                OpponentState, opponentSetup.Definition, _gravity,
                airborneHurtPhaseTiming,
                airborneReactionRules,
                recoveryRules);
        }

        /// <summary>
        /// 会话步进 - 驱动所有战斗逻辑计算
        /// </summary>
        /// <param name="deltaTime">固定时间步长</param>
        /// <param name="playerInput">玩家输入意图</param>
        public BattleTickResult Tick(float deltaTime,BattleInput playerInput,BattleInput opponentInput)
        {
            if (_phase == BattleSessionPhase.Finished)
            {
                return new BattleTickResult(Array.Empty<BattleHitEvent>(), _battleOutcome, BattleSessionPhase.Finished);
            }

            if (_phase == BattleSessionPhase.Resolving)
            {
                if (deltaTime > 0f)
                {
                    // 收尾阶段不再接受输入，但继续推进已有的攻击、受击和重力。
                    _playerLogic.Tick(deltaTime, default(BattleInput));
                    _opponentLogic.Tick(deltaTime, default(BattleInput));
                }

                if (AreParticipantsSettled())
                {
                    _phase = BattleSessionPhase.Finished;
                }

                return new BattleTickResult(Array.Empty<BattleHitEvent>(), _battleOutcome, _phase);
            }

            // 替身必须先于普通 Tick 和命中检测，成功后消费本次 Tick。
            bool playerUsedSubstitution = _playerLogic.TryUseSubstitution(
                deltaTime,
                playerInput,
                OpponentState,
                _substitutionRules);
            bool opponentUsedSubstitution = _opponentLogic.TryUseSubstitution(
                deltaTime,
                opponentInput,
                PlayerState,
                _substitutionRules);

            if (!playerUsedSubstitution)
            {
                _playerLogic.Tick(deltaTime, playerInput);
            }

            if (!opponentUsedSubstitution)
            {
                _opponentLogic.Tick(deltaTime, opponentInput);
            }

            List<BattleHitEvent> hitEvents =
                new List<BattleHitEvent>();

            CollectHits(
                _playerLogic,
                OpponentState,
                _opponentDefinition,
                hitEvents);

            CollectHits(
                _opponentLogic,
                PlayerState,
                _playerDefinition,
                hitEvents);

            ApplyHits(hitEvents);

            BattleOutcome outcome = EvaluateBattleOutcome();
            if (outcome != BattleOutcome.Ongoing)
            {
                _battleOutcome = outcome;
                _phase = BattleSessionPhase.Resolving;

                // 如果当前 Tick 结束时双方已经稳定，可以直接完成收尾。
                if (AreParticipantsSettled())
                {
                    _phase = BattleSessionPhase.Finished;
                }
            }

            return new BattleTickResult(hitEvents.ToArray(), _battleOutcome, _phase);
        }

        private bool AreParticipantsSettled()
        {
            return IsParticipantSettled(PlayerState)
                && IsParticipantSettled(OpponentState);
        }

        private static bool IsParticipantSettled(BattleState state)
        {
            const float epsilon = 0.00001f;

            if (state.BodyState == CharacterBodyState.Airborne)
            {
                return false;
            }

            if (Math.Abs(state.VelocityX) > epsilon
                || Math.Abs(state.VelocityY) > epsilon
                || Math.Abs(state.VelocityZ) > epsilon)
            {
                return false;
            }

            if (state.KnockbackRemainingSeconds > epsilon)
            {
                return false;
            }

            if (state.ActionState == CharacterActionState.Attack)
            {
                return false;
            }

            // 死亡角色落地后保留 Knockdown 表现，不需要等待它恢复到 None。
            if (state.LifeState == CharacterLifeState.Dead)
            {
                return true;
            }

            return state.ReactionState == CharacterReactionState.None
                && state.HitStunRemainingSeconds <= epsilon
                && state.GetupRemainingSeconds <= epsilon;
        }

        private BattleOutcome EvaluateBattleOutcome()
        {
            bool playerDead = PlayerState.LifeState == CharacterLifeState.Dead;
            bool opponentDead = OpponentState.LifeState == CharacterLifeState.Dead;

            if (playerDead && opponentDead)
            {
                return BattleOutcome.Draw;
            }

            if (playerDead)
            {
                return BattleOutcome.OpponentWin;
            }

            if (opponentDead)
            {
                return BattleOutcome.PlayerWin;
            }

            return BattleOutcome.Ongoing;
        }

        private void ApplyHits(List<BattleHitEvent> hitEvents)
        {
            foreach (BattleHitEvent hitEvent in hitEvents)
            {
                if (hitEvent.TargetId == PlayerState.Id)
                {
                    _playerLogic.ApplyHit(hitEvent);
                }
                else if (hitEvent.TargetId == OpponentState.Id)
                {
                    _opponentLogic.ApplyHit(hitEvent);
                }
            }
        }

        private void CollectHits(
            CharacterBattleLogic attackerLogic,
            BattleState targetState,
            CharacterDefinition targetDefinition,
            List<BattleHitEvent> hitEvents)
        {
            if (targetState.LifeState == CharacterLifeState.Dead)
            {
                return;
            }

            for (int i = 0;
                 i < attackerLogic.CurrentHitWindowCount;
                 i++)
            {
                if (!attackerLogic.TryGetActiveAttackHitBox(i, out ActiveAttackHitBox attackBox))
                {
                    continue;
                }

                if (!BattleHitDetectionLogic.TryDetectHit(
                        attackBox,
                        targetState,
                        targetDefinition,
                        out BattleHitEvent hitEvent))
                {
                    continue;
                }

                BattleHitKey hitKey = new BattleHitKey(hitEvent);

                if (_registeredHitKeys.Add(hitKey))
                {
                    hitEvents.Add(hitEvent);
                }
            }
        }

        /// <summary>
        /// 启动战斗：初始化所有战斗状态
        /// </summary>
        public void StartBattle()
        {
            // 后续扩展：重置血量、状态、冷却计时等
        }

        /// <summary>
        /// 结束战斗：结算胜负、清理资源
        /// </summary>
        public void EndBattle()
        {
            // 后续扩展：数据上报、资源释放等
        }
        private static BattleState CreateState(BattleParticipantSetup setup)
        {
            return new BattleState
            {
                Id = setup.Id,
                PositionX = setup.SpawnX,
                PositionY = setup.SpawnY,
                PositionZ = setup.SpawnZ,
                FacingDirection = NormalizeFacingDirection(setup.FacingDirection),
                BodyState = setup.SpawnY > 0f
                    ? CharacterBodyState.Airborne
                    : CharacterBodyState.Grounded,
                MaxHealth = setup.Definition.MaxHealth,
                CurrentHealth = setup.Definition.MaxHealth,
                LifeState = CharacterLifeState.Alive
            };
        }
        private static int NormalizeFacingDirection(int direction)
        {
            return direction < 0 ? -1 : 1;
        }   
    }
}
