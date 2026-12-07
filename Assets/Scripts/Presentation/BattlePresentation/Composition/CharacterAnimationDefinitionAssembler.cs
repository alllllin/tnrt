using System;
using Data.CommonData;
using Data.Config;
using Presentation.BattlePresentation;

namespace Presentation.BattlePresentation.Composition
{
    /// <summary>
    /// 将角色配置中的 Animator 状态名组装为表现层映射。
    /// 不创建 Animator，也不参与战斗业务逻辑。
    /// </summary>
    public static class CharacterAnimationDefinitionAssembler
    {
        public static bool TryCreateCharacterAnimationDefinition(
            int characterId,
            out CharacterAnimationDefinition definition,
            out string error)
        {
            definition = null;
            error = null;

            if (ConfigManager.Instance == null || !ConfigManager.Instance.IsInitialized)
            {
                error = "配置模块尚未初始化。";
                return false;
            }

            BattleCharacterConfig config =
                ConfigManager.Instance.GetConfig<BattleCharacterConfig>(characterId);

            if (config == null)
            {
                error = $"找不到角色配置，角色 ID: {characterId}";
                return false;
            }

            return TryBuildCharacterAnimationDefinition(config, out definition, out error);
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
                if (string.IsNullOrWhiteSpace(config.GroundHurtAnimatorStateNames[i]))
                {
                    error = $"角色 {config.Id} 的 GroundHurt Animator 状态名 {i} 为空";
                    return false;
                }
            }

            for (int i = 0; i < config.AirborneHurtAnimatorStateNames.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(config.AirborneHurtAnimatorStateNames[i]))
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

                attackStateNames[attack.Sequence - 1] = attack.AnimatorStateName;
            }

            definition = new CharacterAnimationDefinition
            {
                IdleStateName = config.IdleAnimatorStateName,
                RunStateName = config.RunAnimatorStateName,
                KnockdownStateName = config.KnockdownAnimatorStateName,
                GetupStateName = config.GetupAnimatorStateName,
                AttackStateNames = attackStateNames,
                GroundHurtStateNames = config.GroundHurtAnimatorStateNames.ToArray(),
                AirborneHurtStateNames = config.AirborneHurtAnimatorStateNames.ToArray()
            };

            return true;
        }
    }
}
