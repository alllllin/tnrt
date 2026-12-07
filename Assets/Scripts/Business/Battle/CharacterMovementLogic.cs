using System;

namespace Business.Battle
{
    public readonly struct MovementIntent
    {
        public readonly float X;
        public readonly float Z;
        public readonly bool IsRequested;

        public MovementIntent(float x, float z)
        {
            X = x;
            Z = z;
            IsRequested = x * x + z * z > 0.001f;
        }
    }

    public readonly struct MovementResult
    {
        public readonly float DesiredX;
        public readonly float DesiredZ;
        public readonly float VelocityX;
        public readonly float VelocityZ;

        public MovementResult(
            float desiredX,
            float desiredZ,
            float velocityX,
            float velocityZ)
        {
            DesiredX = desiredX;
            DesiredZ = desiredZ;
            VelocityX = velocityX;
            VelocityZ = velocityZ;
        }
    }

    /// <summary>
    /// 只负责计算普通移动，不写入 BattleState。
    /// </summary>
    public sealed class CharacterMovementLogic
    {
        private readonly float _moveSpeed;

        public CharacterMovementLogic(float moveSpeed)
        {
            _moveSpeed = moveSpeed;
        }

        public MovementIntent ReadIntent(BattleInput input)
        {
            float moveX = input.moveDirX;
            float moveZ = input.moveDirZ;

            float sqrMagnitude = moveX * moveX + moveZ * moveZ;

            if (sqrMagnitude > 1f)
            {
                float magnitude = (float)Math.Sqrt(sqrMagnitude);
                moveX /= magnitude;
                moveZ /= magnitude;
            }

            return new MovementIntent(moveX, moveZ);
        }

        public MovementResult Evaluate(
            float deltaTime,
            float currentX,
            float currentZ,
            MovementIntent intent)
        {
            float desiredX =
                currentX + intent.X * _moveSpeed * deltaTime;

            float desiredZ =
                currentZ + intent.Z * _moveSpeed * deltaTime;

            float velocityX =
                (desiredX - currentX) / deltaTime;

            float velocityZ =
                (desiredZ - currentZ) / deltaTime;

            return new MovementResult(
                desiredX,
                desiredZ,
                velocityX,
                velocityZ
            );
        }
    }
}