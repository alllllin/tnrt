using Fusion;
using UnityEngine;

namespace Infrastructure.Network.FusionSmoke
{
    /// <summary>
    /// Fusion 网络测试对象。
    /// 只用于验证输入是否到达服务器，以及服务器状态是否能同步回客户端。
    /// </summary>
    public class FusionSmokePlayer : NetworkBehaviour
    {
        [Networked]
        public int ServerTick { get; set; }

        [Networked]
        public int AcceptedPulseCount { get; set; }

        [Networked]
        public int LastInputTick { get; set; }

        private int _lastObservedPulseCount = -1;

        public override void FixedUpdateNetwork()
        {
            // 只有服务器可以修改权威网络状态。
            if (!HasStateAuthority)
            {
                return;
            }

            ServerTick = Runner.Tick.Raw;

            if (GetInput<FusionSmokeInput>(out var input)
                && input.Buttons.IsSet(FusionSmokeInput.PulseButton))
            {
                AcceptedPulseCount++;
                LastInputTick = Runner.Tick.Raw;
            }
        }

        public override void Render()
        {
            if (HasStateAuthority || _lastObservedPulseCount == AcceptedPulseCount)
            {
                return;
            }

            _lastObservedPulseCount = AcceptedPulseCount;

            Debug.Log(
                $"[FusionSmoke] 客户端收到服务器状态：AcceptedPulseCount={AcceptedPulseCount}, LastInputTick={LastInputTick}");
        }
    }
}
