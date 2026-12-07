using System;
using System.Collections.Generic;
using Business.Battle;
using Data.CommonData;
using Data.Config;
using Presentation.BattlePresentation;

namespace Presentation.BattlePresentation.Composition
{
    /// <summary>
    /// 将配置模块中的原始角色配置转换为战斗业务定义。
    ///
    /// 它只负责查询、校验和复制，不参与战斗 Tick。
    ///
    /// 该入口保留用于兼容旧调用方；新的调用应分别使用
    /// BattleDefinitionAssembler 和 CharacterAnimationDefinitionAssembler。
    /// </summary>
    [Obsolete("请分别使用 BattleDefinitionAssembler 和 CharacterAnimationDefinitionAssembler。")]
    public static class BattleConfigAssembler
    {
        public static bool TryCreateAirborneHurtPhaseTimingDefinition(
            out AirborneHurtPhaseTimingDefinition definition,
            out string error)
        {
            return Applications.Battle.BattleDefinitionAssembler
                .TryCreateAirborneHurtPhaseTimingDefinition(out definition, out error);
        }

        public static bool TryCreateSubstitutionRuleDefinition(
            out SubstitutionRuleDefinition definition,
            out string error)
        {
            return Applications.Battle.BattleDefinitionAssembler
                .TryCreateSubstitutionRuleDefinition(out definition, out error);
        }

        public static bool TryCreateCharacterDefinitions(
            int characterId,
            out CharacterDefinition battleDefinition,
            out CharacterAnimationDefinition animationDefinition,
            out string error)
        {
            if (!Applications.Battle.BattleDefinitionAssembler.TryCreateCharacterDefinition(
                    characterId,
                    out battleDefinition,
                    out error))
            {
                animationDefinition = null;
                return false;
            }

            if (!CharacterAnimationDefinitionAssembler.TryCreateCharacterAnimationDefinition(
                    characterId,
                    out animationDefinition,
                    out error))
            {
                battleDefinition = null;
                return false;
            }

            return true;
        }

        private static bool TryBuildCharacterDefinition(BattleCharacterConfig config,out CharacterDefinition definition,out string error)
        {
            definition = null;
            error = null;

            if (!IsFinite(config.MaxHealth) || config.MaxHealth <= 0f)
            {
                error = $"角色 {config.Id} 的最大生命值必须大于 0";
                return false;
            }

            if (!TryBuildBoxDefinition(
                    config.HurtBox,
                    out BattleBoxDefinition hurtBox,
                    out error))
            {
                error = $"角色 {config.Id} 的受击框配置无效：{error}";
                return false;
            }

            if (config.Attacks == null || config.Attacks.Count == 0)
            {
                error = $"角色没有攻击配置，角色 ID: {config.Id}";
                return false;
            }
            // 复制列表后再排序，避免修改 ConfigManager 内部缓存。
            //目前已经深拷贝了，还需要复制列表吗？
            List<BattleAttackConfig> orderedAttacks = new List<BattleAttackConfig>(config.Attacks);
            orderedAttacks.Sort((left, right) => left.Sequence.CompareTo(right.Sequence));

            List<AttackDefinition> attacks = new List<AttackDefinition>(orderedAttacks.Count);

            for (int i = 0; i < orderedAttacks.Count; i++)
            {
                BattleAttackConfig sourceAttack = orderedAttacks[i];
                int expectedSequence = i + 1;

                if (sourceAttack == null)
                {
                    error = $"角色配置中存在空攻击，数组下标: {i}";
                    return false;
                }
                if (sourceAttack.Sequence != expectedSequence)
                {
                    error =
                        $"攻击段数不连续，期望: {expectedSequence}，" +
                        $"实际: {sourceAttack.Sequence}";
                    return false;
                }
                if (!TryBuildAttackDefinition(sourceAttack,out AttackDefinition attack,out error))
                {
                    return false;
                }
                attacks.Add(attack);
            }
            definition = new CharacterDefinition
            {
                CharacterId = config.Id.ToString(),
                MaxHealth = config.MaxHealth,
                HurtBox = hurtBox,
                Attacks = attacks.ToArray()
            };

            return true;
        }

