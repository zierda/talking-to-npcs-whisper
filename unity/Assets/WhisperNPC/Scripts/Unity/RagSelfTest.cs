using System.Collections;
using System.IO;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// AIN4312 test: if StreamingAssets/WhisperNPC/selftest.txt exists, its lines ("Waiter|How much is the steak?")
    /// are sent through the normal pipeline one by one when the game starts, without the microphone.
    /// No file = nothing happens.
    /// </summary>
    public class RagSelfTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(VoiceSettings.StreamingPath("selftest.txt"))) return;
            if (FindFirstObjectByType<VoiceInteractionController>() == null) return;
            Application.runInBackground = true;
            new GameObject("RagSelfTest").AddComponent<RagSelfTest>();
        }

        IEnumerator Start()
        {
            var ctrl = FindFirstObjectByType<VoiceInteractionController>();
            float until = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < until && !(ctrl.IsIdle && LlmClient.Status.StartsWith("LLM: ready"))) yield return null;
            Debug.Log("[SELFTEST] start, " + LlmClient.Status);
            yield return new WaitForSeconds(1.5f);
            foreach (var line in File.ReadAllLines(VoiceSettings.StreamingPath("selftest.txt")))
            {
                var x = line.Split('|');
                if (x.Length != 2) continue;
                NpcAgent npc = null;
                foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None)) if (n.npcId == x[0]) npc = n;
                if (npc == null) { Debug.Log("[SELFTEST] no NPC " + x[0]); continue; }
                ctrl.SayTyped(npc, x[1]);
                yield return null;
                while (!ctrl.IsIdle) yield return null;
                Debug.Log($"[SELFTEST] {x[0]} | {x[1]} => {(npc.bubble != null ? npc.bubble.text : "")}");
                yield return new WaitForSeconds(4.5f);
            }
            Debug.Log("[SELFTEST] done");
        }
    }
}
