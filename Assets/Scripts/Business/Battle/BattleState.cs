using System;
namespace Business.Battle
{
    /// <summary>
    /// 角色战斗状态 - 业务层纯数据契约
    /// 职责：存储角色所有战斗逻辑计算结果，是逻辑层→表现层的唯一输出载体
    /// 规则：表现层只读，逻辑层可写，纯数据无业务逻辑
    /// 后续BattleSession将作为BattleState的为唯一拥有者。
    /// </summary>
    public class BattleState : IBattleStateView
    {
        /// <summary>
        /// 角色唯一标识，用于多角色场景匹配
        /// </summary>
        public int Id;
        
        /// <summary>
        /// 逻辑坐标 - 表现层同步位置的唯一依据
        /// </summary>
        public float PositionX;
        public float PositionY;
        public float PositionZ;

        /// <summary>
        /// 水平朝向：1=朝右，-1=朝左
        /// </summary>
        public int FacingDirection = 1;

        // 玩家或其他控制者实际提出的移动意图
        public float MoveIntentX;
        public float MoveIntentZ;

        // 角色最终实际产生的速度
        public float VelocityX;
        public float VelocityZ;

        // 击飞过程中的实际垂直移动速度，普通地面移动时保持为零。
        public float VelocityY;

        // 这里的 IsMoveRequested 表示“想移动”，不是“实际发生了位移”
        public bool IsMoveRequested;

        /// <summary>
        /// 当前主要动作状态。
        /// </summary>
        public CharacterActionState ActionState =
            CharacterActionState.Idle;

        /// <summary>
        /// 角色当前所处的空间状态。
        /// 例如自身攻击升空时，可以是 Attack + Airborne。
        /// </summary>
        public CharacterBodyState BodyState =
            CharacterBodyState.Grounded;

        /// <summary>
        /// 角色当前的受击反应状态。
        /// </summary>
        public CharacterReactionState ReactionState =
            CharacterReactionState.None;

        /// <summary>
        /// 空中受击的当前表现阶段，由受击逻辑推进，表现层只读取结果。
        /// </summary>
        public AirborneHurtPhase CurrentAirborneHurtPhase =
            AirborneHurtPhase.None;

        public float AirborneHurtPhaseElapsedSeconds;

        // 生命值、受击计时器和反应实例编号属于逻辑状态，表现层只读取。
        public float MaxHealth = 100f;
        public float CurrentHealth = 100f;

        // 死亡是生命维度，不与受击表现状态混用。
        public CharacterLifeState LifeState = CharacterLifeState.Alive;

        public float HitStunRemainingSeconds;
        public float KnockbackRemainingSeconds;

        // 当前连续空中受击过程的累计伤害和剩余弹地机会。
        public float AirborneReactionDamage;
        public int AirborneBounceCharges;

        // 倒地和起身各自使用独立计时器，避免状态转换时互相覆盖。
        public float KnockdownRemainingSeconds;
        public float GetupRemainingSeconds;

        // 起身开始时设置，起身结束后仍可继续覆盖一段可控时间。
        public float InvincibilityRemainingSeconds;
        // 替身成功后开始倒计时；该状态属于战斗逻辑，表现层只读取。
        public float SubstitutionCooldownRemainingSeconds;
        public int ReactionInstanceId;

         /// <summary>
        /// 当前攻击段索引。
        ///
        /// -1 表示当前不在攻击状态。
        /// 0 表示 1A。
        /// 1 表示 2A。
        /// 以此类推。
        /// </summary>
        public int AttackIndex = -1;

        /// <summary>
        /// 当前攻击实例编号。
        /// 每次开始新的攻击段时递增，用于防止同一攻击窗口重复命中。
        /// </summary>
        public int AttackInstanceId;

        /// <summary>
        /// 当前动作已经经过的逻辑时间，单位为秒。
        ///
        /// 在 Idle 或 Run 状态下通常为 0。
        /// 在 Attack 状态下表示当前攻击段已经执行的时间。
        /// </summary>
        public float ActionElapsedTime;
        // 实际速度大小。由 VelocityX、VelocityZ 推导，不额外保存重复数据
        public float ActualSpeed =>
            (float)Math.Sqrt(
                VelocityX * VelocityX +
                VelocityZ * VelocityZ
            );

        int IBattleStateView.Id => Id;
        float IBattleStateView.PositionX => PositionX;
        float IBattleStateView.PositionY => PositionY;
        float IBattleStateView.PositionZ => PositionZ;
        int IBattleStateView.FacingDirection => FacingDirection;
        CharacterActionState IBattleStateView.ActionState => ActionState;
        CharacterBodyState IBattleStateView.BodyState => BodyState;
        CharacterReactionState IBattleStateView.ReactionState => ReactionState;
        AirborneHurtPhase IBattleStateView.CurrentAirborneHurtPhase =>
            CurrentAirborneHurtPhase;
        CharacterLifeState IBattleStateView.LifeState => LifeState;
        float IBattleStateView.MaxHealth => MaxHealth;
        float IBattleStateView.CurrentHealth => CurrentHealth;
        float IBattleStateView.InvincibilityRemainingSeconds =>
            InvincibilityRemainingSeconds;
        int IBattleStateView.ReactionInstanceId => ReactionInstanceId;
        int IBattleStateView.AttackIndex => AttackIndex;
        float IBattleStateView.ActionElapsedTime => ActionElapsedTime;
        
        // ===== 扩展点：后续血量、状态枚举、朝向、冷却时间等全部放在这里 =====
    }
}