        private static bool TryBuildCharacterAnimationDefinition(
            BattleCharacterConfig config,
            out CharacterAnimationDefinition definition,
            out string error)
        {
            definition = null;
            error = null;

            if (string.IsNullOrWhiteSpace(config.IdleAnimatorStateName))
            {
                error = $"角色 {config.Id} 缺少 Idle Animator 状态名";
                return false;
            }

            if (string.IsNullOrWhiteSpace(config.RunAnimatorStateName))
            {
                error = $"角色 {config.Id} 缺少 Run Animator 状态名";
                return false;
            }

            if (string.IsNullOrWhiteSpace(config.KnockdownAnimatorStateName))
            {
                error = $"角色 {config.Id} 缺少 Knockdown Animator 状态名";
                return false;
            }

            if (string.IsNullOrWhiteSpace(config.GetupAnimatorStateName))
            {
                error = $"角色 {config.Id} 缺少 Getup Animator 状态名";
                return false;
            }

            if (config.GroundHurtAnimatorStateNames == null
                || config.GroundHurtAnimatorStateNames.Count == 0)
            {
                error = $"角色 {config.Id} 缺少 GroundHurt Animator 状态名";
                return false;
            }

            if (config.AirborneHurtAnimatorStateNames == null
                || config.AirborneHurtAnimatorStateNames.Count != 4)
            {
                error = $"角色 {config.Id} 必须配置 4 个击飞 Animator 状态名";
                return false;
            }

            for (int i = 0; i < config.GroundHurtAnimatorStateNames.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(
                        config.GroundHurtAnimatorStateNames[i]))
                {
                    error = $"角色 {config.Id} 的 GroundHurt Animator 状态名 {i} 为空";
                    return false;
                }
            }

            for (int i = 0; i < config.AirborneHurtAnimatorStateNames.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(
                        config.AirborneHurtAnimatorStateNames[i]))
                {
                    error = $"角色 {config.Id} 的击飞 Animator 状态名 {i} 为空";
                    return false;
                }
            }

            if (config.Attacks == null || config.Attacks.Count == 0)
            {
                error = $"角色 {config.Id} 没有攻击配置";
                return false;
            }

            string[] attackStateNames = new string[config.Attacks.Count];

            for (int i = 0; i < config.Attacks.Count; i++)
            {
                BattleAttackConfig attack = config.Attacks[i];

                if (attack == null
                    || attack.Sequence <= 0
                    || attack.Sequence > attackStateNames.Length
                    || string.IsNullOrWhiteSpace(attack.AnimatorStateName))
                {
                    error = $"角色 {config.Id} 的攻击 Animator 状态名无效";
                    return false;
                }

                attackStateNames[attack.Sequence - 1] =
                    attack.AnimatorStateName;
            }

            definition = new CharacterAnimationDefinition
            {
                IdleStateName = config.IdleAnimatorStateName,
                RunStateName = config.RunAnimatorStateName,
                KnockdownStateName = config.KnockdownAnimatorStateName,
                GetupStateName = config.GetupAnimatorStateName,
                AttackStateNames = attackStateNames,
                GroundHurtStateNames =
                    config.GroundHurtAnimatorStateNames.ToArray(),
                AirborneHurtStateNames =
                    config.AirborneHurtAnimatorStateNames.ToArray()
            };

