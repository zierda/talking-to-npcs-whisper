using System.Collections.Generic;

namespace WhisperNpc
{
    public class TestCommand
    {
        public string npcField;      // as written in the file: "Date" or "Date@food" (answer to question "food")
        public string npc;           // "Date"
        public string context;       // "food" or null
        public string expectedIntent;
        public string text;
        public bool isNoisyVariant;  // "~" lines: simulated Whisper mistakes, not read aloud
    }

    /// <summary>Reads StreamingAssets/WhisperNPC/test_commands.txt ("NPC[@question] | Intent | sentence").</summary>
    public static class TestCommands
    {
        public static List<TestCommand> Parse(string fileText)
        {
            var list = new List<TestCommand>();
            foreach (var rawLine in fileText.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                bool noisy = line.StartsWith("~");
                if (noisy) line = line.Substring(1);
                var parts = line.Split(new[] { '|' }, 3);
                if (parts.Length < 3) continue;
                var c = new TestCommand
                {
                    npcField = parts[0].Trim(),
                    expectedIntent = parts[1].Trim(),
                    text = parts[2].Trim(),
                    isNoisyVariant = noisy,
                };
                IntentEvaluator.SplitNpc(c.npcField, out c.npc, out c.context);
                list.Add(c);
            }
            return list;
        }
    }
}
