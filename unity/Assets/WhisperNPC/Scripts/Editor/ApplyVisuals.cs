#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhisperNpc.EditorTools
{
    /// <summary>
    /// Tools → Whisper NPC → 4. Apply Characters (Kenney Mini Characters).
    /// Puts a character model inside each grey-box capsule (player, Host, Date, Waiter), hides the
    /// capsule, builds an Animator (idle / walk / sit / dance) and gives the Waiter real food models.
    /// Run it with the Restaurant scene open. Safe to run again (old models are replaced).
    /// </summary>
    public static class ApplyVisuals
    {
        const string Art = "Assets/WhisperNPC/Art/";
        public const float CharacterHeight = 1.2f;   // chibi characters look better a bit smaller than people
        static readonly Dictionary<string, string> Roles = new Dictionary<string, string>
        {
            { "Player", "character-male-f" },
            { "Date",   "character-female-c" },
            { "Host",   "character-male-d" },
            { "Waiter", "character-male-e" },
        };
        static readonly string[] LoopClips = { "idle", "walk", "sit", "emote-yes", "sprint", "holding-right", "static" };

        [MenuItem("Tools/Whisper NPC/4. Apply Characters (Kenney)")]
        public static void Apply()
        {
            var targets = new Dictionary<string, Transform>();
            foreach (var npc in Object.FindObjectsByType<NpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                targets[npc.npcId] = npc.transform;
            var player = Object.FindFirstObjectByType<SimplePlayerMover>(FindObjectsInactive.Include);
            if (player != null) targets["Player"] = player.transform;
            if (targets.Count == 0) { EditorUtility.DisplayDialog("Whisper NPC", "Open the Restaurant scene first.", "OK"); return; }

            foreach (var kv in Roles)
            {
                if (!targets.TryGetValue(kv.Key, out var root)) { Debug.LogWarning($"[WhisperNPC] No '{kv.Key}' in the scene"); continue; }
                try
                {
                    var fbx = Art + "Characters/" + kv.Value + ".fbx";
                    ConfigureImporter(fbx);
                    var controller = BuildController(fbx, kv.Value);
                    PutModel(root, fbx, controller);
                    Debug.Log($"[WhisperNPC] {kv.Key} → {kv.Value}");
                }
                catch (System.Exception e) { Debug.LogError($"[WhisperNPC] {kv.Key}: {e}"); }
            }

            AssignFood();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[WhisperNPC] Characters applied. If someone walks backwards, use Tools → Whisper NPC → Flip Character Facing.");
        }

        [MenuItem("Tools/Whisper NPC/Flip Character Facing")]
        public static void Flip()
        {
            foreach (var d in Object.FindObjectsByType<CharacterAnimDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (d.model != null) d.model.localRotation *= Quaternion.Euler(0, 180, 0);
            foreach (var a in Object.FindObjectsByType<AmbientCharacter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (a.model != null) a.model.localRotation *= Quaternion.Euler(0, 180, 0);
            foreach (var a in Object.FindObjectsByType<AmbientDiner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (a.animator != null) a.animator.transform.localRotation *= Quaternion.Euler(0, 180, 0);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        internal static void ConfigureImporter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogError("[WhisperNPC] Missing model: " + path); return; }
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips) c.loopTime = LoopClips.Contains(c.name);
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }

        static AnimationClip Clip(string fbx, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);

        internal static AnimatorController BuildController(string fbx, string id)
        {
            var dir = Art + "Characters/Controllers";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art + "Characters", "Controllers");
            var path = $"{dir}/{id}.controller";
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Dance", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Yes", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("No", AnimatorControllerParameterType.Trigger);

            var sm = ac.layers[0].stateMachine;
            var idle = sm.AddState("Idle"); idle.motion = Clip(fbx, "idle");
            var walk = sm.AddState("Walk"); walk.motion = Clip(fbx, "walk");
            var sit = sm.AddState("Sit"); sit.motion = Clip(fbx, "sit");
            var dance = sm.AddState("Dance"); dance.motion = Clip(fbx, "emote-yes"); dance.speed = 1.4f;
            var yes = sm.AddState("Yes"); yes.motion = Clip(fbx, "emote-yes");
            var no = sm.AddState("No"); no.motion = Clip(fbx, "emote-no");
            sm.defaultState = idle;

            T(idle, walk, 0.1f, ("Speed", AnimatorConditionMode.Greater, 0.15f));
            T(walk, idle, 0.15f, ("Speed", AnimatorConditionMode.Less, 0.15f));
            AnyT(sm, sit, ("Sit", AnimatorConditionMode.If, 0f));
            T(sit, idle, 0.2f, ("Sit", AnimatorConditionMode.IfNot, 0f));
            AnyT(sm, dance, ("Dance", AnimatorConditionMode.If, 0f));
            T(dance, idle, 0.2f, ("Dance", AnimatorConditionMode.IfNot, 0f));
            AnyT(sm, yes, ("Yes", AnimatorConditionMode.If, 0f));
            AnyT(sm, no, ("No", AnimatorConditionMode.If, 0f));
            foreach (var s in new[] { yes, no })
            {
                var back = s.AddTransition(idle); back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.15f;
            }
            AssetDatabase.SaveAssets();
            return ac;
        }

        static void T(AnimatorState from, AnimatorState to, float dur, params (string p, AnimatorConditionMode m, float v)[] cond)
        {
            var t = from.AddTransition(to); t.hasExitTime = false; t.duration = dur;
            foreach (var c in cond) t.AddCondition(c.m, c.v, c.p);
        }

        static void AnyT(AnimatorStateMachine sm, AnimatorState to, params (string p, AnimatorConditionMode m, float v)[] cond)
        {
            var t = sm.AddAnyStateTransition(to); t.hasExitTime = false; t.duration = 0.15f; t.canTransitionToSelf = false;
            foreach (var c in cond) t.AddCondition(c.m, c.v, c.p);
        }

        static void PutModel(Transform root, string fbx, RuntimeAnimatorController controller)
        {
            var old = root.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            model.name = "Model";

            // capsule: hide it but keep its collider
            var capsuleRenderer = root.GetComponent<MeshRenderer>();
            if (capsuleRenderer != null) capsuleRenderer.enabled = false;

            // size: about 1.5 m tall in world space, feet on the floor
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            var b = Bounds(model);
            float worldH = Mathf.Max(0.01f, b.size.y);
            float k = CharacterHeight / worldH;
            var parentScale = root.lossyScale;
            model.transform.localScale = new Vector3(k / parentScale.x, k / parentScale.y, k / parentScale.z);
            b = Bounds(model);
            float floorY = root.position.y - (root.GetComponent<Collider>() != null ? root.GetComponent<Collider>().bounds.extents.y : 1f);
            model.transform.position += Vector3.up * (floorY - b.min.y);

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            var driver = root.GetComponent<CharacterAnimDriver>();
            if (driver == null) driver = root.gameObject.AddComponent<CharacterAnimDriver>();
            driver.animator = anim;
            driver.model = model.transform;
            var npc = root.GetComponent<NpcAgent>();
            if (npc != null)
            {
                npc.animator = null;   // the old "SetTrigger(intent)" hook is not used with these models
                if (npc.bubble != null)   // speech bubble just above the (smaller) head
                    npc.bubble.transform.position = new Vector3(root.position.x, floorY + CharacterHeight + 0.45f, root.position.z);
            }   // the old "SetTrigger(intent)" hook is not used with these models
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void AssignFood()
        {
            var map = new (string dish, string model)[]
            {
                ("pasta", "bowl-broth"), ("pizza", "pizza"), ("salad", "salad"), ("soup", "bowl-soup"),
                ("steak", "meat-cooked"), ("wine", "glass-wine"), ("water", "glass"), ("lemonade", "soda-glass"),
                ("breadsticks", "loaf-baguette"), ("dessert", "cake"), ("bill", "plate-rectangle"),
            };
            foreach (var npc in Object.FindObjectsByType<NpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!npc.deliversOrders) continue;
                var dm = npc.GetComponent<DishModels>();
                if (dm == null) dm = npc.gameObject.AddComponent<DishModels>();
                dm.dishes.Clear();
                foreach (var (dish, model) in map)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Food/" + model + ".fbx");
                    if (go == null) { Debug.LogWarning("[WhisperNPC] Food model missing: " + model); continue; }
                    dm.dishes.Add(new DishModels.Entry { dish = dish, prefab = go });
                }
                dm.plate = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Food/plate-dinner.fbx");
            }
        }
    }
}
#endif
