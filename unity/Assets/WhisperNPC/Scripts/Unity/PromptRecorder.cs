using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Records the test sentences once, so every Whisper model can later be compared
    /// on exactly the same audio (WhisperBenchmark reads the manifest this writes).
    ///
    /// Use it in its own scene with only: a GameObject with PushToTalkRecorder + PromptRecorder.
    /// Hold V and read the sentence on screen. → / N = next, ← / B = back. Hold V again on a prompt to re-record it.
    /// Clips: {persistentDataPath}/WhisperNPC/clips/{speaker}/NNN.wav + manifest.csv
    /// </summary>
    [RequireComponent(typeof(PushToTalkRecorder))]
    public class PromptRecorder : MonoBehaviour
    {
        [Tooltip("Folder name for this speaker, e.g. zerda, speaker2, speaker3")]
        public string speaker = "zerda";
        [Tooltip("Condition label written to the manifest, e.g. quiet / noise / robust")]
        public string condition = "quiet";
        [Tooltip("Prompt file in StreamingAssets/WhisperNPC (test_commands.txt or robustness_commands.txt)")]
        public string promptFile = "test_commands.txt";

        PushToTalkRecorder _recorder;
        DialogueConfig _dialogue;
        List<TestCommand> _prompts;
        int _index;
        string _dir, _manifest, _info = "";
        readonly HashSet<int> _done = new HashSet<int>();

        void Start()
        {
            var settings = VoiceSettings.Load();
            _recorder = GetComponent<PushToTalkRecorder>();
            _recorder.Init(settings);
            _recorder.OnClipReady += Save;

            _dialogue = VoiceSettings.LoadDialogue();
            _prompts = TestCommands.Parse(System.IO.File.ReadAllText(VoiceSettings.StreamingPath(promptFile)))
                .FindAll(c => !c.isNoisyVariant);
            _dir = VoiceSettings.DataPath(Path.Combine("clips", speaker, condition));
            _manifest = Path.Combine(VoiceSettings.DataPath("clips"), "manifest.csv");
            if (!File.Exists(_manifest))
                File.WriteAllText(_manifest, "file,speaker,condition,npc,intent,text\n");

            for (int i = 0; i < _prompts.Count; i++)
                if (File.Exists(ClipPath(i))) _done.Add(i);
            Debug.Log($"[WhisperNPC] {_prompts.Count} prompts, saving to {_dir}");
        }

        string ClipPath(int i) => Path.Combine(_dir, i.ToString("000") + ".wav");

        void Save(RecordedClip clip)
        {
            if (clip.rejected) { _info = "Rejected: " + clip.rejectReason + " — try again"; return; }

            var p = _prompts[_index];
            var path = ClipPath(_index);
            bool existed = File.Exists(path);
            WavUtility.Save(path, clip.samples, clip.frequency, clip.channels);
            if (!existed)
            {
                var rel = Path.Combine(speaker, condition, Path.GetFileName(path));
                File.AppendAllText(_manifest, string.Join(",", InteractionLogger.Csv(rel), speaker, condition,
                    p.npcField, p.expectedIntent, InteractionLogger.Csv(p.text)) + "\n");
            }
            _done.Add(_index);
            _info = $"Saved {Path.GetFileName(path)} ({clip.durationSec:0.0} s)";
            if (_index < _prompts.Count - 1) _index++;
        }

        void Update()
        {
            if (_recorder.IsRecording) return;
            if (Pressed(KeyCode.RightArrow) || Pressed(KeyCode.N)) _index = Mathf.Min(_index + 1, _prompts.Count - 1);
            if (Pressed(KeyCode.LeftArrow) || Pressed(KeyCode.B)) _index = Mathf.Max(_index - 1, 0);
        }

        static bool Pressed(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            switch (k)
            {
                case KeyCode.RightArrow: return kb.rightArrowKey.wasPressedThisFrame;
                case KeyCode.LeftArrow: return kb.leftArrowKey.wasPressedThisFrame;
                case KeyCode.N: return kb.nKey.wasPressedThisFrame;
                case KeyCode.B: return kb.bKey.wasPressedThisFrame;
                default: return false;
            }
#else
            return Input.GetKeyDown(k);
#endif
        }

        void OnGUI()
        {
            if (_prompts == null || _prompts.Count == 0) return;
            var p = _prompts[_index];
            var big = new GUIStyle(GUI.skin.label) { fontSize = 32, wordWrap = true };
            GUILayout.BeginArea(new Rect(40, 40, Screen.width - 80, Screen.height - 80));
            GUILayout.Label($"Speaker: {speaker} / {condition}    Prompt {_index + 1}/{_prompts.Count}    " +
                            $"recorded: {_done.Count}/{_prompts.Count}" + (_done.Contains(_index) ? "   ✔ (V again to re-record)" : ""));
            GUILayout.Space(20);
            var q = _dialogue?.Find(p.context);
            if (q != null && q.texts.Count > 0)
                GUILayout.Label($"{q.npc} asks: \"{q.texts[0]}\"   — answer with:");
            GUILayout.Label($"[{p.npc}]  \"{p.text}\"", big);
            GUILayout.Space(20);
            GUILayout.Label(_recorder.IsRecording ? "● RECORDING — release V when done" : "Hold V and read the sentence.  ←/B back   →/N next");
            if (_recorder.IsRecording)
                GUILayout.HorizontalSlider(Mathf.Clamp01(_recorder.CurrentLevel * 10f), 0f, 1f);
            GUILayout.Label(_info);
            GUILayout.EndArea();
        }
    }
}
