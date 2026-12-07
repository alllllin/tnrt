using Fusion;
using UnityEngine;
using Applications.Battle.Network.Fusion;

namespace Presentation.BattlePresentation.Network
{
    /// <summary>
    /// Fusion render position reader. Network state remains data-only.
    /// </summary>
    public sealed class BattleFusionRenderPositionReader
    {
        private BattleFusionStateObject _boundStateObject;
        private NetworkBehaviour.PropertyReader<BattleFusionCharacterState> _playerReader;
        private NetworkBehaviour.PropertyReader<BattleFusionCharacterState> _opponentReader;

        public bool TryReadInterpolatedPositions(
            BattleFusionStateObject stateObject,
            out Vector3 playerPosition,
            out Vector3 opponentPosition)
        {
            playerPosition = Vector3.zero;
            opponentPosition = Vector3.zero;

            if (stateObject == null
                || !stateObject.TryGetSnapshotsBuffers(
                    out NetworkBehaviourBuffer from,
                    out NetworkBehaviourBuffer to,
                    out float alpha))
            {
                return false;
            }

            EnsureReaders(stateObject);

            BattleFusionCharacterState fromPlayer = from.Read(_playerReader);
            BattleFusionCharacterState toPlayer = to.Read(_playerReader);
            BattleFusionCharacterState fromOpponent = from.Read(_opponentReader);
            BattleFusionCharacterState toOpponent = to.Read(_opponentReader);

            float clampedAlpha = Mathf.Clamp01(alpha);
            playerPosition = Vector3.Lerp(
                DecodePosition(fromPlayer),
                DecodePosition(toPlayer),
                clampedAlpha);
            opponentPosition = Vector3.Lerp(
                DecodePosition(fromOpponent),
                DecodePosition(toOpponent),
                clampedAlpha);
            return true;
        }

        private void EnsureReaders(BattleFusionStateObject stateObject)
        {
            if (_boundStateObject == stateObject)
            {
                return;
            }

            _playerReader =
                stateObject.GetPropertyReader<BattleFusionCharacterState>(
                    nameof(BattleFusionStateObject.Player));
            _opponentReader =
                stateObject.GetPropertyReader<BattleFusionCharacterState>(
                    nameof(BattleFusionStateObject.Opponent));
            _boundStateObject = stateObject;
        }

        private static Vector3 DecodePosition(BattleFusionCharacterState state)
        {
            return new Vector3(
                Decode(state.PositionX, 1000f),
                Decode(state.PositionY, 1000f),
                Decode(state.PositionZ, 1000f));
        }

        private static float Decode(int value, float scale)
        {
            return value / scale;
        }
    }
}
