using Infrastructure.Common;
using Applications.Procedure;
using Data.CommonData;
using System;
using System.Collections.Generic;
using Data.Config;

namespace Applications.Battle
{
    /// <summary>
    /// 当前阶段的本地战斗调试入口。
    /// 正式版本应由角色选择、匹配结果或网络模块创建 BattleContext。
    /// </summary>
    public static class BattleDebugEntry
    {
        /// <summary>
        /// 是否在全局初始化完成后直接进入战斗。
        /// 调试完成后应设置为 false。
        /// 这个enabled完全没用到？
        /// </summary>
        public const bool Enabled = false;

        public static bool TryEnterDefaultBattle()
        {
            if (!Enabled)
            {
                LogUtils.Info("[BattleDebugEntry] 本地直接进入战斗已关闭。");
                return false;
            }

            if (ProcedureManager.Instance == null)
            {
                LogUtils.Error("[BattleDebugEntry] ProcedureManager 实例为空，无法进入战斗。");
                return false;
            }

            if (!ProcedureManager.Instance.IsInState(ProcedureType.Launch))
            {
                LogUtils.Warning("[BattleDebugEntry] 当前不处于 Launch 状态，取消进入调试战斗。");
                return false;
            }

            ConfigManager configManager = ConfigManager.Instance;
            if (configManager == null || !configManager.IsInitialized)
            {
                LogUtils.Error("[BattleDebugEntry] ConfigManager 尚未初始化，无法预热战斗配置。");
                return false;
            }

            // 在流程更新阶段预热，避免在 Addressables 场景完成回调中同步加载。
            bool preloadSucceeded = configManager.PreloadSync(new List<Type>
            {
                typeof(BattleCharacterConfig),
                typeof(BattleGlobalConfig)
            });

            if (!preloadSucceeded)
            {
                LogUtils.Error("[BattleDebugEntry] Battle 配置预热失败，取消进入战斗。");
                return false;
            }

            // 进入场景前确认两张战斗配置表都已缓存，避免场景完成回调触发同步加载。
            if (!configManager.IsConfigPreloaded<BattleCharacterConfig>()
                || !configManager.IsConfigPreloaded<BattleGlobalConfig>())
            {
                LogUtils.Error("[BattleDebugEntry] Battle 配置未完成缓存，取消进入战斗。");
                return false;
            }

            // 调试阶段暂时固定使用角色 ID 1，并让双方使用同一个角色。
            BattleContext context = new BattleContext(
                playerCharacterId: 1,
                opponentCharacterId: 1,
                playerSpawnX: 0f,
                playerSpawnY: 0f,
                playerSpawnZ: 0f,
                opponentSpawnX: 4f,
                opponentSpawnY: 0f,
                opponentSpawnZ: 0f);

            LogUtils.Info("[BattleDebugEntry] 战斗配置预热完成，创建本地调试 BattleContext。");

            ProcedureManager.Instance.ChangeState(ProcedureType.Battle, context);

            return true;
        }
    }
}
