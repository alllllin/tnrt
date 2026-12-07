using System;

namespace Business.Battle
{
    public readonly struct AttackResult
    {
        //accepted是啥？CharacterAttackLogic 是否产生了一个需要 CharacterBattleLogic 应用到 BattleState 的有效结果。
        public readonly bool Accepted;
        public readonly bool IsActive;
        public readonly bool Finished;
        public readonly int AttackIndex;
        public readonly float ElapsedTime;
        public readonly int FacingDirection;
        public readonly MotionOffset LocalOffset;

        public AttackResult(
            bool accepted,
            bool isActive,
            bool finished,
            int attackIndex,
            float elapsedTime,
            int facingDirection,
            MotionOffset localOffset)
        {
            Accepted = accepted;
            IsActive = isActive;
            Finished = finished;
            AttackIndex = attackIndex;
            ElapsedTime = elapsedTime;
            FacingDirection = facingDirection;
            LocalOffset = localOffset;
        }

         public static AttackResult Rejected =>
            new AttackResult(
                accepted: false,
                isActive: false,
                finished: false,
                attackIndex: -1,
                elapsedTime: 0f,
                facingDirection: 0,
                localOffset: MotionOffset.Zero
            );
    }

    /// <summary>
    /// 负责角色攻击生命周期。
    ///
    /// 负责：
    /// 1. 启动第一段攻击。
    /// 2. 推进当前攻击时间。
    /// 3. 判断连招窗口。
    /// 4. 缓存一次下一段攻击请求。
    /// 5. 记录下一段攻击方向。
    /// 6. 切换到下一段攻击。
    ///
    /// 不修改 BattleState。
    /// 不依赖 Unity。
    /// </summary>
    public sealed class CharacterAttackLogic
    {
        //缓存时间
        private const float InputBufferDurationSeconds = 0.12f;
        //这个是？
        private const float DirectionThreshold = 0.001f;
        private readonly CharacterDefinition _definition;

        private int _attackIndex = -1;
        private float _elapsedTime;

        // 当前攻击开始时锁定的方向。
        private int _attackFacingDirection = 1;
        // 当前攻击最多缓存一个下一段攻击请求。
        private bool _hasQueuedAttack;

        // 缓存攻击请求发生时记录的方向。
        private int _queuedAttackDirection;

        public bool IsActive => _attackIndex >= 0;

        /// <summary>
        /// 当前攻击是否处于允许移动输入打断的时间窗口。
        /// </summary>
        public bool CanBeCancelledByMovement
        {
            get
            {
                AttackDefinition currentAttack = GetCurrentAttack();
                return currentAttack != null
                    && currentAttack.IsInMovementCancelWindow(_elapsedTime);
            }
        }

        // 角色被命中时由协调器取消当前攻击，避免受击状态下仍生成攻击框。
        public void Cancel()
        {
            _attackIndex = -1;
            _elapsedTime = 0f;
            _hasQueuedAttack = false;
            _queuedAttackDirection = 0;
        }

        public int CurrentHitWindowCount
        {
            get
            {
                AttackDefinition attack = GetCurrentAttack();
                return attack?.HitWindows?.Length ?? 0;
            }
        }

        public bool TryGetActiveHitWindow(
            int windowIndex,
            out HitWindowDefinition hitWindow)
        {
            hitWindow = null;

            if (!IsActive)
            {
                return false;
            }

            AttackDefinition attack = GetCurrentAttack();

            if (attack == null
                || attack.HitWindows == null
                || windowIndex < 0
                || windowIndex >= attack.HitWindows.Length)
            {
                return false;
            }

            HitWindowDefinition candidate = attack.HitWindows[windowIndex];

            if (candidate == null || !candidate.Contains(_elapsedTime))
            {
                return false;
            }

            hitWindow = candidate;
            return true;
        }

        public CharacterAttackLogic(CharacterDefinition definition)
        {
            _definition = definition;
        }

        /// <summary>
        /// 启动第一段攻击。
        /// </summary>
        public AttackResult TryStartFirstAttack(BattleInput input,int currentFacingDirection)
        {
            if (IsActive || !HasAttack(0))
            {
                return AttackResult.Rejected;
            }

            _attackIndex = 0;
            _elapsedTime = 0f;
            _hasQueuedAttack = false;
            _queuedAttackDirection = 0;

            _attackFacingDirection = ResolveDirection( input.attackDirectionX, currentFacingDirection);

            return CreateActiveResult();
        }

