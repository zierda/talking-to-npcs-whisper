using System;
using System.Collections.Generic;

namespace WhisperNpc
{
    // These classes mirror StreamingAssets/WhisperNPC/intents.json.
    // Plain [Serializable] fields so Unity's JsonUtility can read them.
    // Every field is optional in the JSON (missing = empty / 0 / false).

    [Serializable]
    public class IntentReply
    {
        public string npc;   // "Host", "Date", "Waiter" or "*" for any NPC
        public string text;  // what the NPC says. {slot} is replaced by the slot value (dish, place...)
        public string when;  // "" = always, "accepted" = mood gate passed, "refused" = mood too low
    }

    [Serializable]
    public class IntentDef
    {
        public string name;                                 // e.g. "Follow"
        public List<string> npcs = new List<string>();      // which NPCs accept it ("*" = all)
        public List<string> patterns = new List<string>();  // "follow me", "come with me", ...
        public List<IntentReply> replies = new List<IntentReply>();

        public string slot;                // "" or a slot list name ("place", "dish") to extract from the sentence
        public string missingSlotQuestion; // dialogue question id to ask when the slot is missing
        public bool dialogueOnly;          // only valid as an answer to an NPC question (Yes, No, ...)
        public int moodGate;               // > 0: the NPC only agrees if its mood >= this
        public int moodDelta;              // mood change when the intent is accepted
        public bool extension;             // not one of the 8 core intents from the report (for evaluation)

        public bool AllowedFor(string npcId)
        {
            if (npcs == null) return false;
            foreach (var n in npcs)
                if (n == "*" || string.Equals(n, npcId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>All replies for this NPC and situation; NPC-specific ones win over "*".</summary>
        public List<string> RepliesFor(string npcId, string when)
        {
            return IntentConfig.Filter(replies, npcId, when);
        }
    }

    [Serializable]
    public class SlotList
    {
        public string name;                              // "place", "dish"
        public List<string> values = new List<string>(); // "window|window table|window seat" (first = canonical name)
    }

    [Serializable]
    public class IntentConfig
    {
        public List<IntentDef> intents = new List<IntentDef>();
        public List<SlotList> slots = new List<SlotList>();
        public List<IntentReply> unknownReplies = new List<IntentReply>();

        public IntentDef Find(string intentName)
        {
            foreach (var d in intents) if (d.name == intentName) return d;
            return null;
        }

        public SlotList FindSlot(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var s in slots) if (s.name == name) return s;
            return null;
        }

        public List<string> UnknownRepliesFor(string npcId) => Filter(unknownReplies, npcId, "");

        public static List<string> Filter(List<IntentReply> list, string npcId, string when)
        {
            var specific = new List<string>();
            var generic = new List<string>();
            if (list == null) return specific;
            when = when ?? "";
            foreach (var r in list)
            {
                var rw = r.when ?? "";
                if (rw.Length > 0 && rw != when) continue;
                if (string.Equals(r.npc, npcId, StringComparison.OrdinalIgnoreCase)) specific.Add(r.text);
                else if (r.npc == "*") generic.Add(r.text);
            }
            return specific.Count > 0 ? specific : generic;
        }
    }

    public class IntentResult
    {
        public const string Unknown = "Unknown";

        public string intent = Unknown;     // accepted intent (or Unknown)
        public string bestIntent = Unknown; // best candidate even if below threshold
        public float score;                 // s(i) of the best candidate, 0..1
        public string matchedPattern = "";
        public string slotValue;            // canonical slot value (e.g. "window", "pasta") if found
        public string normalizedText = "";
        public bool restricted;             // parsed against an NPC question's expected answers only
        public bool Accepted => intent != Unknown;

        public override string ToString() =>
            $"{intent} (best={bestIntent}, score={score:0.00}, pattern=\"{matchedPattern}\"" +
            (slotValue != null ? $", slot={slotValue}" : "") + (restricted ? ", in-context" : "") + ")";
    }
}
