using System.Collections.Generic;

namespace Data.CommonData
{
    /// <summary>
    /// 一个角色的战斗配置。
    /// 顶层配置表记录必须继承 BaseConfig。
    /// </summary>
    public sealed class BattleCharacterConfig : BaseConfig
    {
        // 基础动作对应的 Animator 状态名，表现层只读取这些名称进行播放。
        public string IdleAnimatorStateName = "Idle";
        public string RunAnimatorStateName = "Run";

        // 角色倒地时播放的 Animator 状态名。
        public string KnockdownAnimatorStateName = "Knockdown";

        // 角色起身时播放的 Animator 状态名。
        public string GetupAnimatorStateName = "Getup";

        // 同一地面受击状态的四个 Animator 表现变体。
        public List<string> GroundHurtAnimatorStateNames = new List<string>();

        // 四个击飞阶段对应的 Animator 状态名，顺序固定为 Jifei0~Jifei3。
        public List<string> AirborneHurtAnimatorStateNames =
            new List<string>();

        // 角色进入战斗时的最大生命值。
        public float MaxHealth = 100f;

        // 角色的受击框，使用局部偏移和半尺寸描述。
        public BattleBoxConfig HurtBox = new BattleBoxConfig
        {
            OffsetY = 3f,
            HalfExtentX = 1f,
            HalfExtentY = 3f,
            HalfExtentZ = 1f
        };
        /// <summary>
        /// 攻击数组顺序不作为唯一依据，正式组装时使用 Sequence 排序。
        /// </summary>
        public List<BattleAttackConfig> Attacks = new List<BattleAttackConfig>();
    }

    /// <summary>
    /// 战斗全局规则配置，不属于任何单个角色。
    /// </summary>
    public sealed class BattleGlobalConfig : BaseConfig
    {
        public float Jifei0DurationSeconds = 0.10f;
        public float Jifei1DurationSeconds = 0.12f;
        public float Jifei2DurationSeconds = 0.16f;

        // 所有角色共用的替身规则。
        public float SubstitutionTriggerDistanceXZ = 3f;
        public float SubstitutionBehindOffsetX = 1.5f;
        public float SubstitutionCooldownSeconds = 15f;
        public float SubstitutionInvincibilityDurationSeconds = 1f;
    }

    /// <summary>
    /// 角色战斗框配置。
    /// 不引用 Unity 类型，由业务层使用纯数据进行碰撞计算。
    /// </summary>
    public sealed class BattleBoxConfig
    {
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;

        public float HalfExtentX = 0.5f;
        public float HalfExtentY = 0.5f;
        public float HalfExtentZ = 0.5f;
    }

    /// <summary>
    /// 一段攻击的原始配置数据。
    /// </summary>
    public sealed class BattleAttackConfig
    {
        /// <summary>
        /// 攻击段数，从 1 开始，例如 1A、2A、3A。
        /// </summary>
        public int Sequence;

        /// <summary>
        /// 表现层 Animator 中对应的状态名。
        /// </summary>
        public string AnimatorStateName;

        /// <summary>
        /// 攻击逻辑持续时间，单位为秒。
        /// </summary>
        public float DurationSeconds;

        /// <summary>
        /// 连招输入窗口，单位为秒。
        /// </summary>
        public float ComboWindowStartSeconds;
        public float ComboWindowEndSeconds;

        /// <summary>
        /// 允许移动输入打断攻击后摇的开始时间。
        /// 0,0 表示关闭移动取消窗口。
        /// </summary>
        public float MovementCancelWindowStartSeconds;

        /// <summary>
        /// 允许移动输入打断攻击后摇的结束时间。
        /// </summary>
        public float MovementCancelWindowEndSeconds;

        /// <summary>
        /// 一个攻击可以拥有多个独立伤害窗口。
        /// 例如 5A 的两个攻击窗口。
        /// </summary>
        public List<BattleHitWindowConfig> HitWindows =
            new List<BattleHitWindowConfig>();

        /// <summary>
        /// 相对当前攻击起点的局部绝对位移关键点。
        /// </summary>
        public List<BattleMotionKeyConfig> MotionKeys =
            new List<BattleMotionKeyConfig>();
    }

    /// <summary>
    /// 一段独立的伤害窗口。
    /// </summary>
    public sealed class BattleHitWindowConfig
    {
        public float StartSeconds;
        public float EndSeconds;

        // 这些值描述一次命中造成的逻辑结果，不由表现层计算。
        public float Damage;

        // 目标处于地面状态时使用的受击配置。
        public BattleReactionConfig GroundReaction =
            new BattleReactionConfig();

        // 目标处于空中状态时使用的受击配置。
        public BattleReactionConfig AirborneReaction =
            new BattleReactionConfig();

        // 倒地目标只有在该伤害窗口具备扫地属性时，才使用这套受击参数。
        public bool IsSweepAttack;
        public BattleReactionConfig KnockdownReaction =
            new BattleReactionConfig();

        // 当前伤害窗口激活时使用的攻击框。
        public BattleBoxConfig HitBox = new BattleBoxConfig();
    }

    /// <summary>
    /// 配置表中的一套受击反应参数。
    /// </summary>
    public sealed class BattleReactionConfig
    {
        public float HitStunSeconds;
        // 大于零时，命中会使目标获得向上的初速度并进入 Airborne。
        public float LaunchVelocityY;
        public float KnockbackDistanceX;
        public float KnockbackDistanceZ;
        public float KnockbackDurationSeconds;
    }

    /// <summary>
    /// 攻击位移时间轴上的关键点。
    /// </summary>
    public sealed class BattleMotionKeyConfig
    {
        public float TimeSeconds;
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;
    }
}
