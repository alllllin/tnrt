using System;
using Applications.Battle.Network.Protocol;

namespace Presentation.BattlePresentation.Network
{
    /// <summary>
    /// Development-only counters shared by the network battle and its debug overlay.
    /// This class does not affect simulation or network state.
    /// </summary>
    public static class NetworkDiagnosticsTelemetry
    {
        private static readonly object Sync = new object();

        private static bool _runnerRunning;
        private static int _runnerTick = -1;
        private static int _simulationTick = -1;
        private static int _lastSnapshotTick = -1;
        private static int _tickGap;
        private static string _phase = "Waiting";
        private static float _lastSnapshotObservedAt = -1f;
        private static int _snapshotObservationCount;
        private static int _snapshotAdvanceCount;
        private static int _inputSubmittedCount;
        private static int _inputMissingCount;

        public static void Reset()
        {
            lock (Sync)
            {
                _runnerRunning = false;
                _runnerTick = -1;
                _simulationTick = -1;
                _lastSnapshotTick = -1;
                _tickGap = 0;
                _phase = "Waiting";
                _lastSnapshotObservedAt = -1f;
                _snapshotObservationCount = 0;
                _snapshotAdvanceCount = 0;
                _inputSubmittedCount = 0;
                _inputMissingCount = 0;
            }
        }

        public static void RecordRunnerState(bool running, int runnerTick)
        {
            lock (Sync)
            {
                _runnerRunning = running;
                _runnerTick = runnerTick;
            }
        }

        public static void RecordSnapshot(
            int simulationTick,
            BattleNetworkPhase phase,
            int runnerTick,
            float observedAt)
        {
            lock (Sync)
            {
                _simulationTick = simulationTick;
                _phase = phase.ToString();
                _tickGap = runnerTick - simulationTick;
                _snapshotObservationCount++;

                if (_lastSnapshotTick != simulationTick)
                {
                    _lastSnapshotTick = simulationTick;
                    _snapshotAdvanceCount++;
                    _lastSnapshotObservedAt = observedAt;
                }
            }
        }

        public static void RecordInputSubmitted()
        {
            lock (Sync)
            {
                _inputSubmittedCount++;
            }
        }

        public static void RecordInputMissing()
        {
            lock (Sync)
            {
                _inputMissingCount++;
            }
        }

        public static NetworkDiagnosticsSnapshot Read(float now)
        {
            lock (Sync)
            {
                float snapshotAgeMs = _lastSnapshotObservedAt < 0f
                    ? -1f
                    : Math.Max(0f, (now - _lastSnapshotObservedAt) * 1000f);

                return new NetworkDiagnosticsSnapshot(
                    _runnerRunning,
                    _runnerTick,
                    _simulationTick,
                    _lastSnapshotTick,
                    _tickGap,
                    _phase,
                    snapshotAgeMs,
                    _snapshotObservationCount,
                    _snapshotAdvanceCount,
                    _inputSubmittedCount,
                    _inputMissingCount);
            }
        }
    }

    public readonly struct NetworkDiagnosticsSnapshot
    {
        public readonly bool RunnerRunning;
        public readonly int RunnerTick;
        public readonly int SimulationTick;
        public readonly int LastSnapshotTick;
        public readonly int TickGap;
        public readonly string Phase;
        public readonly float SnapshotAgeMs;
        public readonly int SnapshotObservationCount;
        public readonly int SnapshotAdvanceCount;
        public readonly int InputSubmittedCount;
        public readonly int InputMissingCount;

        public NetworkDiagnosticsSnapshot(
            bool runnerRunning,
            int runnerTick,
            int simulationTick,
            int lastSnapshotTick,
            int tickGap,
            string phase,
            float snapshotAgeMs,
            int snapshotObservationCount,
            int snapshotAdvanceCount,
            int inputSubmittedCount,
            int inputMissingCount)
        {
            RunnerRunning = runnerRunning;
            RunnerTick = runnerTick;
            SimulationTick = simulationTick;
            LastSnapshotTick = lastSnapshotTick;
            TickGap = tickGap;
            Phase = phase;
            SnapshotAgeMs = snapshotAgeMs;
            SnapshotObservationCount = snapshotObservationCount;
            SnapshotAdvanceCount = snapshotAdvanceCount;
            InputSubmittedCount = inputSubmittedCount;
            InputMissingCount = inputMissingCount;
        }
    }
}
