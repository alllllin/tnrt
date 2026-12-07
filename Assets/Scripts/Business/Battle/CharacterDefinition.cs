using System;

namespace Business.Battle
{
    /// <summary>
    /// 全局空中受击阶段时长。Jifei3 没有固定时长，会持续到落地。
    /// </summary>
    public sealed class AirborneHurtPhaseTimingDefinition
    {
        public float Jifei0DurationSeconds = 0.10f;
        public float Jifei1DurationSeconds = 0.12f;
        public float Jifei2DurationSeconds = 0.16f;
    }

    /// <summary>
    /// 空中受击落地规则。当前先使用运行时默认值，后续再接入全局战斗配置。
    /// </summary>
    public sealed class AirborneReactionRuleDefinition
    {
        // 第一次被击飞后默认拥有一次落地弹地机会。
        public int InitialAirborneBounceCharges = 1;

        // 空中再次受击时刷新一次弹地机会。
        public int AirborneHitRefreshCharges = 1;

        // 本次连续受击累计伤害达到阈值后，不再弹地。
        public float AirborneBounceDamageThreshold = 50f;

        // 弹地时使用的垂直初速度。
        public float AirborneBounceLaunchVelocityY = 13f;

    }

    /// <summary>
    /// 倒地后的恢复规则。倒地、起身和起身无敌不属于空中受击规则。
    /// </summary>
    public sealed class CharacterRecoveryRuleDefinition
    {
        // 倒地结束后进入起身的等待时间。
        public float KnockdownDurationSeconds = 0.5f;

        // 起身动作本身的逻辑持续时间。
        public float GetupDurationSeconds = 0.24f;

        // 从起身开始计算的无敌持续时间，可以覆盖起身后的可控时间。
        public float GetupInvincibilityDurationSeconds = 1f;
    }

    /// <summary>
    /// 所有角色共用的替身规则，不属于某个角色或某一段攻击。
    /// </summary>
    public sealed class SubstitutionRuleDefinition
    {
        // 只有水平距离小于该值时，才会移动到敌人背后。
        public float TriggerDistanceXZ = 10f;

        // 敌人朝向的反方向为背后位置，数值表示水平偏移距离。
        public float BehindOffsetX = 1.5f;

        public float CooldownSeconds = 15f;
        public float InvincibilityDurationSeconds = 1f;
    }

    /// <summary>
    /// 角色的静态战斗定义。
    /// 不保存运行时位置、当前攻击段数或输入缓存。
    /// </summary>
    public sealed class CharacterDefinition
    {
        /// <summary>
        /// 角色的稳定标识。
        /// </summary>
        public string CharacterId;


        // 运行时初始生命值，不包含任何 Unity 类型。
        public float MaxHealth = 100f;

        // 角色受击框的运行时定义。
        public BattleBoxDefinition HurtBox = new BattleBoxDefinition
        {
            OffsetY = 3f,
            HalfExtentX = 1f,
            HalfExtentY = 3f,
            HalfExtentZ = 1f
        };

        /// <summary>
        /// 普通攻击序列。
        /// 数组顺序就是连招顺序。
        /// </summary>
        public AttackDefinition[] Attacks =
            Array.Empty<AttackDefinition>();
    }

    /// <summary>
    /// 运行时战斗框定义。
    /// 使用局部偏移和半尺寸，避免业务层依赖 Unity Bounds。
    /// </summary>
    public sealed class BattleBoxDefinition
    {
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;

        public float HalfExtentX = 0.5f;
        public float HalfExtentY = 0.5f;
        public float HalfExtentZ = 0.5f;
    }

    /// <summary>
    /// 一段普通攻击的完整定义。
    /// </summary>
    public sealed class AttackDefinition
    {
        // 当前攻击在 Animator 中对应的状态名。
        // 表现层只读取该名称，不由配置层直接播放动画。
        // 该映射已移动到 CharacterAnimationDefinition.AttackStateNames。

        /// <summary>
        /// 当前攻击的逻辑持续时间，单位为秒。
        /// </summary>
        public float DurationSeconds = 0.5f;

        /// <summary>
        /// 连招输入窗口开始时间，单位为秒。
        /// </summary>
        public float ComboWindowStartSeconds = 0.2f;

        /// <summary>
        /// 连招输入窗口结束时间，单位为秒。
        /// </summary>
        public float ComboWindowEndSeconds = 0.35f;

        /// <summary>
        /// 允许移动输入打断当前攻击后摇的开始时间。
        /// 0,0 表示该攻击不开放移动取消窗口。
        /// </summary>
        public float MovementCancelWindowStartSeconds = 0f;

        /// <summary>
        /// 允许移动输入打断当前攻击后摇的结束时间。
        /// </summary>
        public float MovementCancelWindowEndSeconds = 0f;

        /// <summary>
        /// 当前攻击的多个独立伤害窗口。
        /// 例如 5A 可以配置两个窗口。
        /// </summary>
        public HitWindowDefinition[] HitWindows = Array.Empty<HitWindowDefinition>();

        /// <summary>
        /// 当前攻击的局部绝对位移关键点。
        /// X 为角色面向前方的局部方向。
        /// </summary>
        public AttackMotionKey[] MotionKeys = Array.Empty<AttackMotionKey>();

