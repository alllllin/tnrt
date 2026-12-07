using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Presentation.BattlePresentation.Network
{
    /// <summary>
    /// Independent development overlay for network battle diagnostics.
    /// It is intentionally separate from the player-facing BattleHUD.
    /// </summary>
    public sealed class NetworkDiagnosticsOverlay : MonoBehaviour
    {
        private const int MaxLogLines = 8;
        private const string ToggleHint = "F3: toggle";

        private readonly object _logLock = new object();
        private readonly Queue<string> _logLines = new Queue<string>();

        private GameObject _panel;
        private TextMeshProUGUI _metricsText;
        private TextMeshProUGUI _logsText;
        private float _frameSampleTime;
        private int _frameSampleCount;
        private float _fps;
        private float _frameTimeMs;
        private TMP_FontAsset _fontAsset;
        private bool _initialized;

        public static NetworkDiagnosticsOverlay Create(
            Transform lifecycleOwner,
            TMP_FontAsset fontAsset)
        {
            if (!Application.isEditor && !Debug.isDebugBuild)
            {
                return null;
            }

            NetworkDiagnosticsOverlay existing =
                FindObjectOfType<NetworkDiagnosticsOverlay>();
            if (existing != null)
            {
                return existing;
            }

            GameObject overlayObject = new GameObject(nameof(NetworkDiagnosticsOverlay));
            if (lifecycleOwner != null)
            {
                overlayObject.transform.SetParent(lifecycleOwner, false);
            }

            NetworkDiagnosticsOverlay overlay =
                overlayObject.AddComponent<NetworkDiagnosticsOverlay>();
            overlay.Initialize(fontAsset);
            return overlay;
        }

        private void Awake()
        {
            Application.logMessageReceived += OnLogMessageReceived;
        }

        private void Initialize(TMP_FontAsset fontAsset)
        {
            if (_initialized)
            {
                return;
            }

            _fontAsset = fontAsset;
            BuildUi();
            _initialized = true;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLogMessageReceived;
        }

        private void Update()
        {
            UpdateFramePerformance();

            if (Input.GetKeyDown(KeyCode.F3))
            {
                _panel.SetActive(!_panel.activeSelf);
            }

            if (!_panel.activeSelf)
            {
                return;
            }

            NetworkDiagnosticsSnapshot diagnostics =
                NetworkDiagnosticsTelemetry.Read(Time.realtimeSinceStartup);

            _metricsText.text = BuildMetricsText(diagnostics);
            _logsText.text = BuildLogsText();
        }

        private void UpdateFramePerformance()
        {
            float deltaTime = Time.unscaledDeltaTime;
            _frameTimeMs = deltaTime * 1000f;
            _frameSampleTime += deltaTime;
            _frameSampleCount++;

            if (_frameSampleTime < 0.25f)
            {
                return;
            }

            _fps = _frameSampleCount / _frameSampleTime;
            _frameSampleTime = 0f;
            _frameSampleCount = 0;
        }

        private string BuildMetricsText(NetworkDiagnosticsSnapshot diagnostics)
        {
            string snapshotAge = diagnostics.SnapshotAgeMs < 0f
                ? "N/A"
                : $"{diagnostics.SnapshotAgeMs:0} ms";

            string runnerStatus = diagnostics.RunnerRunning ? "Running" : "Stopped";

            return
                $"FPS             {_fps:0.0}    Frame {_frameTimeMs:0.0} ms\n" +
                $"Runner          {runnerStatus}\n" +
                $"Phase           {diagnostics.Phase}\n" +
                $"Runner Tick     {diagnostics.RunnerTick}\n" +
                $"Simulation Tick {diagnostics.SimulationTick}\n" +
                $"Snapshot Tick   {diagnostics.LastSnapshotTick}\n" +
                $"Local/Sim Gap    {diagnostics.TickGap}\n" +
                $"Snapshot Age    {snapshotAge}\n" +
                $"Snapshots       {diagnostics.SnapshotAdvanceCount} advanced / " +
                $"{diagnostics.SnapshotObservationCount} observed\n" +
                $"Input Callbacks  {diagnostics.InputSubmittedCount} sent / " +
                $"{diagnostics.InputMissingCount} missing\n" +
                "RTT             N/A (measurement pending)\n" +
                "Correction      N/A (prediction disabled)";
        }

        private string BuildLogsText()
        {
            string[] lines;
            lock (_logLock)
            {
                lines = new string[_logLines.Count];
                _logLines.CopyTo(lines, 0);
            }

            if (lines.Length == 0)
            {
                return "Recent network logs\nNo tagged logs yet.";
            }

            return "Recent network logs\n" + string.Join("\n", lines);
        }

        private void OnLogMessageReceived(
            string condition,
            string stackTrace,
            LogType type)
        {
            if (!IsNetworkLog(condition))
            {
                return;
            }

            string singleLine = condition
                .Replace("\r", " ")
                .Replace("\n", " ");

            if (singleLine.Length > 150)
            {
                singleLine = singleLine.Substring(0, 147) + "...";
            }

            string prefix = type == LogType.Error || type == LogType.Exception
                ? "[E] "
                : type == LogType.Warning ? "[W] " : "";

            lock (_logLock)
            {
                _logLines.Enqueue(prefix + singleLine);
                while (_logLines.Count > MaxLogLines)
                {
                    _logLines.Dequeue();
                }
            }
        }

        private static bool IsNetworkLog(string condition)
        {
            return condition.IndexOf("[BattleFusion]", StringComparison.OrdinalIgnoreCase) >= 0
                || condition.IndexOf("[BattleControl]", StringComparison.OrdinalIgnoreCase) >= 0
                || condition.IndexOf("[NetTrace]", StringComparison.OrdinalIgnoreCase) >= 0
                || condition.IndexOf("[FusionSmoke]", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void BuildUi()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 5000;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panel = new GameObject("Panel");
            _panel.transform.SetParent(transform, false);

            RectTransform panelRect = _panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(1f, 1f);
            panelRect.anchorMax = new Vector2(1f, 1f);
            panelRect.pivot = new Vector2(1f, 1f);
            panelRect.anchoredPosition = new Vector2(-24f, -24f);
            panelRect.sizeDelta = new Vector2(440f, 410f);

            Image background = _panel.AddComponent<Image>();
            background.color = new Color(0.025f, 0.035f, 0.05f, 0.92f);
            background.raycastTarget = false;

            TextMeshProUGUI title = CreateText(
                "Title",
                "NETWORK DIAGNOSTICS    " + ToggleHint,
                20,
                new Color(0.45f, 0.95f, 0.75f),
                16f,
                30f);
            title.fontStyle = FontStyles.Bold;

            _metricsText = CreateText(
                "Metrics",
                string.Empty,
                16,
                new Color(0.9f, 0.94f, 0.98f),
                52f,
                230f);

            _logsText = CreateText(
                "Logs",
                string.Empty,
                13,
                new Color(0.75f, 0.8f, 0.88f),
                292f,
                102f);
        }

        private TextMeshProUGUI CreateText(
            string objectName,
            string text,
            int fontSize,
            Color color,
            float top,
            float height)
        {
            GameObject textObject = new GameObject(objectName);
            textObject.transform.SetParent(_panel.transform, false);

            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(18f, -top - height);
            rect.offsetMax = new Vector2(-18f, -top);

            TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            if (_fontAsset != null)
            {
                label.font = _fontAsset;
            }
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }
    }
}
