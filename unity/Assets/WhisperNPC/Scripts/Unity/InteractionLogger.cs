using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// FR-07: one CSV row per voice interaction.
    /// File: {persistentDataPath}/WhisperNPC/logs/session_YYYYMMDD_HHMMSS.csv
    /// (on macOS: ~/Library/Application Support/DefaultCompany/&lt;Project&gt;/WhisperNPC/logs)
    /// </summary>
    public static class InteractionLogger
    {
        static string _path;

        public static string PathForSession
        {
            get
            {
                if (_path == null)
                {
                    _path = Path.Combine(VoiceSettings.DataPath("logs"),
                        "session_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                    File.WriteAllText(_path,
                        "time,npc,model,clip_sec,rms,rejected,reject_reason,trim_ms,stt_ms,parse_ms,react_ms,total_ms," +
                        "transcript,intent,best_intent,score,slot,question,mood,refused,min_fps\n");
                    Debug.Log("[WhisperNPC] Logging to " + _path);
                }
                return _path;
            }
        }

        public static void Log(string npc, string model, RecordedClip clip, TranscriptResult stt,
                               IntentResult intent, string question, int mood, bool refused, double trimMs, double parseMs, double reactMs, double totalMs, float minFps)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(',');
            sb.Append(Csv(npc)).Append(',').Append(Csv(model)).Append(',');
            sb.Append(clip.durationSec.ToString("0.00", ci)).Append(',');
            sb.Append(clip.rms.ToString("0.0000", ci)).Append(',');
            sb.Append(clip.rejected ? "1" : "0").Append(',').Append(Csv(clip.rejectReason)).Append(',');
            sb.Append(trimMs.ToString("0.0", ci)).Append(',');
            sb.Append(stt != null ? stt.sttMs.ToString("0.0", ci) : "").Append(',');
            sb.Append(parseMs.ToString("0.00", ci)).Append(',');
            sb.Append(reactMs.ToString("0.0", ci)).Append(',');
            sb.Append(totalMs.ToString("0.0", ci)).Append(',');
            sb.Append(Csv(stt != null ? stt.text : "")).Append(',');
            sb.Append(intent != null ? intent.intent : "").Append(',');
            sb.Append(intent != null ? intent.bestIntent : "").Append(',');
            sb.Append(intent != null ? intent.score.ToString("0.000", ci) : "").Append(',');
            sb.Append(Csv(intent?.slotValue ?? "")).Append(',');
            sb.Append(Csv(question ?? "")).Append(',');
            sb.Append(mood.ToString(ci)).Append(',');
            sb.Append(refused ? "1" : "0").Append(',');
            sb.Append(minFps > 0 ? minFps.ToString("0", ci) : "").Append('\n');
            File.AppendAllText(PathForSession, sb.ToString());
        }

        public static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"").Replace("\n", " ") + "\"";
        }
    }
}
