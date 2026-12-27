using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Hides the name labels above the characters ("Host", "Date", "Waiter"); place labels stay when the game starts, so the scene
    /// looks like a game. Untick "hideLabels" on the HideNameLabels object (created at runtime) to see them.
    /// </summary>
    public class HideNameLabels : MonoBehaviour
    {
        public static bool hideLabels = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hideLabels) return;
            foreach (var t in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.gameObject.name == "Label") t.gameObject.SetActive(false);   // names above characters and place names (window table, terrace, ...)
        }
    }
}
