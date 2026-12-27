using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// FR-06: everything you may want to change between test runs lives in
    /// StreamingAssets/WhisperNPC/settings.json — no code changes, no recompiles.
    /// </summary>
    [Serializable]
    public class VoiceSettings
    {
        [Header("Whisper")]
        public string modelFile = "Whisper/ggml-base.en.bin"; // relative to StreamingAssets
        public bool useGpu = true;                            // Metal on Apple Silicon
        public string initialPrompt = "Host, Date, Waiter, table for two, window table, bar, terrace, dance floor, pasta, pizza, tiramisu, menu, bill.";
        public List<string> benchmarkModels = new List<string>
            { "Whisper/ggml-tiny.en.bin", "Whisper/ggml-base.en.bin", "Whisper/ggml-small.en.bin" };

        [Header("Recording")]
        public float minClipSec = 0.3f;
        public float maxClipSec = 10f;
        public float silenceRms = 0.01f;   // clips quieter than this are rejected
        public bool saveClips;             // also save every push-to-talk clip as .wav

        [Header("Intent parser")]
        public float intentThreshold = 0.75f;
        public bool fuzzyMatching = true;  // false = exact keyword baseline
        public float functionWordWeight = 1f; // 1 = original formula; <1 down-weights "what/the/to..." (ablation)

        public const string Folder = "WhisperNPC";

        public static string StreamingPath(string file) =>
            Path.Combine(Application.streamingAssetsPath, Folder, file);

        /// <summary>Where logs / recorded clips go (outside the project, survives rebuilds).</summary>
        public static string DataPath(string sub)
        {
            var p = Path.Combine(Application.persistentDataPath, Folder, sub);
            Directory.CreateDirectory(p);
            return p;
        }

        public static VoiceSettings Load()
        {
            var path = StreamingPath("settings.json");
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[WhisperNPC] {path} not found, using defaults.");
                return new VoiceSettings();
            }
            var s = JsonUtility.FromJson<VoiceSettings>(File.ReadAllText(path));
            Debug.Log($"[WhisperNPC] Settings loaded: model={s.modelFile}, gpu={s.useGpu}, " +
                      $"τ={s.intentThreshold}, fuzzy={s.fuzzyMatching}, a={s.functionWordWeight}");
            return s;
        }

        public static IntentConfig LoadIntents()
        {
            var path = StreamingPath("intents.json");
            var cfg = JsonUtility.FromJson<IntentConfig>(File.ReadAllText(path));
            Debug.Log($"[WhisperNPC] {cfg.intents.Count} intents loaded from intents.json");
            return cfg;
        }

        public static DialogueConfig LoadDialogue()
        {
            var path = StreamingPath("dialogue.json");
            if (!File.Exists(path)) { Debug.LogWarning("[WhisperNPC] dialogue.json not found — NPCs won't ask questions."); return new DialogueConfig(); }
            var cfg = JsonUtility.FromJson<DialogueConfig>(File.ReadAllText(path));
            Debug.Log($"[WhisperNPC] {cfg.questions.Count} dialogue questions loaded");
            return cfg;
        }

        public static List<TestCommand> LoadTestCommands() =>
            TestCommands.Parse(File.ReadAllText(StreamingPath("test_commands.txt")));
    }
}
