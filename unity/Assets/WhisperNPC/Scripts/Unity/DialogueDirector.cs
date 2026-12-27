using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// NPC-initiated questions (dialogue.json).
    /// - After you've talked to an NPC once, it starts asking "opener" questions now and then,
    ///   when you're nearby and nothing else is happening.
    /// - While a question is open, your next sentence to that NPC is first matched ONLY against
    ///   the question's expected answers (context-restricted intent recognition).
    /// - Answers change the NPC's mood, can trigger actions ("Waiter:Trade:dessert", "Date:Dance")
    ///   and follow-up questions.
    /// Put it on the Player next to VoiceInteractionController.
    /// </summary>
    public class DialogueDirector : MonoBehaviour
    {
        public bool spontaneousQuestions = true;
        [Tooltip("NPC must be this close to ask a spontaneous question.")]
        public float askRange = 7f;

        public class Outcome
        {
            public IntentResult result;
            public string reply;
            public string questionId;
        }

        public DialogueQuestion Pending { get; private set; }
        public NpcAgent PendingNpc { get; private set; }
        public string PendingText { get; private set; } = "";

        /// <summary>Set by the controller: true while recording / transcribing.</summary>
        public Func<bool> isBusy;

        DialogueConfig _cfg;
        IntentParser _parser;
        float _askedAt, _lastActivity, _queuedAt;
        string _queuedNext;
        NpcAgent _queuedNpc;
        readonly HashSet<string> _asked = new HashSet<string>();
        readonly HashSet<string> _repeated = new HashSet<string>();
        readonly HashSet<string> _talkedTo = new HashSet<string>();
        bool _askedAny;

        public void Init(DialogueConfig cfg, IntentParser parser)
        {
            _cfg = cfg;
            _parser = parser;
            _lastActivity = Time.time;
        }

        public void NotifyActivity(NpcAgent npc)
        {
            _lastActivity = Time.time;
            if (npc != null) _talkedTo.Add(npc.npcId);
        }

        void Update()
        {
            if (_cfg == null) return;

            if (_queuedNext != null && Time.time >= _queuedAt)
            {
                var q = _cfg.Find(_queuedNext);
                _queuedNext = null;
                if (q != null && _queuedNpc != null) Ask(_queuedNpc, q);
            }

            if (_reaskAt > 0f && Time.time >= _reaskAt)
            {
                _reaskAt = -1f;
                if (Pending != null) { PendingNpc.Say(PendingText, _cfg.answerTimeoutSec); _askedAt = Time.time; }
            }
            if (Pending != null && _reaskAt > 0f) _askedAt = Mathf.Max(_askedAt, _reaskAt);
            if (Pending != null && isBusy != null && isBusy()) _askedAt += Time.deltaTime;   // the clock pauses while the player is talking
            if (Pending != null && Time.time > _askedAt + Timeout(Pending))
            {
                if (Pending.repeatTexts != null && Pending.repeatTexts.Count > 0 && !_repeated.Contains(Pending.id))
                {
                    // first time ignored: ask again, without a mood penalty
                    _repeated.Add(Pending.id);
                    _askedAt = Time.time;
                    PendingText = Pick(Pending.repeatTexts);
                    PendingNpc.Say(PendingText, Timeout(Pending));
                    Debug.Log($"[WhisperNPC] Question '{Pending.id}' repeated");
                    return;
                }
                if (Pending.noAnswerReplies != null && Pending.noAnswerReplies.Count > 0)
                    PendingNpc.Say(Pick(Pending.noAnswerReplies));
                if (Pending.noAnswerMoodDelta != 0) PendingNpc.ChangeMood(Pending.noAnswerMoodDelta);
                Debug.Log($"[WhisperNPC] Question '{Pending.id}' timed out");
                ClearPending(PendingNpc);
                _lastActivity = Time.time;
            }

            if (spontaneousQuestions && Pending == null && _queuedNext == null && (isBusy == null || !isBusy()))
                TrySpontaneous();
        }

        void TrySpontaneous()
        {
            if (NpcAgent.SomeoneIsSpeaking) { _lastActivity = Mathf.Max(_lastActivity, Time.time - 1f); return; }   // don't talk over anyone
            float wait = _askedAny ? _cfg.askEverySec : _cfg.firstQuestionAfterSec;
            if (Time.time - _lastActivity < wait && !PriorityReady()) return;   // priority questions (second date) don't wait

            foreach (var npc in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
            {
                if (!_talkedTo.Contains(npc.npcId) || npc.IsBusy) continue;
                if (npc.player == null || Vector3.Distance(npc.transform.position, npc.player.position) > askRange) continue;

                var candidates = new List<DialogueQuestion>();
                foreach (var q in _cfg.questions)
                    if (q.opener && q.npc == npc.npcId && !_asked.Contains(q.id) && npc.mood >= q.minMood)
                        candidates.Add(q);
                if (candidates.Count == 0) continue;
                var urgent = candidates.FindAll(c => c.priority);
                if (urgent.Count > 0) candidates = urgent;

                Ask(npc, candidates[UnityEngine.Random.Range(0, candidates.Count)]);
                return;
            }
        }

        /// <summary>True if a priority question is allowed right now (e.g. mood 5 → second date)
        /// and a short pause has passed since the last line.</summary>
        bool PriorityReady()
        {
            if (Time.time - _lastActivity < 1.5f) return false;
            foreach (var npc in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                foreach (var q in _cfg.questions)
                    if (q.priority && q.opener && q.npc == npc.npcId && !_asked.Contains(q.id) && npc.mood >= q.minMood && !npc.IsBusy)
                        return true;
            return false;
        }

        float Timeout(DialogueQuestion q) => q != null && q.timeoutSec > 0f ? q.timeoutSec : _cfg.answerTimeoutSec;

        public bool AskById(NpcAgent npc, string questionId)
        {
            var q = _cfg?.Find(questionId);
            if (q == null) { Debug.LogWarning($"[WhisperNPC] No question '{questionId}' in dialogue.json"); return false; }
            Ask(npc, q);
            return true;
        }

        public void Ask(NpcAgent npc, DialogueQuestion q)
        {
            Pending = q;
            PendingNpc = npc;
            _askedAt = Time.time;
            _asked.Add(q.id);
            _repeated.Remove(q.id);   // asked again later (e.g. the waiter's next visit): it may be repeated once more
            _askedAny = true;
            _lastActivity = Time.time;
            PendingText = q.texts != null && q.texts.Count > 0 ? Pick(q.texts) : "?";
            if (!npc.IsBusy) npc.FacePlayer();
            npc.Say(PendingText, Timeout(q));
            Debug.Log($"[WhisperNPC] {npc.npcId} asks '{q.id}': {PendingText}");
        }

        /// <summary>If this NPC is waiting for an answer and the transcript matches one, apply it.
        /// Returns null if there is no open question or the sentence doesn't answer it.</summary>
        public Outcome TryAnswer(string transcript, NpcAgent npc)
        {
            if (Pending == null || npc != PendingNpc) return null;
            var q = Pending;
            var r = _parser.Parse(transcript, npc.npcId, q.AnswerIntents());
            if (!r.Accepted) return null;

            var a = q.AnswerFor(r.intent);
            ClearPending(npc);
            npc.ChangeMood(a.moodDelta);
            var anim = npc.GetComponent<CharacterAnimDriver>();
            if (anim != null && a.moodDelta != 0) anim.Trigger(a.moodDelta > 0 ? "Yes" : "No");   // nod / shake head

            var reply = a.replies != null && a.replies.Count > 0 ? NpcAgent.Fill(Pick(a.replies), r.slotValue) : "";
            if (!string.IsNullOrEmpty(a.action)) foreach (var act in a.action.Split(';')) RunAction(NpcAgent.Fill(act.Trim(), r.slotValue));
            if (!string.IsNullOrEmpty(a.next))
            {
                _queuedNext = a.next;
                _queuedNpc = npc;
                _queuedAt = Time.time + 2.5f;
            }
            return new Outcome { result = r, reply = reply, questionId = q.id };
        }

        float _reaskAt = -1f;

        /// <summary>True if this intent should leave the NPC's open question open (see keepOpenFor).</summary>
        public bool KeepsOpen(NpcAgent npc, string intent) =>
            Pending != null && npc == PendingNpc && Pending.keepOpenFor != null && Pending.keepOpenFor.Contains(intent);

        /// <summary>Keep the question open after a side reply and ask it again once the reply has been read.</summary>
        public void ReArm(NpcAgent npc, float readSeconds)
        {
            if (Pending == null || npc != PendingNpc) return;
            _reaskAt = Time.time + readSeconds;
            _askedAt = _reaskAt;   // the answer clock restarts after the question is repeated
        }

        public void ClearPending(NpcAgent npc)
        {
            if (Pending != null && npc == PendingNpc)
            {
                Pending = null;
                PendingNpc = null;
                _reaskAt = -1f;
                PendingText = "";
            }
        }

        /// <summary>"Waiter:Trade:dessert" → the Waiter performs Trade with slot "dessert" (silently).</summary>
        public void RunAction(string action)
        {
            var parts = action.Split(':');
            if (parts.Length < 2) { Debug.LogWarning("[WhisperNPC] Bad action: " + action); return; }
            if (string.Equals(parts[0], "Game", StringComparison.OrdinalIgnoreCase) && parts[1] == "Banner" && parts.Length > 2)
            {
                MoodHearts.ShowBanner(string.Join(":", parts, 2, parts.Length - 2));   // "Game:Banner:text"
                Debug.Log($"[WhisperNPC] Action: {action}");
                return;
            }
            NpcAgent target = null;
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (string.Equals(n.npcId, parts[0], StringComparison.OrdinalIgnoreCase)) target = n;
            if (target == null) { Debug.LogWarning("[WhisperNPC] Action for unknown NPC: " + action); return; }
            if (parts[1] == "Say" && parts.Length > 2)   // "Host:Say:text" → the NPC only says the text
            {
                target.Say(string.Join(":", parts, 2, parts.Length - 2));
                Debug.Log($"[WhisperNPC] Action: {action}");
                return;
            }

            var r = new IntentResult
            {
                intent = parts[1], bestIntent = parts[1], score = 1f,
                slotValue = parts.Length > 2 ? parts[2] : null,
            };
            Debug.Log($"[WhisperNPC] Action: {action}");
            target.HandleIntent(r, null);
        }

        public static string Pick(List<string> list) =>
            list == null || list.Count == 0 ? "" : list[UnityEngine.Random.Range(0, list.Count)];
    }
}
