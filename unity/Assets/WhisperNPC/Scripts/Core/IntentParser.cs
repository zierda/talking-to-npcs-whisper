using System;
using System.Collections.Generic;

namespace WhisperNpc
{
    /// <summary>
    /// Rule-based fuzzy intent parser (report section 3.2.2).
    ///
    ///   s(i)     = max over patterns p of intent i of  Σ_{w∈p} a(w)·max_{u∈T} sim(w, u) / Σ_{w∈p} a(w)
    ///   a(w)     = FunctionWordWeight for function words ("what", "the", "to"...), 1 otherwise
    ///              (a = 1 for every word gives the original formula from section 3.2.2)
    ///   sim(a,b) = 1 − lev(a,b) / max(|a|,|b|)            (fuzzy mode)
    ///   sim(a,b) = a == b ? 1 : 0                         (exact mode = baseline)
    ///
    /// The best intent is accepted if s ≥ threshold τ, otherwise the result is Unknown.
    /// Ties are broken by the longer (more specific) pattern, so "hello, follow me"
    /// becomes Follow and not Greet.
    ///
    /// Context: when an NPC has just asked a question, Parse() can be limited to the
    /// intents that answer it ("onlyIntents"), e.g. Yes / No. Intents marked
    /// dialogueOnly are never considered outside such a context.
    ///
    /// Pure C# — no UnityEngine — so it can be unit tested outside Unity.
    /// </summary>
    public class IntentParser
    {
        public float Threshold;
        public bool Fuzzy;

        /// <summary>Weight of function words ("what", "is", "the", "to"...) in a pattern score.
        /// 1 = original formula (every word counts the same). Lower values stop sentences that only
        /// share filler words with a pattern from being accepted (issue I-08 in the report).</summary>
        public float FunctionWordWeight = 1f;

        public static readonly HashSet<string> FunctionWords = new HashSet<string>
        {
            "a", "an", "the", "is", "are", "am", "be", "was", "to", "of", "for", "in", "on", "at", "with",
            "do", "does", "you", "your", "i", "me", "my", "we", "us", "our", "it", "this", "that",
            "what", "where", "how", "can", "could", "would", "will", "please", "some", "any", "and", "or",
        };

        /// <summary>Words of this length or shorter must match exactly
        /// (otherwise "me"/"be", "in"/"on" count as half matches). Set 0 to disable.</summary>
        public int ExactMatchMaxLength = 2;

        readonly IntentConfig _config;
        readonly Dictionary<IntentDef, string[][]> _patternTokens = new Dictionary<IntentDef, string[][]>();
        readonly Dictionary<string, List<KeyValuePair<string, string[]>>> _slotTokens =
            new Dictionary<string, List<KeyValuePair<string, string[]>>>(); // slot -> (canonical, alias tokens)

        public IntentConfig Config => _config;

        public IntentParser(IntentConfig config, float threshold = 0.75f, bool fuzzy = true, float functionWordWeight = 1f)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            Threshold = threshold;
            Fuzzy = fuzzy;
            FunctionWordWeight = functionWordWeight;
            foreach (var def in _config.intents)
            {
                var list = new List<string[]>();
                if (def.patterns != null)
                    foreach (var p in def.patterns)
                    {
                        var toks = TextNormalizer.Tokens(p);
                        if (toks.Length > 0) list.Add(toks);
                    }
                _patternTokens[def] = list.ToArray();
            }
            foreach (var s in _config.slots)
            {
                var list = new List<KeyValuePair<string, string[]>>();
                foreach (var v in s.values)
                {
                    var aliases = v.Split('|');
                    var canonical = aliases[0].Trim();
                    foreach (var a in aliases)
                    {
                        var toks = TextNormalizer.Tokens(a);
                        if (toks.Length > 0) list.Add(new KeyValuePair<string, string[]>(canonical, toks));
                    }
                }
                _slotTokens[s.name] = list;
            }
        }

