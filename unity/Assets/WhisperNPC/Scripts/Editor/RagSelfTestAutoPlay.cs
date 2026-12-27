using System.IO;
using UnityEditor;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>AIN4312 test: starts and stops Play once per editor session if selftest.txt exists.</summary>
    [InitializeOnLoad]
    static class RagSelfTestAutoPlay
    {
        const string Key = "WhisperNpc.RagSelfTest";
        static string FilePath => Path.Combine(Application.dataPath, "StreamingAssets/WhisperNPC/selftest.txt");

        static RagSelfTestAutoPlay()
        {
            if (!File.Exists(FilePath)) return;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.update -= TryStart;
            EditorApplication.update += TryStart;
        }

        static void TryStart()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryStart;
            if (SessionState.GetBool(Key, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Key, true);
            Debug.Log("[SELFTEST] entering Play mode");
            EditorApplication.EnterPlaymode();
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (msg == "[SELFTEST] done") EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
    }
}
