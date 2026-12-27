using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace WhisperNpc
{
    public class RecordedClip
    {
        public float[] samples;
        public int frequency;
        public int channels;
        public float durationSec;
        public float rms;
        public bool rejected;
        public string rejectReason = "";
        public long keyUpTicks;   // Stopwatch ticks when the key was released (t0)
        public long readyTicks;   // when the trimmed samples were ready (t1)
    }

    /// <summary>
    /// FR-01 / FR-05: records the microphone only while the talk key is held,
    /// at 16 kHz mono (what Whisper expects), trims to what was actually spoken
    /// and rejects clips that are too short or silent.
    /// Uses Unity's Microphone API directly (Microphone.Start / GetPosition).
    /// </summary>
    public class PushToTalkRecorder : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        [Tooltip("Talk key (new Input System).")]
        public UnityEngine.InputSystem.Key talkKey = UnityEngine.InputSystem.Key.V;
#else
        [Tooltip("Talk key (old Input Manager).")]
        public KeyCode talkKey = KeyCode.V;
#endif
        [Tooltip("Leave empty for the default microphone.")]
        public string microphoneDevice = "";
        public const int SampleRate = 16000;

        /// <summary>Set by the controller: recording is only allowed when this returns true
        /// (e.g. the player is next to an NPC). Null = always allowed.</summary>
        public Func<bool> canRecord;

        public event Action OnRecordingStarted;
        public event Action<RecordedClip> OnClipReady;

        public bool IsRecording { get; private set; }
        public float CurrentLevel { get; private set; } // live RMS, handy for a mic meter

        public static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static double TicksToMs(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        VoiceSettings _settings;
        AudioClip _clip;
        float _recordStart;
        readonly float[] _levelBuffer = new float[512];

        public void Init(VoiceSettings settings) => _settings = settings;

        void Start()
        {
            if (_settings == null) _settings = VoiceSettings.Load();
            if (Microphone.devices.Length == 0)
                Debug.LogError("[WhisperNPC] No microphone found. On macOS check System Settings → " +
                               "Privacy & Security → Microphone → Unity.");
            else
                Debug.Log("[WhisperNPC] Microphones: " + string.Join(", ", Microphone.devices));
        }

        bool KeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb[talkKey].isPressed;
#else
            return Input.GetKey(talkKey);
#endif
        }

        string Device => string.IsNullOrEmpty(microphoneDevice) ? null : microphoneDevice;

        void Update()
        {
            bool held = KeyHeld();

            if (!IsRecording && held && (canRecord == null || canRecord()))
                Begin();
            else if (IsRecording && (!held || Time.realtimeSinceStartup - _recordStart >= _settings.maxClipSec))
                End();

            if (IsRecording) UpdateLevel();
            else CurrentLevel = 0f;
        }

        void Begin()
        {
            // +1 s of buffer so we never wrap around inside maxClipSec
            int lengthSec = Mathf.CeilToInt(_settings.maxClipSec) + 1;
            _clip = Microphone.Start(Device, false, lengthSec, SampleRate);
            if (_clip == null)
            {
                Debug.LogError("[WhisperNPC] Microphone.Start failed.");
                return;
            }
            _recordStart = Time.realtimeSinceStartup;
            IsRecording = true;
            OnRecordingStarted?.Invoke();
        }

        void End()
        {
            long keyUp = Clock.ElapsedTicks;
            int recorded = Microphone.GetPosition(Device);
            Microphone.End(Device);
            IsRecording = false;

            var result = new RecordedClip
            {
                frequency = _clip.frequency,
                channels = _clip.channels,
                keyUpTicks = keyUp,
            };

            if (recorded <= 0)
            {
                result.samples = new float[0];
            }
            else
            {
                result.samples = new float[recorded * _clip.channels];
                _clip.GetData(result.samples, 0);
            }
            Destroy(_clip);
            _clip = null;

            result.durationSec = result.samples.Length / (float)(result.frequency * result.channels);
            result.rms = WavUtility.Rms(result.samples);

            if (result.durationSec < _settings.minClipSec)
            { result.rejected = true; result.rejectReason = $"too short ({result.durationSec:0.00}s)"; }
            else if (result.rms < _settings.silenceRms)
            { result.rejected = true; result.rejectReason = $"silent (rms {result.rms:0.0000})"; }

            result.readyTicks = Clock.ElapsedTicks;

            if (_settings.saveClips && !result.rejected)
            {
                var path = System.IO.Path.Combine(VoiceSettings.DataPath("clips/ptt"),
                    DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".wav");
                WavUtility.Save(path, result.samples, result.frequency, result.channels);
            }

            OnClipReady?.Invoke(result);
        }

        void UpdateLevel()
        {
            int pos = Microphone.GetPosition(Device);
            if (_clip == null || pos < _levelBuffer.Length) return;
            _clip.GetData(_levelBuffer, pos - _levelBuffer.Length);
            CurrentLevel = WavUtility.Rms(_levelBuffer);
        }

        void OnDisable()
        {
            if (IsRecording) Microphone.End(Device);
            IsRecording = false;
        }
    }
}
