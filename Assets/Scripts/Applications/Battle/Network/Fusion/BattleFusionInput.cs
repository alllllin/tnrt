using Fusion;
using Applications.Battle.Network.Protocol;
using Business.Battle;

namespace Applications.Battle.Network.Fusion
{
    /// <summary>
    /// BattleInputPacket 到 Fusion 输入结构的适配。
    /// 该类型属于 Battle 的 Fusion 适配层，不属于通用网络核心。
    /// </summary>
    public struct BattleFusionInput : INetworkInput
    {
        public sbyte MoveX;
        public sbyte MoveZ;
        public sbyte AttackDirectionX;
        public byte Buttons;

        public BattleInputPacket ToPacket()
        {
            return new BattleInputPacket(MoveX, MoveZ, AttackDirectionX, Buttons);
        }

        public BattleInput ToBattleInput()
        {
            return ToPacket().ToBattleInput();
        }

        public static BattleFusionInput FromBattleInput(BattleInput input)
        {
            BattleInputPacket packet = BattleInputPacket.FromBattleInput(input);

            return new BattleFusionInput
            {
                MoveX = packet.MoveX,
                MoveZ = packet.MoveZ,
                AttackDirectionX = packet.AttackDirectionX,
                Buttons = packet.Buttons
            };
        }
    }
}