        /// <param name="onlyIntents">If set, only these intents are considered (dialogue context).</param>
        /// <param name="includeDialogueOnly">Consider dialogueOnly intents even without a context
        /// (used to measure what happens WITHOUT context restriction).</param>
        public IntentResult Parse(string transcript, string npcId,
                                  ICollection<string> onlyIntents = null, bool includeDialogueOnly = false)
        {
            var result = new IntentResult { restricted = onlyIntents != null };
            result.normalizedText = TextNormalizer.Normalize(transcript);
            var words = result.normalizedText.Length == 0 ? new string[0] : result.normalizedText.Split(' ');
            if (words.Length == 0) return result;

            IntentDef best = null;
            float bestScore = -1f;
            int bestLen = 0;
            string bestPattern = "";

            foreach (var def in _config.intents)
            {
                if (onlyIntents != null)
                {
                    if (!onlyIntents.Contains(def.name)) continue;
                }
                else
                {
                    if (def.dialogueOnly)
                    {
                        if (!includeDialogueOnly) continue; // answers only count after a question
                    }
                    else if (!def.AllowedFor(npcId)) continue;
                }

                foreach (var pattern in _patternTokens[def])
                {
                    float s = PatternScore(pattern, words);
                    bool better = s > bestScore + 1e-4f ||
                                  (Math.Abs(s - bestScore) <= 1e-4f && pattern.Length > bestLen);
                    if (better)
                    {
                        best = def; bestScore = s; bestLen = pattern.Length;
                        bestPattern = string.Join(" ", pattern);
                    }
                }
            }

            if (best == null) return result;
            result.bestIntent = best.name;
            result.score = Math.Max(0f, bestScore);
            result.matchedPattern = bestPattern;

            if (!string.IsNullOrEmpty(best.slot))
                result.slotValue = FindSlotValue(best.slot, words);

            if (result.score >= Threshold)
                result.intent = best.name;
            return result;
        }

        float PatternScore(string[] pattern, string[] words)
        {
            float sum = 0f, total = 0f;
            foreach (var w in pattern)
            {
                float m = 0f;
                foreach (var u in words)
                {
                    float s = Sim(w, u);
                    if (s > m) m = s;
                    if (m >= 1f) break;
                }
                float weight = FunctionWords.Contains(w) ? FunctionWordWeight : 1f;
                sum += weight * m;
                total += weight;
            }
            return total > 0f ? sum / total : 0f;
        }

        public float Sim(string a, string b)
        {
            if (a == b) return 1f;
            if (!Fuzzy) return 0f;
            if (a.Length <= ExactMatchMaxLength || b.Length <= ExactMatchMaxLength) return 0f;
            int maxLen = Math.Max(a.Length, b.Length);
            return 1f - (float)Levenshtein(a, b) / maxLen;
        }

        /// <summary>Finds a slot value (place, dish...) in the sentence. Multi-word aliases
        /// ("window table") are scored like patterns; longer matches win ties.</summary>
        public string FindSlotValue(string slotName, string[] words)
        {
            if (!_slotTokens.TryGetValue(slotName, out var list)) return null;
            string best = null;
            float bestScore = 0f;
            int bestLen = 0;
            foreach (var kv in list)
            {
                float s = PatternScore(kv.Value, words);
                if (s > bestScore + 1e-4f || (Math.Abs(s - bestScore) <= 1e-4f && kv.Value.Length > bestLen))
                { bestScore = s; best = kv.Key; bestLen = kv.Value.Length; }
            }
            return bestScore >= Threshold ? best : null;
        }

        public static int Levenshtein(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }

        /// <summary>Word error rate between a reference and a hypothesis (both normalised).</summary>
        public static float WordErrorRate(string reference, string hypothesis)
        {
            var r = TextNormalizer.Tokens(reference);
            var h = TextNormalizer.Tokens(hypothesis);
            if (r.Length == 0) return h.Length == 0 ? 0f : 1f;
            var d = new int[r.Length + 1, h.Length + 1];
            for (int i = 0; i <= r.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= h.Length; j++) d[0, j] = j;
            for (int i = 1; i <= r.Length; i++)
                for (int j = 1; j <= h.Length; j++)
                {
                    int cost = r[i - 1] == h[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            return (float)d[r.Length, h.Length] / r.Length;
        }
    }
}
