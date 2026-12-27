using System.Text;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Tests the intent parser on typed text only (no microphone, no Whisper):
    /// runs test_commands.txt in fuzzy mode and exact (baseline) mode and prints the accuracy,
    /// split into core intents (the 8 from the report) and extension intents, plus how much
    /// the question context helps (in-context vs. "flat" parsing of the same answers).
    /// Menu: Tools → Whisper NPC → Run Parser Test, or add this component and press Play.
    /// </summary>
    public class ParserSelfTest : MonoBehaviour
    {
        public bool runOnStart = true;
        [Tooltip("Try a different τ without editing settings.json.")]
        public bool overrideThreshold;
        [Range(0f, 1f)] public float threshold = 0.75f;

        void Start() { if (runOnStart) Run(); }

        [ContextMenu("Run parser test")]
        public void Run() => RunTest(overrideThreshold ? threshold : -1f);

        public static void RunTest(float thresholdOverride = -1f)
        {
            var settings = VoiceSettings.Load();
            var config = VoiceSettings.LoadIntents();
            var dialogue = VoiceSettings.LoadDialogue();
            var tests = VoiceSettings.LoadTestCommands();
            float tau = thresholdOverride >= 0f ? thresholdOverride : settings.intentThreshold;

            // 1) proposed (settings.json), 2) exact-keyword baseline, 3) ablation: down-weighted function words
            var runs = new[]
            {
                new { name = "FUZZY (proposed)", fuzzy = true, a = settings.functionWordWeight },
                new { name = "EXACT (baseline)", fuzzy = false, a = settings.functionWordWeight },
                new { name = "FUZZY, function words a=0.5 (ablation)", fuzzy = true, a = 0.5f },
            };
            foreach (var run in runs)
            {
                var parser = new IntentParser(config, tau, run.fuzzy, run.a);
                int ok = 0, coreOk = 0, coreN = 0, extOk = 0, extN = 0, ctxOk = 0, ctxN = 0, flatOk = 0, oosOk = 0, oosN = 0;
                var sb = new StringBuilder();
                foreach (var t in tests)
                {
                    var r = IntentEvaluator.Parse(parser, dialogue, t.npcField, t.text);
                    bool good = r.intent == t.expectedIntent;
                    if (good) ok++;

                    var def = config.Find(t.expectedIntent);
                    bool core = def == null || !def.extension; // Unknown counts as core
                    if (core) { coreN++; if (good) coreOk++; } else { extN++; if (good) extOk++; }
                    if (t.expectedIntent == IntentResult.Unknown) { oosN++; if (good) oosOk++; }

                    string flatInfo = "";
                    if (t.context != null)
                    {
                        ctxN++; if (good) ctxOk++;
                        var flat = IntentEvaluator.ParseFlat(parser, t.npcField, t.text);
                        if (flat.intent == t.expectedIntent) flatOk++;
                        else flatInfo = $"   [without context: {flat.intent}]";
                    }

                    sb.AppendLine($"{(good ? "  ok" : "  XX")} {(t.isNoisyVariant ? "~" : " ")}{t.npcField,-13} \"{t.text}\" " +
                                  $"→ {r}" + (good ? "" : $"   (expected {t.expectedIntent})") + flatInfo);
                }
                Debug.Log($"[WhisperNPC] Parser test {run.name} τ={tau}: " +
                          $"all {ok}/{tests.Count} = {Pct(ok, tests.Count)} | out-of-scope rejected {oosOk}/{oosN} | " +
                          $"core {coreOk}/{coreN} = {Pct(coreOk, coreN)} | " +
                          $"extension {extOk}/{extN} = {Pct(extOk, extN)} | answers in context {ctxOk}/{ctxN} " +
                          $"(without context {flatOk}/{ctxN})\n{sb}");
            }
        }

        static string Pct(int a, int n) => n == 0 ? "-" : $"{(float)a / n:P0}";
    }
}
