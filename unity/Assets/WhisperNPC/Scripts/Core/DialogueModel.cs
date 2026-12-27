using System;
using System.Collections.Generic;

namespace WhisperNpc
{
    // Mirrors StreamingAssets/WhisperNPC/dialogue.json — questions NPCs ask the player.

    [Serializable]
    public class DialogueAnswer
    {
        public string intent;                              // intent that counts as this answer ("Yes", "CatPerson", "Dish")
        public List<string> replies = new List<string>();  // NPC reply (one is picked at random). {slot} allowed
        public int moodDelta;                              // change to the asking NPC's mood
        public string action;                              // optional: "Waiter:Trade:{slot}", "Date:Dance", "Date:GoTo:bar"
        public string next;                                // optional: id of a follow-up question
    }

    [Serializable]
    public class DialogueQuestion
    {
        public string id;                // "food"
        public string npc;               // who asks: "Date"
        public bool opener;              // can be asked spontaneously (otherwise only via "next" / missing slot)
        public int minMood;              // only asked spontaneously if the NPC's mood >= this
        public List<string> texts = new List<string>();     // the question (random variant)
        public List<DialogueAnswer> answers = new List<DialogueAnswer>();
        public List<string> noAnswerReplies = new List<string>(); // said when the player ignores the question
        public List<string> repeatTexts = new List<string>(); // first time the player ignores the question: asked again (sassy)
        public int noAnswerMoodDelta;    // mood change when the player ignores the question (e.g. -1)
        public bool priority;
        public float timeoutSec;         // > 0: wait this long for an answer instead of answerTimeoutSec
        public List<string> keepOpenFor = new List<string>(); // intents that don't close the question (e.g. asking for the menu while ordering)            // asked before other spontaneous questions as soon as it is allowed

        public List<string> AnswerIntents()
        {
            var l = new List<string>();
            foreach (var a in answers) if (!l.Contains(a.intent)) l.Add(a.intent);
            return l;
        }

        public DialogueAnswer AnswerFor(string intent)
        {
            foreach (var a in answers) if (a.intent == intent) return a;
            return null;
        }
    }

    [Serializable]
    public class DialogueConfig
    {
        public float firstQuestionAfterSec;  // after the first conversation with the NPC
        public float askEverySec;            // quiet time before the next spontaneous question
        public float answerTimeoutSec;       // how long the NPC waits for an answer
        public List<DialogueQuestion> questions = new List<DialogueQuestion>();

        public DialogueQuestion Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var q in questions) if (q.id == id) return q;
            return null;
        }
    }

    /// <summary>Shared by the parser test, the benchmark and the game, so all three
    /// interpret a test line ("Date@food | Yes | yeah") the same way.</summary>
    public static class IntentEvaluator
    {
        /// <summary>"Date@food" → npc "Date", context "food". "Date" → context null.</summary>
        public static void SplitNpc(string field, out string npc, out string context)
        {
            int at = field.IndexOf('@');
            if (at < 0) { npc = field.Trim(); context = null; return; }
            npc = field.Substring(0, at).Trim();
            context = field.Substring(at + 1).Trim();
        }

        /// <summary>Parse as the game would: restricted to the question's answers if there is a context.</summary>
        public static IntentResult Parse(IntentParser parser, DialogueConfig dialogue, string npcField, string text)
        {
            SplitNpc(npcField, out var npc, out var ctx);
            var q = dialogue?.Find(ctx);
            return q != null ? parser.Parse(text, npc, q.AnswerIntents()) : parser.Parse(text, npc);
        }

        /// <summary>Parse WITHOUT using the context: all intents, dialogue-only ones included.
        /// Used to measure how much the context helps.</summary>
        public static IntentResult ParseFlat(IntentParser parser, string npcField, string text)
        {
            SplitNpc(npcField, out var npc, out _);
            return parser.Parse(text, npc, null, includeDialogueOnly: true);
        }
    }
}
