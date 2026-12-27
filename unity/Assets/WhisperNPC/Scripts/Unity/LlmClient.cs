using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WhisperNpc
{
    [Serializable]
    public class LlmPersona
    {
        public string npc;      // "Host", "Date" or "Waiter"
        public string system;   // must be the same text the model was fine-tuned with
    }

    [Serializable]
    public class LlmSettings
    {
        public bool enabled = true;
        public string url = "http://127.0.0.1:8088/v1/chat/completions";
        public float timeoutSec = 8f;
        public int maxTokens = 60;
        public List<string> talkIntents = new List<string> { "AskDate", "AskInfo" };  // recognised, but only talk
        public List<LlmPersona> personas = new List<LlmPersona>();
    }

    /// <summary>
    /// AIN4312 addition: free answers from the fine-tuned Qwen model, served locally by mlx_lm.server.
    /// It only returns text. Actions are still chosen by the intent parser and the state machine,
    /// so a strange answer can never start a wrong action.
    /// Returns null when the server is off, too slow or gives an empty answer; the caller then
    /// uses the old canned line.
    /// Settings: StreamingAssets/WhisperNPC/llm.json
    /// </summary>
    public static class LlmClient
    {
        [Serializable] class Msg { public string role; public string content; }
        [Serializable]
        class Request
        {
            public string model = "default_model";
            public List<Msg> messages = new List<Msg>();
            public int max_tokens;
            public float temperature = 0f;
            public bool stream = false;
        }
        [Serializable] class Choice { public Msg message; }
        [Serializable] class Response { public List<Choice> choices; public string rag_card; }

        static readonly HttpClient Http = MakeClient();
        static HttpClient MakeClient()
        {
            var c = new HttpClient(new HttpClientHandler { UseProxy = false });
            c.DefaultRequestHeaders.ExpectContinue = false;   // don't wait for a "100 Continue" the server never sends
            return c;
        }

        /// <summary>Shown in the debug overlay.</summary>
        public static string Status { get; private set; } = "";
        static LlmSettings _settings;

        /// <summary>Menu card the RAG server added to the last waiter answer ("" = none).</summary>
        public static string LastCard { get; private set; } = "";

        static readonly System.Text.RegularExpressions.Regex MenuQuestion = new System.Text.RegularExpressions.Regex(
            @"^\W*(how much|how late|how long|what|which|is|are|does|do|can i eat|can we eat|i only have)\b|\ballerg|\bnuts?\b|\bgluten|\bcosts?\b|\bprice",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>A question about the menu ("How much is the steak?") must not be taken as an order for steak.</summary>
        public static bool IsMenuQuestion(string t) => Settings.enabled && !string.IsNullOrWhiteSpace(t) && MenuQuestion.IsMatch(t);

        /// <summary>How long the last request took, in ms.</summary>
        public static double LastMs { get; private set; }

        public static LlmSettings Settings
        {
            get
            {
                if (_settings != null) return _settings;
                var path = VoiceSettings.StreamingPath("llm.json");
                if (File.Exists(path)) _settings = JsonUtility.FromJson<LlmSettings>(File.ReadAllText(path));
                else
                {
                    Debug.LogWarning($"[WhisperNPC] {path} not found, LLM answers are off.");
                    _settings = new LlmSettings { enabled = false };
                }
                return _settings;
            }
        }

        /// <summary>Read llm.json again (called at the start of every play session).</summary>
        public static void Reload() => _settings = null;

        /// <summary>The first answer is slow (the model may still be loading), so ask one before the player does.</summary>
        public static async Task WarmUp()
        {
            if (!Settings.enabled) { Status = "LLM: off"; return; }
            Status = "LLM: loading...";
            var a = await Ask("Host", "Good evening.", 120f);
            Status = a != null ? $"LLM: ready ({LastMs:0} ms)" : "LLM: NOT READY, start 2_model_baslat.command";
            Debug.Log("[WhisperNPC] " + Status);
        }

        public static async Task<string> Ask(string npcId, string playerText, float timeoutSec = -1f)
        {
            LastMs = 0;
            LastCard = "";
            var s = Settings;
            if (!s.enabled || !IsSpeech(playerText)) return null;
            var persona = s.personas.Find(p => string.Equals(p.npc, npcId, StringComparison.OrdinalIgnoreCase));
            if (persona == null) return null;

            var req = new Request { max_tokens = s.maxTokens };
            req.messages.Add(new Msg { role = "system", content = persona.system });
            req.messages.Add(new Msg { role = "user", content = playerText.Trim() });

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec > 0f ? timeoutSec : s.timeoutSec)))
                using (var body = new StringContent(JsonUtility.ToJson(req), Encoding.UTF8, "application/json"))
                using (var res = await Http.PostAsync(s.url, body, cts.Token))
                {
                    var json = await res.Content.ReadAsStringAsync();
                    LastMs = sw.Elapsed.TotalMilliseconds;
                    if (!res.IsSuccessStatusCode)
                    {
                        Debug.LogWarning($"[WhisperNPC] LLM server answered {(int)res.StatusCode}: {json}");
                        return null;
                    }
                    var r = JsonUtility.FromJson<Response>(json);
                    var text = r != null && r.choices != null && r.choices.Count > 0 && r.choices[0].message != null
                        ? Clean(r.choices[0].message.content) : null;
                    LastCard = r?.rag_card ?? "";
                    Debug.Log($"[WhisperNPC] LLM ({npcId}, {LastMs:0} ms{(LastCard.Length > 0 ? ", card: " + LastCard : "")}): {text}");
                    return string.IsNullOrEmpty(text) ? null : text;
                }
            }
            catch (Exception e)
            {
                LastMs = sw.Elapsed.TotalMilliseconds;
                Debug.LogWarning($"[WhisperNPC] No LLM answer after {LastMs:0} ms, using a canned line. ({e.GetType().Name}: {e.Message})");
                return null;
            }
        }

        /// <summary>Whisper writes sounds as "[BLANK_AUDIO]" or "(music)"; those are not sentences.</summary>
        public static bool IsSpeech(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return false;
            t = t.Trim();
            return t[0] != '[' && t[0] != '(' && t[0] != '*';
        }

        /// <summary>One line, no repeated sentences, no half sentence at the end.</summary>
        public static string Clean(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return "";
            t = t.Replace("\r", " ").Replace("\n", " ").Trim();

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            int start = 0;
            for (int i = 0; i < t.Length; i++)
            {
                bool mark = t[i] == '.' || t[i] == '!' || t[i] == '?';
                bool end = mark && (i + 1 == t.Length || t[i + 1] == ' ');
                if (!end) continue;
                var sentence = t.Substring(start, i + 1 - start).Trim();
                start = i + 1;
                if (sentence.Length == 0 || !seen.Add(sentence)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(sentence);
            }
            return sb.Length > 0 ? sb.ToString() : t;   // no punctuation at all: keep the text as it is
        }
    }
}
