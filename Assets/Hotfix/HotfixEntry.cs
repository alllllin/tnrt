using UnityEngine;
using Infrastructure.HotUpdate;

namespace Hotfix
{
    public static class HotfixEntry
    {
        public static void Run()
        {
            // 热更版本将开发奖励档位切换为 B，具体金额仍由服务器最终判定。
            HotfixGameplayBridge.RegisterAddGoldRewardProvider(
                () => AddGoldRewardType.DevelopmentB);
            Debug.Log("===== 热更代码加载成功，入口方法已执行vlast =====");
        }
    }
}
