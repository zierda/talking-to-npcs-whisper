using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Compares Whisper models on the clips recorded with PromptRecorder.
    /// For every model in settings.json "benchmarkModels": load → warm-up → transcribe every clip.
    /// Measures Whisper time, WER and intent accuracy (same parser as the game).
    ///
    /// Output: {persistentDataPath}/WhisperNPC/benchmark/bench_YYYYMMDD_HHMMSS.csv (one row per clip)
    ///         and a summary table in the Console + summary_*.csv.
    /// Put it on an empty GameObject in an empty scene and press Play.
    /// </summary>
    public class WhisperBenchmark : MonoBehaviour
    {
        [Tooltip("Run each clip this many times per model (latency is noisy).")]
        public int repeats = 1;
        [Tooltip("Also run each model with GPU off, to compare Metal vs CPU.")]
        public bool alsoTestCpu;

        string _status = "Starting...";

        class Row { public string file, speaker, condition, npc, intent, text; }

        async void Start()
        {
            try { await Run(); }
            catch (Exception e) { Debug.LogException(e); _status = "Error: " + e.Message; }
        }

        async Task Run()
        {
            var settings = VoiceSettings.Load();
            var config = VoiceSettings.LoadIntents();
            var dialogue = VoiceSettings.LoadDialogue();
            var parser = new IntentParser(config, settings.intentThreshold, settings.fuzzyMatching, settings.functionWordWeight);
            var clipsRoot = VoiceSettings.DataPath("clips");
            var rows = ReadManifest(Path.Combine(clipsRoot, "manifest.csv"));
            if (rows.Count == 0)
            {
                _status = "No clips yet. Record some with PromptRecorder first.";
                Debug.LogWarning("[WhisperNPC] " + _status);
                return;
            }

            // preload audio once
            var audio = new Dictionary<string, float[]>();
            int freq = PushToTalkRecorder.SampleRate, ch = 1;
            foreach (var r in rows)
                audio[r.file] = SpeechToText.PadToMinimum(
                    WavUtility.Load(Path.Combine(clipsRoot, r.file), out freq, out ch), freq, ch); // same as in-game (I-13)

            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var outDir = VoiceSettings.DataPath("benchmark");
            var csvPath = Path.Combine(outDir, $"bench_{stamp}.csv");
            File.WriteAllText(csvPath, "model,gpu,file,speaker,condition,npc,expected_intent,reference,transcript,stt_ms,wer,predicted_intent,score,correct\n");
            var summary = new StringBuilder("model,gpu,clips,median_ms,p95_ms,mean_wer,intent_acc,core_intent_acc\n");
            var ci = CultureInfo.InvariantCulture;

            var configs = new List<KeyValuePair<string, bool>>(); // model, gpu
            foreach (var m in settings.benchmarkModels)
            {
                configs.Add(new KeyValuePair<string, bool>(m, settings.useGpu));
                if (alsoTestCpu && settings.useGpu) configs.Add(new KeyValuePair<string, bool>(m, false));
            }

            foreach (var run in configs)
            {
                string model = run.Key;
                bool gpu = run.Value;
                _status = $"Loading {model} (gpu={gpu})...";
                var manager = await SpeechToText.CreateManager(transform, model, gpu, settings.initialPrompt);
                if (manager == null) { Debug.LogWarning($"[WhisperNPC] Skipping {model}"); continue; }
                await SpeechToText.WarmUp(manager);

                var times = new List<double>();
                double werSum = 0; int correct = 0, n = 0, coreCorrect = 0, coreN = 0;
                var name = Path.GetFileNameWithoutExtension(model);

                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i];
                    for (int k = 0; k < repeats; k++)
                    {
                        _status = $"{name} (gpu={gpu}): clip {i + 1}/{rows.Count}";
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        var res = await manager.GetTextAsync(audio[r.file], freq, ch);
                        double ms = sw.Elapsed.TotalMilliseconds;
                        var text = res != null ? res.Result.Trim() : "";
                        float wer = IntentParser.WordErrorRate(r.text, text);
                        var ir = IntentEvaluator.Parse(parser, dialogue, r.npc, text); // r.npc may be "Date@food"
                        bool ok = ir.intent == r.intent;
                        var def = config.Find(r.intent);
                        bool core = def == null || !def.extension;

                        times.Add(ms);
                        if (k == 0)
                        {
                            werSum += wer; if (ok) correct++; n++;
                            if (core) { coreN++; if (ok) coreCorrect++; }
                        }

                        File.AppendAllText(csvPath, string.Join(",",
                            name, gpu ? "1" : "0", InteractionLogger.Csv(r.file), r.speaker, r.condition, r.npc, r.intent,
                            InteractionLogger.Csv(r.text), InteractionLogger.Csv(text), ms.ToString("0.0", ci),
                            wer.ToString("0.000", ci), ir.intent, ir.score.ToString("0.000", ci), ok ? "1" : "0") + "\n");
                    }
                }

                times.Sort();
                double median = Percentile(times, 0.5), p95 = Percentile(times, 0.95);
                string line = $"{name},{(gpu ? 1 : 0)},{n},{median.ToString("0", ci)},{p95.ToString("0", ci)}," +
                              $"{(werSum / n).ToString("0.000", ci)},{((float)correct / n).ToString("0.000", ci)}," +
                              $"{(coreN > 0 ? (float)coreCorrect / coreN : 0f).ToString("0.000", ci)}";
                summary.AppendLine(line);
                Debug.Log($"[WhisperNPC] BENCH {name} gpu={gpu}: median {median:0} ms, p95 {p95:0} ms, " +
                          $"WER {werSum / n:P1}, intent acc {(float)correct / n:P1}, core-intent acc " +
                          $"{(coreN > 0 ? (float)coreCorrect / coreN : 0f):P1} ({n} clips)");

                Destroy(manager.gameObject);
                await Task.Yield();
                GC.Collect(); GC.WaitForPendingFinalizers(); // whisper.unity frees the model in a finalizer
            }

            File.WriteAllText(Path.Combine(outDir, $"summary_{stamp}.csv"), summary.ToString());
            _status = "Done!\n" + summary + "\nFiles: " + outDir;
            Debug.Log("[WhisperNPC] Benchmark finished:\n" + summary + "\n" + outDir);
        }

        static double Percentile(List<double> sorted, double p)
        {
            if (sorted.Count == 0) return 0;
            double idx = p * (sorted.Count - 1);
            int lo = (int)Math.Floor(idx), hi = (int)Math.Ceiling(idx);
            return sorted[lo] + (sorted[hi] - sorted[lo]) * (idx - lo);
        }

        static List<Row> ReadManifest(string path)
        {
            var rows = new List<Row>();
            if (!File.Exists(path)) return rows;
            foreach (var line in File.ReadAllLines(path).Skip(1))
            {
                var f = SplitCsv(line);
                if (f.Count < 6) continue;
                rows.Add(new Row { file = f[0], speaker = f[1], condition = f[2], npc = f[3], intent = f[4], text = f[5] });
            }
            return rows;
        }

        static List<string> SplitCsv(string line)
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { result.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            result.Add(sb.ToString());
            return result;
        }

        void OnGUI()
        {
            GUI.Label(new Rect(20, 20, Screen.width - 40, Screen.height - 40), "WHISPER BENCHMARK\n\n" + _status);
        }
    }
}
