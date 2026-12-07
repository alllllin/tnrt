using Fusion;

namespace Infrastructure.Network.FusionSmoke
{
    /// <summary>
    /// 仅用于验证 Fusion 输入链路的测试输入。
    /// 后续正式接入时，再替换为 BattleInput 的网络适配结构。
    /// </summary>
    public struct FusionSmokeInput : INetworkInput
    {
        public const int PulseButton = 0;

        public NetworkButtons Buttons;
    }
}