        /// <summary>
        /// 推进当前攻击。
        /// </summary>
        public AttackResult Tick(float deltaTime, BattleInput input)
        {
            if (!IsActive || deltaTime <= 0f)
            {
                return AttackResult.Rejected;
            }

            AttackDefinition currentAttack = GetCurrentAttack();

            if (currentAttack == null)
            {
                return FinishAttack();
            }

            float previousElapsedTime = _elapsedTime;
            // 先处理本 Tick 到达的攻击输入。
            AttackResult inputResult = ProcessAttackInput(currentAttack,input);
            // 如果输入发生在真实连招窗口内，pro判断连招窗口?
            // 本 Tick 直接切换到下一段。
            if (inputResult.Accepted)
            {
                return inputResult;
            }
            // 推进逻辑时间。
            _elapsedTime += deltaTime;
            // 如果之前缓存过攻击请求，并且本 Tick 进入窗口，
            // 立即消费缓存并进入下一段。
            if (_hasQueuedAttack && EnteredComboWindow(currentAttack,previousElapsedTime,_elapsedTime))
            {
                return StartNextAttack(_queuedAttackDirection);
            }
            // 攻击时间达到结束时间，
            // 且没有成功接入下一段，结束当前攻击。
            if (_elapsedTime >= currentAttack.DurationSeconds)
            {
                return FinishAttack();
            }

            return CreateActiveResult();
        }
        /// <summary>
        /// 处理当前 Tick 收到的攻击输入。
        /// 这里有问题，不是每tick都调用的话，如果在攻击窗口没有按下攻击，但是缓存了攻击谁来调用？
        /// </summary>
        private AttackResult ProcessAttackInput(AttackDefinition currentAttack,BattleInput input)
        {
            if (!input.attackPressed)
            {
                return AttackResult.Rejected;
            }

            int nextAttackIndex = _attackIndex + 1;
            // 最后一段攻击没有下一段时，
            // 输入直接忽略。
            if (!HasAttack(nextAttackIndex))
            {
                return AttackResult.Rejected;
            }
            //获取攻击时朝向
            int nextDirection =ResolveDirection(input.attackDirectionX,_attackFacingDirection);
            // 真实连招窗口内按下：
            // 立即进入下一段攻击。
            if (currentAttack.IsInComboWindow(_elapsedTime))
            {
                //谁来用缓存？
                return StartNextAttack(nextDirection);
            }
            // 连招窗口开始前最多缓存 0.12 秒。elapseTime是当前时间？
            bool canBuffer = _elapsedTime>=  currentAttack.ComboWindowStartSeconds - InputBufferDurationSeconds
                && _elapsedTime < currentAttack.ComboWindowStartSeconds;

            if (canBuffer && !_hasQueuedAttack)
            {
                _hasQueuedAttack = true;
                _queuedAttackDirection = nextDirection;
            }

            return AttackResult.Rejected;
        }
        /// <summary>
        /// 判断当前 Tick 是否从窗口外进入了连招窗口。
        /// 是判断进入这个动作
        /// </summary>
        private bool EnteredComboWindow(AttackDefinition attack,float previousElapsedTime,float currentElapsedTime)
        {
            return previousElapsedTime < attack.ComboWindowStartSeconds
                && currentElapsedTime >= attack.ComboWindowStartSeconds
                && previousElapsedTime < attack.ComboWindowEndSeconds;
        }

        /// <summary>
        /// 进入下一段攻击。
        ///
        /// 下一段攻击从零时间开始，
        /// 方向使用攻击请求发生时记录的方向。
        /// </summary>
        private AttackResult StartNextAttack(int nextDirection)
        {
            int nextAttackIndex = _attackIndex + 1;

            if (!HasAttack(nextAttackIndex))
            {
                return FinishAttack();
            }

            _attackIndex = nextAttackIndex;
            _elapsedTime = 0f;
            _hasQueuedAttack = false;
            _queuedAttackDirection = 0;
            _attackFacingDirection = nextDirection;
            return CreateActiveResult();
        }
        /// <summary>
        /// 结束攻击生命周期。
        /// </summary>
        private AttackResult FinishAttack()
        {
            int finishedAttackIndex = _attackIndex;

            _attackIndex = -1;
            _elapsedTime = 0f;

            _hasQueuedAttack = false;
            _queuedAttackDirection = 0;

            return new AttackResult(
                accepted: true,
                isActive: false,
                finished: true,
                attackIndex: finishedAttackIndex,
                elapsedTime: 0f,
                facingDirection: 0,
                localOffset: MotionOffset.Zero
            );
        }

        private AttackResult CreateActiveResult()
        {
            AttackDefinition currentAttack = GetCurrentAttack();
            MotionOffset localOffset = currentAttack == null ? MotionOffset.Zero : currentAttack.EvaluateMotion(_elapsedTime);

            return new AttackResult(
                accepted: true,
                isActive: true,
                finished: false,
                attackIndex: _attackIndex,
                elapsedTime: _elapsedTime,
                facingDirection: _attackFacingDirection,
                localOffset: localOffset
            );
        }
        /// <summary>
        /// 读取攻击输入方向。
        ///
        /// 水平输入为 0 时，保持当前攻击方向。
        /// </summary>
        private int ResolveDirection(float directionX, int fallbackDirection)
        {
            if (Math.Abs(directionX) <= DirectionThreshold)
            {
                return fallbackDirection;
            }

            return directionX > 0f ? 1 : -1;
        }
        private bool HasAttack(int index)
        {
            return _definition != null
                && _definition.Attacks != null
                && index >= 0
                && index < _definition.Attacks.Length
                && _definition.Attacks[index] != null;
        }

        private AttackDefinition GetCurrentAttack()
        {
            return HasAttack(_attackIndex)
                ? _definition.Attacks[_attackIndex]
                : null;
        }
    }
}