        public bool IsInComboWindow(float elapsedSeconds)
        {
            return elapsedSeconds >= ComboWindowStartSeconds
                && elapsedSeconds <= ComboWindowEndSeconds;
        }

        /// <summary>
        /// 判断当前攻击是否处于允许移动打断的时间窗口。
        /// </summary>
        public bool IsInMovementCancelWindow(float elapsedSeconds)
        {
            return MovementCancelWindowEndSeconds > MovementCancelWindowStartSeconds
                && elapsedSeconds >= MovementCancelWindowStartSeconds
                && elapsedSeconds < MovementCancelWindowEndSeconds;
        }

        public bool IsInHitWindow(float elapsedSeconds)
        {
            if (HitWindows == null)
            {
                return false;
            }
            foreach (HitWindowDefinition window in HitWindows)
            {
                if (window.Contains(elapsedSeconds))
                {
                    return true;
                }
            }
            return false;
        }
        public bool IsInHitWindow(int windowIndex, float elapsedSeconds)
        {
            if (HitWindows == null || windowIndex < 0 || windowIndex >= HitWindows.Length)
            {
                return false;
            }

            return HitWindows[windowIndex].Contains(elapsedSeconds);
        }
        /// <summary>
        /// 根据当前攻击已经经过的时间，计算局部绝对位移。
        /// 时间单位为秒，不使用 Unity 类型。
        /// </summary>
        public MotionOffset EvaluateMotion(float elapsedSeconds)
        {
            if (MotionKeys == null || MotionKeys.Length == 0)
            {
                return MotionOffset.Zero;
            }

            if (elapsedSeconds <= MotionKeys[0].TimeSeconds)
            {
                return MotionKeys[0].ToOffset();
            }

            for (int i = 1; i < MotionKeys.Length; i++)
            {
                AttackMotionKey previous = MotionKeys[i - 1];
                AttackMotionKey current = MotionKeys[i];

                if (elapsedSeconds <= current.TimeSeconds)
                {
                    float segmentDuration =
                        current.TimeSeconds - previous.TimeSeconds;

                    float t = segmentDuration <= 0f
                        ? 1f
                        : (elapsedSeconds - previous.TimeSeconds)
                          / segmentDuration;

                    return MotionOffset.Lerp(
                        previous.ToOffset(),
                        current.ToOffset(),
                        t
                    );
                }
            }

            return MotionKeys[MotionKeys.Length - 1].ToOffset();
        }
    }
    /// <summary>
    /// 一段独立的伤害窗口。
    /// 具体命中对象和已命中记录不放在定义中，而放在运行时状态中。
    /// </summary>
    /// <summary>
    /// 一次命中在特定目标状态下产生的受击结果。
    /// 这里只保存纯数据，不负责状态判断和位移计算。
    /// </summary>
    public sealed class HitReactionDefinition
    {
        public float HitStunSeconds;
        // 大于零时，该命中会使目标进入 Airborne。
        public float LaunchVelocityY;
        public float KnockbackDistanceX;
        public float KnockbackDistanceZ;
        public float KnockbackDurationSeconds;
    }

    public sealed class HitWindowDefinition
    {
        public float StartSeconds;
        public float EndSeconds;

        // 受击参数由攻击配置提供，命中后由业务层统一应用。
        public float Damage;
        // 同一个攻击命中不同空间状态的目标时，可以产生不同的受击结果。
        public HitReactionDefinition GroundReaction =
            new HitReactionDefinition();

        public HitReactionDefinition AirborneReaction =
            new HitReactionDefinition();

        // 倒地目标只有在该攻击具备扫地属性时，才会使用这套受击参数。
        public bool IsSweepAttack;

        public HitReactionDefinition KnockdownReaction;

        // 该伤害窗口激活时对应的攻击框。
        public BattleBoxDefinition HitBox = new BattleBoxDefinition();

        public bool Contains(float elapsedSeconds)
        {
            return elapsedSeconds >= StartSeconds
                && elapsedSeconds < EndSeconds;
        }
    }
    /// <summary>
    /// 攻击位移时间轴上的一个关键点。
    /// </summary>
    public sealed class AttackMotionKey
    {
        /// <summary>
        /// 从攻击开始计算的时间，单位为秒。
        /// </summary>
        public float TimeSeconds;

        /// <summary>
        /// 相对攻击起点的局部绝对位移。
        /// </summary>
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;

        public MotionOffset ToOffset()
        {
            return new MotionOffset(
                OffsetX,
                OffsetY,
                OffsetZ
            );
        }
    }

    /// <summary>
    /// 不依赖 Unity 的三维位移值。
    /// </summary>
    public readonly struct MotionOffset
    {
        public static MotionOffset Zero =>
            new MotionOffset(0f, 0f, 0f);

        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public MotionOffset(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static MotionOffset Lerp(
            MotionOffset from,
            MotionOffset to,
            float t)
        {
            if (t < 0f)
            {
                t = 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
            }

            return new MotionOffset(
                from.X + (to.X - from.X) * t,
                from.Y + (to.Y - from.Y) * t,
                from.Z + (to.Z - from.Z) * t
            );
        }
    }
}