            return true;
        }

        private static bool TryBuildAttackDefinition(BattleAttackConfig source,out AttackDefinition definition, out string error)
        {
            definition = null;
            error = null;
            if (source.DurationSeconds <= 0f)
            {
                error = $"攻击 {source.Sequence} 的持续时间必须大于 0。";
                return false;
            }

            if (!IsValidTimeWindow(source.ComboWindowStartSeconds,source.ComboWindowEndSeconds,source.DurationSeconds))
            {
                error = $"攻击 {source.Sequence} 的连招窗口无效。";
                return false;
            }

            if (!IsValidMovementCancelWindow(
                    source.MovementCancelWindowStartSeconds,
                    source.MovementCancelWindowEndSeconds,
                    source.DurationSeconds))
            {
                error = $"攻击 {source.Sequence} 的移动取消窗口无效";
                return false;
            }

            if (!TryBuildHitWindows(source,out HitWindowDefinition[] hitWindows,out error))
            {
                return false;
            }

            if (!TryBuildMotionKeys(source,out AttackMotionKey[] motionKeys,out error))
            {
                return false;
            }

            definition = new AttackDefinition
            {
                DurationSeconds = source.DurationSeconds,
                ComboWindowStartSeconds =source.ComboWindowStartSeconds,
                ComboWindowEndSeconds =source.ComboWindowEndSeconds,
                MovementCancelWindowStartSeconds =
                    source.MovementCancelWindowStartSeconds,
                MovementCancelWindowEndSeconds =
                    source.MovementCancelWindowEndSeconds,
                HitWindows = hitWindows,
                MotionKeys = motionKeys
            };

            return true;
        }

        private static bool TryBuildHitWindows(BattleAttackConfig source,out HitWindowDefinition[] hitWindows,out string error)
        {
            hitWindows = Array.Empty<HitWindowDefinition>();
            error = null;
            if (source.HitWindows == null ||source.HitWindows.Count == 0)
            {
                return true;
            }

            List<HitWindowDefinition> result =new List<HitWindowDefinition>(source.HitWindows.Count);

            for (int i = 0; i < source.HitWindows.Count; i++)
            {
                BattleHitWindowConfig sourceWindow =source.HitWindows[i];

                if (sourceWindow == null)
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} 为空。";
                    return false;
                }

                if (!IsValidTimeWindow(sourceWindow.StartSeconds,sourceWindow.EndSeconds,source.DurationSeconds))
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} 无效。";
                    return false;
                }

                if (sourceWindow.EndSeconds <= sourceWindow.StartSeconds)
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} 持续时间无效。";
                    return false;
                }

                if (!IsFinite(sourceWindow.Damage)
                    || sourceWindow.Damage < 0f)
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} 伤害参数无效";
                    return false;
                }

                if (!TryBuildReactionDefinition(
                        sourceWindow.GroundReaction,
                        out HitReactionDefinition groundReaction,
                        out error))
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} GroundReaction 无效：{error}";
                    return false;
                }

                if (!TryBuildReactionDefinition(
                        sourceWindow.AirborneReaction,
                        out HitReactionDefinition airborneReaction,
                        out error))
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} AirborneReaction 无效：{error}";
                    return false;
                }

                HitReactionDefinition knockdownReaction = null;

                if (sourceWindow.IsSweepAttack)
                {
                    if (!TryBuildReactionDefinition(
                            sourceWindow.KnockdownReaction,
                            out knockdownReaction,
                            out error))
                    {
                        error =
                            $"攻击 {source.Sequence} 的伤害窗口 {i} KnockdownReaction 无效：{error}";
                        return false;
                    }

                    if (knockdownReaction.LaunchVelocityY <= 0f)
                    {
                        error =
                            $"攻击 {source.Sequence} 的伤害窗口 {i} KnockdownReaction 必须提供正的 LaunchVelocityY";
                        return false;
                    }
                }

                if (!TryBuildBoxDefinition(
                        sourceWindow.HitBox,
                        out BattleBoxDefinition hitBox,
                        out error))
                {
                    error =
                        $"攻击 {source.Sequence} 的伤害窗口 {i} 的攻击框配置无效：{error}";
                    return false;
                }

                result.Add(new HitWindowDefinition
                {
                    StartSeconds = sourceWindow.StartSeconds,
                    EndSeconds = sourceWindow.EndSeconds,
                    Damage = sourceWindow.Damage,
                    GroundReaction = groundReaction,
                    AirborneReaction = airborneReaction,
                    KnockdownReaction = knockdownReaction,
                    IsSweepAttack = sourceWindow.IsSweepAttack,
                    HitBox = hitBox
                });
            }
            hitWindows = result.ToArray();
            return true;
        }

        private static bool TryBuildReactionDefinition(
            BattleReactionConfig source,
            out HitReactionDefinition definition,
            out string error)
        {
            definition = null;
            error = null;

            if (source == null)
            {
                error = "受击配置不能为空";
                return false;
            }

            if (!IsFinite(source.HitStunSeconds)
                || source.HitStunSeconds <= 0f
                || !IsFinite(source.LaunchVelocityY)
                || !IsFinite(source.KnockbackDistanceX)
                || source.KnockbackDistanceX < 0f
                || !IsFinite(source.KnockbackDistanceZ)
                || !IsFinite(source.KnockbackDurationSeconds)
                || source.KnockbackDurationSeconds <= 0f)
            {
                error = "受击参数必须是合法数值";
                return false;
            }

            definition = new HitReactionDefinition
            {
                HitStunSeconds = source.HitStunSeconds,
                LaunchVelocityY = source.LaunchVelocityY,
                KnockbackDistanceX = source.KnockbackDistanceX,
                KnockbackDistanceZ = source.KnockbackDistanceZ,
                KnockbackDurationSeconds = source.KnockbackDurationSeconds
            };

            return true;
        }

        private static bool TryBuildMotionKeys(BattleAttackConfig source,out AttackMotionKey[] motionKeys,out string error)
        {
            motionKeys = Array.Empty<AttackMotionKey>();
            error = null;
            if (source.MotionKeys == null ||source.MotionKeys.Count == 0)
            {
                return true;
            }

            List<AttackMotionKey> result =new List<AttackMotionKey>(source.MotionKeys.Count);

            float previousTime = -1f;
            for (int i = 0; i < source.MotionKeys.Count; i++)
            {
                //BattleMotionKeyConfig是啥？
                BattleMotionKeyConfig sourceKey = source.MotionKeys[i];

                if (sourceKey == null)
                {
                    error =
                        $"攻击 {source.Sequence} 的位移关键点 {i} 为空。";
                    return false;
                }

                if (sourceKey.TimeSeconds < 0f || sourceKey.TimeSeconds > source.DurationSeconds)
                {
                    error =
                        $"攻击 {source.Sequence} 的位移关键点 {i} 超出时间范围。";
                    return false;
                }

                if (sourceKey.TimeSeconds < previousTime)
                {
                    error =
                        $"攻击 {source.Sequence} 的位移关键点时间未递增。";
                    return false;
                }

                result.Add(new AttackMotionKey
                {
                    TimeSeconds = sourceKey.TimeSeconds,
                    OffsetX = sourceKey.OffsetX,
                    OffsetY = sourceKey.OffsetY,
                    OffsetZ = sourceKey.OffsetZ
                });

                previousTime = sourceKey.TimeSeconds;
            }

            // 有位移轨迹时，第一点必须从攻击起点开始。
            if (!Approximately(result[0].TimeSeconds, 0f))
            {
                error =
                    $"攻击 {source.Sequence} 的位移轨迹必须从 0 秒开始。";
                return false;
            }

            motionKeys = result.ToArray();
            return true;
        }

        private static bool TryBuildBoxDefinition(
            BattleBoxConfig source,
            out BattleBoxDefinition definition,
            out string error)
        {
            definition = null;
            error = null;

            if (source == null)
            {
                error = "战斗框配置为空。";
                return false;
            }

            bool valuesAreFinite =
                IsFinite(source.OffsetX)
                && IsFinite(source.OffsetY)
                && IsFinite(source.OffsetZ)
                && IsFinite(source.HalfExtentX)
                && IsFinite(source.HalfExtentY)
                && IsFinite(source.HalfExtentZ);

            if (!valuesAreFinite)
            {
                error = "战斗框配置包含非法数值。";
                return false;
            }

            if (source.HalfExtentX <= 0f
                || source.HalfExtentY <= 0f
                || source.HalfExtentZ <= 0f)
            {
                error = "战斗框半尺寸必须大于 0。";
                return false;
            }

            definition = new BattleBoxDefinition
            {
                OffsetX = source.OffsetX,
                OffsetY = source.OffsetY,
                OffsetZ = source.OffsetZ,
                HalfExtentX = source.HalfExtentX,
                HalfExtentY = source.HalfExtentY,
                HalfExtentZ = source.HalfExtentZ
            };

            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsValidTimeWindow(float startSeconds,float endSeconds,float durationSeconds)
        {
            return startSeconds >= 0f && endSeconds >= startSeconds && endSeconds <= durationSeconds;
        }

        private static bool IsValidMovementCancelWindow(
            float startSeconds,
            float endSeconds,
            float durationSeconds)
        {
            // 0,0 是关闭窗口的约定，不应被当作非法配置。
            if (startSeconds == 0f && endSeconds == 0f)
            {
                return true;
            }

            return IsFinite(startSeconds)
                && IsFinite(endSeconds)
                && startSeconds >= 0f
                && endSeconds > startSeconds
                && endSeconds <= durationSeconds;
        }

        private static bool Approximately(float left, float right)
        {
            return Math.Abs(left - right) <= 0.0001f;
        }
    }
}
