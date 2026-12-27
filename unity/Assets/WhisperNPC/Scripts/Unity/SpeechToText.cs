using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using Whisper;

namespace WhisperNpc
{
    public class TranscriptResult
    {
        public string text = "";
        public double sttMs;      // t1 → t2: time spent inside Whisper
        public string model = "";
        public bool failed;
    }

    /// <summary>
    /// FR-02 / FR-06: wraps whisper.unity's WhisperManager.
    /// Creates the manager from code so the model file comes from settings.json
    /// (whisper.unity does not allow changing the model after it is loaded).
    /// </summary>
    public class SpeechToText : MonoBehaviour
    {
        public WhisperManager Manager { get; private set; }
        public string ModelName { get; private set; } = "";
        public bool IsReady => Manager != null && Manager.IsLoaded;

        public async Task<bool> Init(VoiceSettings s)
        {
            Manager = await CreateManager(transform, s.modelFile, s.useGpu, s.initialPrompt);
            if (Manager == null) return false;
            ModelName = Path.GetFileNameWithoutExtension(s.modelFile);
            await WarmUp(Manager);
            return true;
        }

        public async Task<TranscriptResult> Transcribe(RecordedClip clip)
        {
            var r = new TranscriptResult { model = ModelName };
            if (!IsReady) { r.failed = true; return r; }

            long t1 = PushToTalkRecorder.Clock.ElapsedTicks;
            var samples = PadToMinimum(clip.samples, clip.frequency, clip.channels);
            var res = await Manager.GetTextAsync(samples, clip.frequency, clip.channels);
            r.sttMs = PushToTalkRecorder.TicksToMs(PushToTalkRecorder.Clock.ElapsedTicks - t1);

            if (res == null) { r.failed = true; return r; }
            r.text = res.Result.Trim();
            return r;
        }

        // ------------------------------------------------------------------ helpers (also used by the benchmark)

        /// <summary>whisper.cpp refuses input shorter than 1000 ms ("input is too short"), which made
        /// short commands like "Bye!" or "Yes." come back empty (issue I-13). Pad with silence to 1.1 s.</summary>
        public static float[] PadToMinimum(float[] samples, int frequency, int channels, float minSec = 1.1f)
        {
            int minLen = Mathf.CeilToInt(minSec * frequency) * channels;
            if (samples == null || samples.Length >= minLen) return samples;
            var padded = new float[minLen];
            System.Array.Copy(samples, padded, samples.Length);
            return padded;
        }

        /// <summary>Creates a WhisperManager on a new child object with the given model and waits until it is loaded.
        /// Returns null if the model file is missing or failed to load.</summary>
        public static async Task<WhisperManager> CreateManager(Transform parent, string modelFile, bool useGpu, string prompt)
        {
            var fullPath = Path.Combine(Application.streamingAssetsPath, modelFile);
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[WhisperNPC] Model not found: {fullPath}\n" +
                               "Download it from https://huggingface.co/ggerganov/whisper.cpp/tree/main " +
                               "and put it in Assets/StreamingAssets/Whisper/");
                return null;
            }

            var go = new GameObject("Whisper (" + Path.GetFileNameWithoutExtension(modelFile) + ")");
            go.SetActive(false); // so Awake (and model loading) waits until settings are applied
            go.transform.SetParent(parent, false);

            var m = go.AddComponent<WhisperManager>();
            m.ModelPath = modelFile;
            m.IsModelPathInStreamingAssets = true;
            m.language = "en";
            m.translateToEnglish = false;
            m.noContext = true;      // every command is independent
            m.singleSegment = true;  // commands are short
            m.enableTokens = false;
            m.initialPrompt = prompt;
            SetPrivate(m, "useGpu", useGpu);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            go.SetActive(true); // Awake → InitModel()
            while (m.IsLoading) await Task.Yield();

            if (!m.IsLoaded)
            {
                Debug.LogError("[WhisperNPC] Whisper failed to load " + modelFile);
                Object.Destroy(go);
                return null;
            }
            Debug.Log($"[WhisperNPC] Loaded {modelFile} (gpu={useGpu}) in {sw.ElapsedMilliseconds} ms");
            return m;
        }

        /// <summary>First inference is slower (Metal setup etc.), so run one before measuring.</summary>
        public static async Task WarmUp(WhisperManager m)
        {
            var noise = new float[PushToTalkRecorder.SampleRate];
            var rnd = new System.Random(1);
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rnd.NextDouble() - 0.5) * 0.002f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await m.GetTextAsync(noise, PushToTalkRecorder.SampleRate, 1);
            Debug.Log($"[WhisperNPC] Warm-up inference: {sw.ElapsedMilliseconds} ms");
        }

        static void SetPrivate(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) f.SetValue(target, value);
            else Debug.LogWarning($"[WhisperNPC] WhisperManager has no field '{field}' in this version — " +
                                  "set it in the Inspector instead.");
        }
    }
}
