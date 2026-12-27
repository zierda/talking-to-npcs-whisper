using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace WhisperNpc
{
    /// <summary>
    /// The glue (Figure 2 in the report). Put it on the Player together with
    /// PushToTalkRecorder, SpeechToText and DialogueDirector.
    ///
    ///   hold V near an NPC → record → release (t0) → trim/RMS (t1)
    ///   → Whisper (t2) → answer to an open question? (context parse) / intent parser
    ///   → mood gate → NPC reacts (t3) → CSV log
    /// </summary>
    [RequireComponent(typeof(PushToTalkRecorder), typeof(SpeechToText))]
    public class VoiceInteractionController : MonoBehaviour
    {
        [Tooltip("How close the player must be to an NPC to talk to it.")]
        public float talkRange = 4f;
        public bool showDebugOverlay = true;
        [Tooltip("Whose mood to show in the overlay.")]
        public string moodNpc = "Date";

        PushToTalkRecorder _recorder;
        SpeechToText _stt;
        DialogueDirector _dialogue;
        IntentParser _parser;
        VoiceSettings _settings;
        NpcAgent _target;       // NPC we are talking to right now
        bool _busy;             // a clip is being transcribed
        float _minFps = float.MaxValue; // PR-05: lowest frame rate while transcribing

        // overlay
        string _status = "Loading Whisper...";
        string _lastTranscript = "", _lastIntent = "", _lastTiming = "";

        async void Start()
        {
            _settings = VoiceSettings.Load();
            LlmClient.Reload();
            _ = LlmClient.WarmUp();
            _parser = new IntentParser(VoiceSettings.LoadIntents(), _settings.intentThreshold, _settings.fuzzyMatching, _settings.functionWordWeight);

            _dialogue = GetComponent<DialogueDirector>();
            if (_dialogue != null)
            {
                _dialogue.Init(VoiceSettings.LoadDialogue(), _parser);
                _dialogue.isBusy = () => _busy || (_recorder != null && _recorder.IsRecording);
            }

            _recorder = GetComponent<PushToTalkRecorder>();
            _recorder.Init(_settings);
            _recorder.canRecord = () => !_busy && _stt.IsReady && NearestNpc() != null;
            _recorder.OnRecordingStarted += HandleRecordingStarted;
            _recorder.OnClipReady += HandleClip;

            _stt = GetComponent<SpeechToText>();
            bool ok = await _stt.Init(_settings);
            _status = ok ? $"Ready ({_stt.ModelName}). Walk to an NPC and hold V to talk."
                         : "Whisper failed to load — check the Console.";
        }

        void Update()
        {
            if (_busy)
            {
                float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-5f);
                if (fps < _minFps) _minFps = fps;
            }
        }

        /// <summary>Which NPC the player is talking to. Not simply the nearest one: an NPC in front of
        /// the player is preferred, and a Date who is following / holding hands (always right next to
        /// the player) does not block talking to the Waiter or Host (issue I-14).</summary>
        NpcAgent NearestNpc()
        {
            NpcAgent best = null;
            float bestScore = float.MaxValue;
            foreach (var npc in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
            {
                var to = npc.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > talkRange) continue;
                float angle = d > 0.01f ? Vector3.Angle(transform.forward, to) : 0f;
                float score = d * (1f + angle / 90f);              // in front counts more than beside/behind
                if (npc.State == NpcState.Following || npc.State == NpcState.HoldingHands) score += 1.5f;
                if (score < bestScore) { bestScore = score; best = npc; }
            }
            // if someone near us asked a question, our next sentence goes to them (e.g. the Waiter asking for the order while the Date sits opposite)
            if (_dialogue != null && _dialogue.PendingNpc != null && _dialogue.PendingNpc != best &&
                Vector3.Distance(transform.position, _dialogue.PendingNpc.transform.position) <= talkRange)
                return _dialogue.PendingNpc;
            return best;
        }

        void HandleRecordingStarted()
        {
            _target = NearestNpc();
            if (_target != null && (_dialogue == null || _dialogue.PendingNpc != _target)) _target.OnListening();
            _status = $"Listening ({_target?.npcId})...";
        }

        // ---- test hook: the same path as a spoken line, without the microphone (RagSelfTest)
        string _typed;
        public bool IsIdle => !_busy && _stt != null && _stt.IsReady;
        public void SayTyped(NpcAgent npc, string text)
        {
            _target = npc;
            _typed = text;
            long now = PushToTalkRecorder.Clock.ElapsedTicks;
            HandleClip(new RecordedClip { keyUpTicks = now, readyTicks = now });
        }

        async void HandleClip(RecordedClip clip)
        {
            var npc = _target;
            if (npc == null) return;
            double trimMs = PushToTalkRecorder.TicksToMs(clip.readyTicks - clip.keyUpTicks);
            _dialogue?.NotifyActivity(npc);

            // FR-05 (part 1): silent / too short → ask again without calling Whisper
            if (clip.rejected)
            {
                npc.Say(PickUnknown(npc));
                _status = "Clip rejected: " + clip.rejectReason;
                InteractionLogger.Log(npc.npcId, _stt.ModelName, clip, null, null, "", npc.mood, false, trimMs, 0, 0,
                    PushToTalkRecorder.TicksToMs(PushToTalkRecorder.Clock.ElapsedTicks - clip.keyUpTicks), -1f);
                return;
            }

            _minFps = float.MaxValue;
            _busy = true;
            npc.OnThinking();
            _status = "Transcribing...";

            string typed = _typed; _typed = null;   // set only by RagSelfTest
            var stt = typed != null ? new TranscriptResult { text = typed, model = "typed" } : await _stt.Transcribe(clip);

            var sw = Stopwatch.StartNew();
            IntentResult intent;
            string reply = null, context = "";
            bool refused = false;

            // 1) Is this an answer to a question the NPC just asked? (context-restricted parse)
            // AIN4312: "How much is the steak?" is a question for the menu search, not an order
            bool menu = npc.npcId == "Waiter" && !stt.failed && LlmClient.IsMenuQuestion(stt.text);
            var answer = _dialogue != null && !menu ? _dialogue.TryAnswer(stt.text, npc) : null;
            if (answer != null)
            {
                intent = answer.result;
                reply = answer.reply;
                context = answer.questionId;
            }
            else
            {
                // 2) Normal open parse over all intents this NPC accepts
                intent = _parser.Parse(stt.text, npc.npcId);
            }
            double parseMs = sw.Elapsed.TotalMilliseconds;

            long beforeReact = PushToTalkRecorder.Clock.ElapsedTicks;
            if (answer != null)
            {
                if (!string.IsNullOrEmpty(reply)) npc.Say(reply);
            }
            else if (menu && await SayLlm(npc, stt)) context = "llm";
            else if (this == null || npc == null) { _busy = false; return; }
            else if (!intent.Accepted)
            {
                // AIN4312: the parser found no command, so the fine-tuned LLM answers freely (text only, never an action).
                // No answer in time → FR-05 (part 2): "could you say that again?" (an open question stays open)
                context = await SayLlm(npc, stt) ? "llm" : "llm_failed";
                if (this == null || npc == null) { _busy = false; return; }   // the scene was closed while waiting
                if (context == "llm_failed") npc.Say(PickUnknown(npc));
            }
            else
            {
                var def = _parser.Config.Find(intent.intent);
                bool keepOpen = _dialogue != null && _dialogue.KeepsOpen(npc, intent.intent);
                // AIN4312: only roughly like a command and its key word is missing ("Can I charge my phone?" ~ "can I have ...")
                bool loose = !string.IsNullOrEmpty(def.slot) && intent.slotValue == null && intent.score < 0.95f;
                if (!keepOpen && !loose) _dialogue?.ClearPending(npc); // player changed the topic

                if (!string.IsNullOrEmpty(def.slot) && intent.slotValue == null)
                {
                    bool free = loose && await SayLlm(npc, stt);   // → the LLM answers
                    if (this == null || npc == null) { _busy = false; return; }
                    if (free) context = "llm";
                    // e.g. "can I order?" without a dish → the waiter asks "what would you like?"
                    else if (_dialogue == null || string.IsNullOrEmpty(def.missingSlotQuestion) ||
                        !_dialogue.AskById(npc, def.missingSlotQuestion))
                        npc.Say(PickUnknown(npc));
                }
                // AIN4312: small talk ("What books do you read?") has no action, so the LLM answers it
                else if (LlmClient.Settings.talkIntents.Contains(intent.intent) && await SayLlm(npc, stt))
                {
                    context = "llm";
                    npc.HandleIntent(intent, null, false);
                }
                else if (this == null || npc == null) { _busy = false; return; }
                else
                {
                    refused = def.moodGate > 0 && npc.mood < def.moodGate;
                    string when = def.moodGate > 0 ? (refused ? "refused" : "accepted") : "";
                    reply = DialogueDirector.Pick(def.RepliesFor(npc.npcId, when));
                    if (!refused) npc.ChangeMood(def.moodDelta);
                    npc.HandleIntent(intent, reply, refused);
                    if (keepOpen) _dialogue.ReArm(npc, Mathf.Clamp((reply ?? "").Length * 0.06f, 2f, 5f) + 0.5f);
                }
            }
            long t3 = PushToTalkRecorder.Clock.ElapsedTicks;
            double reactMs = PushToTalkRecorder.TicksToMs(t3 - beforeReact);
            double totalMs = PushToTalkRecorder.TicksToMs(t3 - clip.keyUpTicks);

            float minFps = _minFps == float.MaxValue ? -1f : _minFps;
            InteractionLogger.Log(npc.npcId, stt.model, clip, stt, intent, context == "llm" && LlmClient.LastCard.Length > 0 ? "llm:" + LlmClient.LastCard : context, npc.mood, refused,
                trimMs, parseMs, reactMs, totalMs, minFps);

            _lastTranscript = stt.failed ? "(Whisper failed)" : $"\"{stt.text}\"";
            if (!stt.failed && context != "llm" && context != "llm_failed") PlayerSpeech.Show(stt.text);
            _lastIntent = intent + (refused ? "  → refused (mood too low)" : "") + (context == "llm" ? "  → LLM answer" + (LlmClient.LastCard.Length > 0 ? " (card: " + LlmClient.LastCard + ")" : "") : "");
            _lastTiming = $"total {totalMs:0} ms  (whisper {stt.sttMs:0} ms, llm {(context == "llm" ? LlmClient.LastMs : 0):0} ms, clip {clip.durationSec:0.0} s)" +
                          (minFps > 0 ? $"  min FPS while transcribing: {minFps:0}" : "");
            _status = $"Ready ({_stt.ModelName}). Hold V near an NPC to talk.";
            Debug.Log($"[WhisperNPC] {npc.npcId} | {_lastTranscript} → {_lastIntent} | {_lastTiming}");
            _busy = false;
        }

        /// <summary>AIN4312: let the LLM answer this sentence. False = no answer, use a canned line.</summary>
        async System.Threading.Tasks.Task<bool> SayLlm(NpcAgent npc, TranscriptResult stt)
        {
            if (stt.failed) return false;
            PlayerSpeech.Show(stt.text);
            _status = "Thinking...";
            string llm = await LlmClient.Ask(npc.npcId, stt.text);
            if (llm == null || this == null || npc == null) return false;
            float readSec = Mathf.Clamp(llm.Length * 0.06f, 3.5f, 8f);
            if (!npc.IsBusy) npc.FacePlayer();
            npc.Say(llm, readSec);
            _dialogue?.ReArm(npc, readSec + 0.5f);   // still waiting for an answer? ask again afterwards
            return true;
        }

        string PickUnknown(NpcAgent npc)
        {
            var list = _parser.Config.UnknownRepliesFor(npc.npcId);
            return list.Count > 0 ? DialogueDirector.Pick(list) : "Sorry, could you say that again?";
        }

        NpcAgent FindNpc(string id)
        {
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == id) return n;
            return null;
        }

        void OnGUI()
        {
            if (!showDebugOverlay) return;
            var near = NearestNpc();
            var moody = FindNpc(moodNpc);
            GUILayout.BeginArea(new Rect(10, 10, 640, 210), GUI.skin.box);
            GUILayout.Label(_status + "    " + LlmClient.Status);
            GUILayout.Label("Nearby NPC: " + (near != null ? near.npcId + " (" + near.State + ")" : "none"));
            if (moody != null)
                GUILayout.Label($"{moody.npcId} mood: " + new string('♥', moody.mood) +
                                new string('♡', Mathf.Max(0, moody.maxMood - moody.mood)) + $"  ({moody.mood}/{moody.maxMood})");
            if (_dialogue != null && _dialogue.Pending != null)
                GUILayout.Label($"{_dialogue.PendingNpc.npcId} asked: \"{_dialogue.PendingText}\"  (waiting for your answer)");
            if (_recorder != null && _recorder.IsRecording)
                GUILayout.HorizontalSlider(Mathf.Clamp01(_recorder.CurrentLevel * 10f), 0f, 1f);
            GUILayout.Label("Heard: " + _lastTranscript);
            GUILayout.Label("Intent: " + _lastIntent);
            GUILayout.Label(_lastTiming);
            GUILayout.EndArea();
        }
    }
}
