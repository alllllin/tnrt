using System;

namespace Infrastructure.HotUpdate
{
    /// <summary>
    /// 加金币功能使用的奖励档位，实际金额由服务器配置决定。
    /// </summary>
    public enum AddGoldRewardType
    {
        DevelopmentA = 1,
        DevelopmentB = 2
    }

    /// <summary>
    /// AOT 与 Hotfix 之间的最小桥接，只传递可变玩法策略。
    /// </summary>
    public static class HotfixGameplayBridge
    {
        private static Func<AddGoldRewardType> _rewardTypeProvider;

        public static void RegisterAddGoldRewardProvider(
            Func<AddGoldRewardType> provider)
        {
            _rewardTypeProvider = provider;
        }

        public static AddGoldRewardType GetAddGoldRewardType()
        {
            return _rewardTypeProvider?.Invoke()
                ?? AddGoldRewardType.DevelopmentA;
        }
    }
}
