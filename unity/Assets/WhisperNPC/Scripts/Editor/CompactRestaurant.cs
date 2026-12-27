#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhisperNpc.EditorTools
{
    /// <summary>
    /// Tools → Whisper NPC → 6. Make Restaurant Compact. Shrinks the whole room (floor, walls, furniture,
    /// spots, decor) around the entrance by a factor, while the characters keep their size. The
    /// characters' start positions and the second waiter's route move with the room.
    /// Everything static is grouped under "Environment"; its scale is the compact factor.
    /// </summary>
    public static class CompactRestaurant
    {
        public const float Factor = 0.75f;

        [MenuItem("Tools/Whisper NPC/6. Make Restaurant Compact (75%)")]
        public static void Menu()
        {
            var env = GameObject.Find("Environment");
            if (env != null && Mathf.Abs(env.transform.localScale.x - 1f) > 0.001f)
            { EditorUtility.DisplayDialog("Whisper NPC", "The restaurant is already compact.", "OK"); return; }
            Apply(Factor, moveCharacters: true);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        /// <summary>Temporarily back to full size (used by Dress Restaurant before rebuilding the decor). Returns the old factor.</summary>
        public static float Expand()
        {
            var env = GameObject.Find("Environment");
            if (env == null) return 1f;
            float f = env.transform.localScale.x;
            if (Mathf.Abs(f - 1f) < 0.001f) return 1f;
            // (the decor, background people included, is rebuilt right after this, so only the room needs expanding)
            env.transform.localScale = Vector3.one;
            return f;
        }

        public static void Apply(float f, bool moveCharacters)
        {
            var env = GameObject.Find("Environment");
            if (env == null) env = new GameObject("Environment");
            env.transform.position = Vector3.zero; env.transform.rotation = Quaternion.identity; env.transform.localScale = Vector3.one;

            foreach (var root in env.scene.GetRootGameObjects())
            {
                if (root == env || IsDynamic(root)) continue;
                root.transform.SetParent(env.transform, true);
            }
            // background people: keep their size, move their position (and the walking route)
            var ambients = new System.Collections.Generic.List<Transform>();
            foreach (var a in Object.FindObjectsByType<AmbientCharacter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                ambients.Add(a.transform);
                if (a.waypoints != null) for (int i = 0; i < a.waypoints.Length; i++) a.waypoints[i] = Scale(a.waypoints[i], f);
            }
            foreach (var a in Object.FindObjectsByType<AmbientDiner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ambients.Add(a.transform);

            env.transform.localScale = Vector3.one * f;

            foreach (var t in ambients)
            {
                var parent = t.parent;
                var pos = t.position;                  // already scaled by the environment
                t.SetParent(null, true);
                t.localScale = Vector3.one;           // back to full size
                t.position = new Vector3(pos.x, 0.05f, pos.z);
                t.SetParent(parent, true);             // stays under Decor (inherits the room scale)...
                t.localScale = Vector3.one / f;        // ...but compensates it
            }

            if (moveCharacters)
            {
                foreach (var npc in Object.FindObjectsByType<NpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    npc.transform.position = Scale(npc.transform.position, f);
                var player = Object.FindFirstObjectByType<SimplePlayerMover>(FindObjectsInactive.Include);
                if (player != null) player.transform.position = Scale(player.transform.position, f);
            }
        }

        static bool IsSun(GameObject go) { var l = go.GetComponent<Light>(); return l != null && l.type == LightType.Directional; }

        static Vector3 Scale(Vector3 p, float f) => new Vector3(p.x * f, p.y, p.z * f);

        /// <summary>Things that keep their size: characters, camera, lights for the sky, runtime managers.</summary>
        static bool IsDynamic(GameObject go) =>
            go.GetComponentInChildren<NpcAgent>(true) != null || go.GetComponentInChildren<SimplePlayerMover>(true) != null ||
            go.GetComponent<Camera>() != null || IsSun(go) ||
            go.GetComponentInChildren<VoiceInteractionController>(true) != null || go.GetComponentInChildren<DialogueDirector>(true) != null ||
            go.name == "EventSystem";
    }
}
#endif
