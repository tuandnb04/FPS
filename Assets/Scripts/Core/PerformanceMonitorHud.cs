using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Core
{
    /// <summary>
    /// Live CPU frame time, render Draw Calls / SetPass, and GC / Total RAM telemetry overlay
    /// driven by Unity.Profiling.ProfilerRecorder with [F3] toggle and deterministic disposal.
    /// </summary>
    public sealed class PerformanceMonitorHud : MonoBehaviour
    {
        public static PerformanceMonitorHud Instance { get; private set; }

        [SerializeField] private CanvasGroup containerGroup;
        [SerializeField] private TextMeshProUGUI statsText;
        [SerializeField] private bool startVisible;

        private ProfilerRecorder _mainThreadRecorder;
        private ProfilerRecorder _drawCallsRecorder;
        private ProfilerRecorder _setPassRecorder;
        private ProfilerRecorder _gcMemoryRecorder;
        private ProfilerRecorder _totalMemoryRecorder;
        private bool _recordersActive;

        private float _sampleTimer;
        private int _frameCounter;
        private float _frameTimeAccum;
        private readonly StringBuilder _sb = new(128);

        public float CurrentFps { get; private set; }
        public float MainThreadMs { get; private set; }
        public long GcMemoryMb { get; private set; }
        public bool IsOverlayVisible { get; private set; }

        public void Configure(CanvasGroup cg, TextMeshProUGUI text, bool initialVisible)
        {
            containerGroup = cg;
            statsText = text;
            startVisible = initialVisible;
            SetVisible(initialVisible);
        }

        public void SetDefaultVisible(bool visible)
        {
            startVisible = visible;
            SetVisible(visible);
        }

        public void SetVisible(bool visible)
        {
            IsOverlayVisible = visible;
            containerGroup.SetVisible(visible, blocksRaycasts: false);
            if (visible)
            {
                StartRecorders();
                SampleAndRenderText();
            }
            else
            {
                DisposeRecorders();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SetVisible(startVisible);
        }

        private void OnEnable()
        {
            if (IsOverlayVisible) StartRecorders();
        }

        private void OnDisable()
        {
            DisposeRecorders();
        }

        private void OnDestroy()
        {
            DisposeRecorders();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void StartRecorders()
        {
            if (_recordersActive) return;
            _recordersActive = true;
            _mainThreadRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _gcMemoryRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _totalMemoryRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
        }

        private void DisposeRecorders()
        {
            if (!_recordersActive) return;
            _recordersActive = false;
            if (_mainThreadRecorder.Valid) _mainThreadRecorder.Dispose();
            if (_drawCallsRecorder.Valid) _drawCallsRecorder.Dispose();
            if (_setPassRecorder.Valid) _setPassRecorder.Dispose();
            if (_gcMemoryRecorder.Valid) _gcMemoryRecorder.Dispose();
            if (_totalMemoryRecorder.Valid) _totalMemoryRecorder.Dispose();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                SetVisible(!IsOverlayVisible);
            }

            var unscaledDt = Time.unscaledDeltaTime;
            if (unscaledDt > 0f)
            {
                _frameCounter++;
                _frameTimeAccum += unscaledDt;
            }

            _sampleTimer += unscaledDt;
            if (_sampleTimer < 0.25f) return;

            SampleAndRenderText();
        }

        private void SampleAndRenderText()
        {
            if (_frameCounter > 0 && _frameTimeAccum > 0.0001f)
            {
                CurrentFps = _frameCounter / _frameTimeAccum;
            }
            _frameCounter = 0;
            _frameTimeAccum = 0f;
            _sampleTimer = 0f;

            MainThreadMs = _mainThreadRecorder.Valid
                ? (float)(GetRecorderFrameAverage(_mainThreadRecorder) * 1e-6d)
                : (CurrentFps > 0.1f ? 1000f / CurrentFps : 0f);

            var drawCalls = _drawCallsRecorder.Valid ? _drawCallsRecorder.LastValue : 0L;
            var setPasses = _setPassRecorder.Valid ? _setPassRecorder.LastValue : 0L;
            GcMemoryMb = _gcMemoryRecorder.Valid ? _gcMemoryRecorder.LastValue / (1024L * 1024L) : System.GC.GetTotalMemory(false) / (1024L * 1024L);
            var totalMb = _totalMemoryRecorder.Valid ? _totalMemoryRecorder.LastValue / (1024L * 1024L) : 0L;

            if (!IsOverlayVisible || statsText == null) return;

            _sb.Clear();
            _sb.Append("FPS ").Append(Mathf.RoundToInt(CurrentFps))
               .Append(" · CPU ").Append(MainThreadMs.ToString("F1")).Append("ms\n")
               .Append("DC ").Append(drawCalls).Append(" · SP ").Append(setPasses)
               .Append(" · RAM ").Append(GcMemoryMb).Append('/').Append(totalMb > 0 ? totalMb : GcMemoryMb).Append("MB");
            statsText.text = _sb.ToString();
        }

        private static double GetRecorderFrameAverage(ProfilerRecorder recorder)
        {
            var count = recorder.Capacity;
            if (count == 0) return 0d;
            double sum = 0d;
            var samples = 0;
            for (var i = 0; i < recorder.Count; i++)
            {
                sum += recorder.GetSample(i).Value;
                samples++;
            }
            return samples > 0 ? sum / samples : 0d;
        }
    }
}
