using System;
using Business.Battle;

namespace Applications.Battle.Network.Protocol
{
    /// <summary>
    /// BattleInput 的通用网络表示，不引用 Fusion 或 Unity。
    /// </summary>
    public readonly struct BattleInputPacket
    {
        public const byte AttackPressed = 1 << 0;
        public const byte SubstitutePressed = 1 << 1;

        public readonly sbyte MoveX;
        public readonly sbyte MoveZ;
        public readonly sbyte AttackDirectionX;
        public readonly byte Buttons;

        public BattleInputPacket(sbyte moveX, sbyte moveZ, sbyte attackDirectionX, byte buttons)
        {
            MoveX = moveX;
            MoveZ = moveZ;
            AttackDirectionX = attackDirectionX;
            Buttons = buttons;
        }

        public BattleInput ToBattleInput()
        {
            return new BattleInput
            {
                moveDirX = MoveX / 127f,
                moveDirZ = MoveZ / 127f,
                attackDirectionX = AttackDirectionX / 127f,
                attackPressed = (Buttons & AttackPressed) != 0,
                substitutePressed = (Buttons & SubstitutePressed) != 0
            };
        }

        public static BattleInputPacket FromBattleInput(BattleInput input)
        {
            byte buttons = 0;

            if (input.attackPressed)
            {
                buttons |= AttackPressed;
            }

            if (input.substitutePressed)
            {
                buttons |= SubstitutePressed;
            }

            return new BattleInputPacket(
                Quantize(input.moveDirX),
                Quantize(input.moveDirZ),
                Quantize(input.attackDirectionX),
                buttons);
        }

        private static sbyte Quantize(float value)
        {
            int result = (int)Math.Round(value * 127f);
            result = Math.Max(-127, Math.Min(127, result));
            return (sbyte)result;
        }
    }
}
