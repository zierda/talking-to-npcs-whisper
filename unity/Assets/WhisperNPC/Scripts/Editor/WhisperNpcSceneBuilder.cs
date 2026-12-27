using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WhisperNpc.EditorTools
{
    /// <summary>
    /// Menu: Tools → Whisper NPC → ...
    /// Builds grey-box scenes (capsules and cubes) so you can test right away.
    /// Everything is ordinary GameObjects — move them, or drop real models in as children later.
    /// </summary>
    public static class WhisperNpcSceneBuilder
    {
        const string SceneDir = "Assets/WhisperNPC/Scenes";
        const string MatDir = "Assets/WhisperNPC/Materials";

        [MenuItem("Tools/Whisper NPC/1. Create Restaurant Scene")]
        public static void CreateRestaurantScene()
        {
            if (!NewScene()) return;

            // ---- ground, floor, low walls (low so the camera can see inside)
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
            Paint(ground, "Ground", new Color(0.45f, 0.55f, 0.42f));

            Box("Floor", new Vector3(0f, 0.025f, 8f), new Vector3(20f, 0.05f, 16f), "Floor", new Color(0.62f, 0.45f, 0.32f));
            var wall = new Color(0.92f, 0.86f, 0.78f);
            Box("Wall_Back", new Vector3(0f, 0.6f, 16f), new Vector3(20f, 1.2f, 0.3f), "Wall", wall);
            Box("Wall_Left", new Vector3(-10f, 0.6f, 8f), new Vector3(0.3f, 1.2f, 16f), "Wall", wall);
            Box("Wall_Right", new Vector3(10f, 0.6f, 8f), new Vector3(0.3f, 1.2f, 16f), "Wall", wall);
            Box("Wall_FrontLeft", new Vector3(-5.75f, 0.6f, 0f), new Vector3(8.5f, 1.2f, 0.3f), "Wall", wall);
            Box("Wall_FrontRight", new Vector3(5.75f, 0.6f, 0f), new Vector3(8.5f, 1.2f, 0.3f), "Wall", wall);
            Box("Window_Glass", new Vector3(-9.8f, 1.6f, 11f), new Vector3(0.1f, 0.8f, 4f), "Glass", new Color(0.6f, 0.8f, 1f));

            var door = Box("Door", new Vector3(0f, 0.6f, 0f), new Vector3(3f, 1.2f, 0.2f), "Door", new Color(0.55f, 0.1f, 0.15f));
            var doorOpener = door.AddComponent<GateOpener>();
            doorOpener.openDepth = 1.3f;
            Label(door.transform, "entrance", 1.3f);

            // ---- furniture
            var tableWindow = Box("Table_Window", new Vector3(-7.5f, 0.375f, 11f), new Vector3(1.6f, 0.75f, 1.6f), "Table", new Color(0.95f, 0.95f, 0.95f));
            Label(tableWindow.transform, "window table", 1.2f);
            var tableCenter = Box("Table_Center", new Vector3(0f, 0.375f, 9f), new Vector3(1.6f, 0.75f, 1.6f), "Table", new Color(0.95f, 0.95f, 0.95f));
            Label(tableCenter.transform, "center table", 1.2f);
            var bar = Box("Bar", new Vector3(6f, 0.55f, 14.5f), new Vector3(6f, 1.1f, 0.8f), "Bar", new Color(0.35f, 0.22f, 0.15f));
            Label(bar.transform, "bar", 1.4f);
            var tableTerrace = Box("Table_Terrace", new Vector3(-7f, 0.375f, -3.5f), new Vector3(1.6f, 0.75f, 1.6f), "TerraceTable", new Color(0.9f, 0.85f, 0.5f));
            Label(tableTerrace.transform, "terrace", 1.2f);
            var danceFloor = Box("DanceFloor", new Vector3(-5f, 0.06f, 4f), new Vector3(4f, 0.06f, 4f), "DanceFloor", new Color(0.6f, 0.3f, 0.85f));
            Label(danceFloor.transform, "dance floor", 0.8f);
            var kitchen = Box("KitchenDoor", new Vector3(8.5f, 1f, 7f), new Vector3(2f, 2f, 0.3f), "Kitchen", new Color(0.95f, 0.6f, 0.2f));
            Label(kitchen.transform, "kitchen", 1.4f);

            // ---- spots where the Date walks to (names = "place" slot values in intents.json)
            var spots = new GameObject("Spots").transform;
            var sWindow = Spot(spots, "window", new Vector3(-6.2f, 1f, 11f));
            var sBar = Spot(spots, "bar", new Vector3(5f, 1f, 13.5f));
            var sTerrace = Spot(spots, "terrace", new Vector3(-5.8f, 1f, -3.5f));
            var sDance = Spot(spots, "dance floor", new Vector3(-5f, 1f, 4f));
            var sCenter = Spot(spots, "center", new Vector3(1.3f, 1f, 9f));
            var sEntrance = Spot(spots, "entrance", new Vector3(0f, 1f, -1.3f));
            var waiterHome = Spot(spots, "waiter home", new Vector3(8.5f, 1f, 5.8f));

            // ---- player
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 1f, -8f);
            Paint(player, "Player", Color.white);
            player.AddComponent<SimplePlayerMover>();
            player.AddComponent<PushToTalkRecorder>();
            player.AddComponent<SpeechToText>();
            player.AddComponent<DialogueDirector>();
            player.AddComponent<VoiceInteractionController>();

            // ---- NPCs
            var host = Npc("Host", new Vector3(2.6f, 1f, -1.3f), new Color(0.15f, 0.15f, 0.2f), player.transform);
            var openAction = new IntentAction { intent = "OpenDoor", onTriggered = new UnityEngine.Events.UnityEvent() };
            UnityEventTools.AddVoidPersistentListener(openAction.onTriggered, doorOpener.Open);
            host.actions.Add(openAction);

            var date = Npc("Date", new Vector3(-1.6f, 1f, -6.8f), new Color(0.95f, 0.45f, 0.6f), player.transform);
            date.mood = 2;
            date.heart = Heart(date.transform);
            date.locations.Add(new NamedLocation { name = "window", target = sWindow });
            date.locations.Add(new NamedLocation { name = "bar", target = sBar });
            date.locations.Add(new NamedLocation { name = "terrace", target = sTerrace });
            date.locations.Add(new NamedLocation { name = "dance floor", target = sDance });
            date.locations.Add(new NamedLocation { name = "center", target = sCenter });
            date.locations.Add(new NamedLocation { name = "entrance", target = sEntrance });

            var waiter = Npc("Waiter", waiterHome.position, new Color(0.2f, 0.4f, 0.85f), player.transform);
            waiter.deliversOrders = true;
            waiter.home = waiterHome;
            waiter.moveSpeed = 3.5f;
            waiter.tables.Add(tableWindow.transform);
            waiter.tables.Add(tableCenter.transform);
            waiter.tables.Add(bar.transform);
            waiter.tables.Add(tableTerrace.transform);

            Save("Restaurant");
            Debug.Log("[WhisperNPC] Restaurant scene created. Press Play, walk with WASD, hold V near an NPC.");
        }

        [MenuItem("Tools/Whisper NPC/2. Create Recording Scene")]
        public static void CreateRecordingScene()
        {
            if (!NewScene()) return;
            var go = new GameObject("PromptRecorder");
            go.AddComponent<PushToTalkRecorder>();
            go.AddComponent<PromptRecorder>();
            Selection.activeGameObject = go;
            Save("Record_Prompts");
            Debug.Log("[WhisperNPC] Recording scene created. Set the speaker name on PromptRecorder, then Play.");
        }

        [MenuItem("Tools/Whisper NPC/3. Create Benchmark Scene")]
        public static void CreateBenchmarkScene()
        {
            if (!NewScene()) return;
            new GameObject("Benchmark").AddComponent<WhisperBenchmark>();
            Save("Benchmark");
            Debug.Log("[WhisperNPC] Benchmark scene created. Press Play (needs recorded clips).");
        }

        [MenuItem("Tools/Whisper NPC/Run Parser Test (no Play needed)")]
        public static void RunParserTest() => ParserSelfTest.RunTest();

        [MenuItem("Tools/Whisper NPC/Open Logs Folder")]
        public static void OpenLogs() => EditorUtility.RevealInFinder(VoiceSettings.DataPath("logs"));

        // ------------------------------------------------------------------ helpers

        static bool NewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            return true;
        }

        static void Save(string name)
        {
            Directory.CreateDirectory(SceneDir);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), $"{SceneDir}/{name}.unity");
            AssetDatabase.Refresh();
        }

        static GameObject Box(string name, Vector3 pos, Vector3 scale, string mat, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            Paint(go, mat, color);
            return go;
        }

        static Transform Spot(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject("Spot_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        static NpcAgent Npc(string id, Vector3 pos, Color color, Transform player)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = id;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Paint(go, id, color);

            var npc = go.AddComponent<NpcAgent>();
            npc.npcId = id;
            npc.player = player;
            npc.bubble = Bubble(go.transform);
            Label(go.transform, id, 1.5f);
            return npc;
        }

        /// <summary>A little heart made of two spheres and a rotated cube (no font glyphs needed).</summary>
        static GameObject Heart(Transform parent)
        {
            var heart = new GameObject("Heart");
            heart.transform.SetParent(parent, false);
            heart.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            var red = new Color(0.95f, 0.15f, 0.3f);
            foreach (var x in new[] { -0.09f, 0.09f })
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Lobe";
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(heart.transform, false);
                s.transform.localPosition = new Vector3(x, 0.05f, 0f);
                s.transform.localScale = Vector3.one * 0.2f;
                Paint(s, "Heart", red);
            }
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tip.name = "Tip";
            Object.DestroyImmediate(tip.GetComponent<Collider>());
            tip.transform.SetParent(heart.transform, false);
            tip.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tip.transform.localScale = new Vector3(0.19f, 0.19f, 0.1f);
            Paint(tip, "Heart", red);
            heart.SetActive(false);
            return heart;
        }

        static TMP_Text Bubble(Transform parent)
        {
            var go = new GameObject("SpeechBubble");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            var t = go.AddComponent<TextMeshPro>();
            t.text = "...";
            t.fontSize = 3f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.black;
            t.rectTransform.sizeDelta = new Vector2(6f, 2f);
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static void Label(Transform parent, string text, float height)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var s = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            go.transform.position = parent.position + Vector3.up * height;
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            t.fontSize = 4f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.rectTransform.sizeDelta = new Vector2(6f, 1.5f);
        }

        static void Paint(GameObject go, string matName, Color color)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            Directory.CreateDirectory(MatDir);
            var path = $"{MatDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(r.sharedMaterial) { color = color };
                AssetDatabase.CreateAsset(mat, path);
            }
            r.sharedMaterial = mat;
        }
    }
}
