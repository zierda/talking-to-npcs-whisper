#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhisperNpc.EditorTools
{
    /// <summary>
    /// Tools → Whisper NPC → 5. Dress Restaurant (Kenney). Replaces the grey boxes with Kenney furniture
    /// (the boxes stay as invisible colliders, so walking, seating and the NPC spots keep working) and adds
    /// chairs, bar stools, plants and lamps. Everything goes under one "Decor" object: delete it or run
    /// the tool again to start over. Move / rotate / scale anything by hand afterwards.
    /// </summary>
    public static class DressRestaurant
    {
        const string F = "Assets/WhisperNPC/Art/Furniture/";

        [MenuItem("Tools/Whisper NPC/5. Dress Restaurant (Kenney)")]
        public static void Dress()
        {
            float compact = CompactRestaurant.Expand();   // build at full size, shrink again at the end
            var old = GameObject.Find("Decor");
            if (old != null) Object.DestroyImmediate(old);
            var decor = new GameObject("Decor").transform;

            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Table_")) continue;
                var b = Box(t);
                bool terrace = t.name.Contains("Terrace");
                var tm = Stretch(terrace ? "tableRound" : "tableCloth", decor, new Vector3(b.center.x, 0f, b.center.z), new Vector3(b.size.x, 0.77f, b.size.z), 0f, "Model_" + t.name);
                Chairs(decor, tm, t.name, 4);
                Hide(t);
            }

            var bar = GameObject.Find("Bar");
            if (bar != null)
            {
                var b = Box(bar.transform);
                int n = Mathf.Max(1, Mathf.RoundToInt(b.size.x / 1.0f));
                float w = b.size.x / n;
                for (int i = 0; i < n; i++)
                {
                    var c = new Vector3(b.min.x + w * (i + 0.5f), 0f, b.center.z);
                    var seg = Place(i == 0 || i == n - 1 ? "kitchenBarEnd" : "kitchenBar", decor, c, w, b.size.z, b.size.y, 0f, "Model_Bar");
                    if (i == 0) seg.transform.rotation = Quaternion.Euler(0, 180, 0);
                }
                for (int i = 0; i < 3; i++)
                {
                    var c = new Vector3(b.min.x + b.size.x * (i + 1) / 4f, 0f, b.min.z - 0.55f);
                    Place("stoolBar", decor, c, 0.45f, 0.45f, 0.75f, 0f, "Stool_Bar");
                }
                Hide(bar.transform);
            }

            var dance = GameObject.Find("DanceFloor");
            if (dance != null) { var b = Box(dance.transform); Place("rugSquare", decor, b.center, b.size.x, b.size.z, 0.03f, 0f, "DanceFloor_Rug"); }

            // a few decorations (move them around as you like)
            Place("pottedPlant", decor, new Vector3(-9.2f, 0f, 15.2f), 0.6f, 0.6f, 1.2f, 0f, "Plant");
            Place("pottedPlant", decor, new Vector3(9.2f, 0f, 1.0f), 0.6f, 0.6f, 1.2f, 0f, "Plant");
            Place("pottedPlant", decor, new Vector3(-2.2f, 0f, 0.8f), 0.5f, 0.5f, 1.0f, 0f, "Plant_Entrance");
            Place("pottedPlant", decor, new Vector3(2.2f, 0f, 0.8f), 0.5f, 0.5f, 1.0f, 0f, "Plant_Entrance");
            Place("lampRoundFloor", decor, new Vector3(-9.2f, 0f, 9.0f), 0.5f, 0.5f, 1.8f, 0f, "Lamp");
            Place("lampRoundFloor", decor, new Vector3(9.3f, 0f, 9.5f), 0.5f, 0.5f, 1.8f, 0f, "Lamp");
            Place("speaker", decor, new Vector3(-7.6f, 0f, 2.0f), 0.6f, 0.6f, 1.1f, 45f, "Speaker");
            Place("speaker", decor, new Vector3(-2.4f, 0f, 2.0f), 0.6f, 0.6f, 1.1f, -45f, "Speaker");
            Place("coatRackStanding", decor, new Vector3(3.0f, 0f, 1.0f), 0.5f, 0.5f, 1.8f, 0f, "CoatRack");

            // ---- more tables so the room isn't empty (they block the player like the others)
            ExtraTable(decor, "Table_Extra_Back", new Vector3(-3.75f, 0f, 12.4f), food: new[] { "glass-wine", "glass-wine" });
            ExtraTable(decor, "Table_Extra_Side", new Vector3(-3.75f, 0f, 9.0f), food: new[] { "glass" });
            ExtraTable(decor, "Table_Extra_Front", new Vector3(3.75f, 0f, 5.6f), food: null);
            ExtraTable(decor, "Table_Extra_Back2", new Vector3(0f, 0f, 12.4f), food: new[] { "glass", "glass" });
            var couple = ExtraTable(decor, "CoupleTable", new Vector3(3.75f, 0f, 9.0f), food: new[] { "wine-red", "glass-wine", "glass-wine" }, chairs: 2);
            Couple(decor, couple);

            // ---- background people (no dialogue)
            Extra(decor, "character-female-d", new Vector3(-6.4f, 0.05f, 5.3f), 140f, AmbientCharacter.Mode.Dance);
            Extra(decor, "character-male-b", new Vector3(-3.6f, 0.05f, 2.7f), -40f, AmbientCharacter.Mode.Dance);
            Extra(decor, "character-female-b", new Vector3(6.0f, 0.05f, 13.55f), 0f, AmbientCharacter.Mode.Sit);
            Extra(decor, "character-male-g", new Vector3(7.5f, 0.05f, 13.55f), 0f, AmbientCharacter.Mode.Sit);
            var w2 = Extra(decor, "character-female-e", new Vector3(8.3f, 0.05f, 6.6f), -90f, AmbientCharacter.Mode.Walk);
            w2.waypoints = new[] { new Vector3(8.3f, 0, 6.6f), new Vector3(6.0f, 0, 10.7f), new Vector3(-5.6f, 0, 10.7f), new Vector3(-6.0f, 0, 7.2f), new Vector3(1.8f, 0, 7.0f) };

            // rugs under the main tables, wall lamps, more plants
            foreach (var n in new[] { "Table_Center", "Table_Window" })
            { var t = GameObject.Find(n); if (t != null) Place("rugRounded", decor, t.transform.position, 3.4f, 3.4f, 0.02f, 0f, "Rug_" + n); }
            for (int i = 0; i < 4; i++) Place("lampWall", decor, new Vector3(-7.5f + i * 5f, 0.9f, 15.75f), 0.4f, 0.3f, 0.5f, 180f, "WallLamp");
            Place("pottedPlant", decor, new Vector3(-9.2f, 0f, 4.5f), 0.6f, 0.6f, 1.3f, 0f, "Plant");
            Place("pottedPlant", decor, new Vector3(9.2f, 0f, 12.0f), 0.6f, 0.6f, 1.3f, 0f, "Plant");
            Place("plantSmall2", decor, new Vector3(-9.3f, 0f, 13.0f), 0.5f, 0.5f, 0.8f, 0f, "Plant");
            Place("bookcaseOpenLow", decor, new Vector3(-9.4f, 0f, 6.3f), 0.5f, 1.6f, 1.1f, 90f, "Shelf");

            Room(decor);
            Atmosphere(decor);
            if (compact < 0.999f) CompactRestaurant.Apply(compact, moveCharacters: false);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[WhisperNPC] Restaurant dressed. Chairs facing the wrong way? Tools → Whisper NPC → Flip Chairs.");
        }

        static Transform ExtraTable(Transform decor, string name, Vector3 c, string[] food, int chairs = 2)
        {
            var table = Stretch("tableCloth", decor, c, new Vector3(1.4f, 0.77f, 1.4f), 0f, name);
            AddCollider(table);
            Chairs(decor, table, name, chairs);
            if (food != null)
            {
                var top = Bounds(table).max.y;
                for (int i = 0; i < food.Length; i++)
                {
                    var off = new Vector3((i - (food.Length - 1) * 0.5f) * 0.3f, 0f, 0.15f * (i % 2 == 0 ? 1 : -1));
                    var f = PlaceFood(food[i], decor, c + off, top, food[i].StartsWith("wine") ? 0.35f : 0.2f);
                    if (f != null) f.name = "Prop_" + food[i];
                }
            }
            return table.transform;
        }

        /// <summary>Chairs pushed in close to the table's real edge (2 = left/right, 4 = all sides), facing it.</summary>
        static void Chairs(Transform decor, GameObject table, string tableName, int count)
        {
            var b = Bounds(table);
            var dirs = count == 4 ? new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back } : new[] { Vector3.left, Vector3.right };
            foreach (var d in dirs)
            {
                float edge = Mathf.Abs(d.x) > 0f ? b.extents.x : b.extents.z;
                var pos = new Vector3(b.center.x, 0f, b.center.z) + d * (edge + 0.40f);
                var ch = Place("chairCushion", decor, pos, 0.55f, 0.55f, 0.95f, 0f, "Chair_" + tableName);
                ch.transform.rotation = Quaternion.LookRotation(d);   // the Kenney chair model faces -Z, so this turns its seat to the table
                // re-centre after rotating so the seat stays at the table edge
                var cb = Bounds(ch);
                ch.transform.position += new Vector3(pos.x - cb.center.x, 0f, pos.z - cb.center.z);
            }
        }

        static GameObject PlaceFood(string model, Transform parent, Vector3 pos, float top, float height)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/WhisperNPC/Art/Food/" + model + ".fbx");
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            var b = Bounds(go);
            go.transform.localScale = Vector3.one * (height / Mathf.Max(b.size.y, 0.01f));
            b = Bounds(go);
            go.transform.position += new Vector3(pos.x - b.center.x, top - b.min.y, pos.z - b.center.z);
            return go;
        }

        static AmbientCharacter Extra(Transform decor, string id, Vector3 pos, float yaw, AmbientCharacter.Mode mode)
        {
            var fbx = "Assets/WhisperNPC/Art/Characters/" + id + ".fbx";
            ApplyVisuals.ConfigureImporter(fbx);
            var controller = ApplyVisuals.BuildController(fbx, id);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject("Extra_" + mode + "_" + id).transform;
            root.SetParent(decor, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            var b = Bounds(model);
            model.transform.localScale = Vector3.one * (ApplyVisuals.CharacterHeight / Mathf.Max(b.size.y, 0.01f));
            b = Bounds(model);
            model.transform.position += Vector3.up * (pos.y - b.min.y);
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            var ac = root.gameObject.AddComponent<AmbientCharacter>();
            ac.mode = mode; ac.animator = anim; ac.model = model.transform;
            return ac;
        }

        static void Couple(Transform decor, Transform table)
        {
            var guests = new[]
            {
                ("character-female-f", Vector3.left, new[] { "So I told him: cats are better.", "This wine is really good!", "Look, that couple is so cute.", "Do you want to share the tiramisu?", "Haha, stop it!" }),
                ("character-male-a",   Vector3.right, new[] { "You always say that!", "Should we order dessert?", "I think the waiter hates us.", "No way, really?", "The pasta here is the best." }),
            };
            AmbientDiner first = null, second = null;
            foreach (var (id, side, lines) in guests)
            {
                var fbx = "Assets/WhisperNPC/Art/Characters/" + id + ".fbx";
                ApplyVisuals.ConfigureImporter(fbx);
                var controller = ApplyVisuals.BuildController(fbx, id);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var root = new GameObject("Guest_" + id).transform;
                root.SetParent(decor, false);
                root.position = new Vector3(table.position.x, 0.05f, table.position.z) + side * 1.1f;
                root.rotation = Quaternion.LookRotation(-side);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                var b = Bounds(model);
                model.transform.localScale = Vector3.one * (ApplyVisuals.CharacterHeight / Mathf.Max(b.size.y, 0.01f));
                b = Bounds(model);
                model.transform.position += Vector3.up * (0.05f - b.min.y);
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                var diner = root.gameObject.AddComponent<AmbientDiner>();
                diner.animator = anim;
                diner.lines = lines;
                if (first == null) { first = diner; diner.startsTalking = true; } else second = diner;
            }
            if (first != null && second != null) { first.partner = second; second.partner = first; }
        }

        /// <summary>Warm evening light, nicer floor and walls, a few lamp lights.</summary>
        static void Atmosphere(Transform decor)
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { l.color = new Color(1f, 0.85f, 0.7f); l.intensity = 0.9f; l.shadows = LightShadows.Soft; }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.36f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.95f, 0.76f, 0.62f);   // warm evening haze outside
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 70f;

            Tint("Floor", new Color(0.58f, 0.40f, 0.27f));
            Tint("Wall", new Color(0.93f, 0.78f, 0.70f));
            Tint("Ground", new Color(0.36f, 0.50f, 0.36f));
            Tint("DanceFloor", new Color(0.35f, 0.2f, 0.45f));

            var spots = new[] { new Vector3(0f, 2.6f, 9f), new Vector3(-7.5f, 2.6f, 11f), new Vector3(3.75f, 2.6f, 9f), new Vector3(6f, 2.6f, 13.8f), new Vector3(-5f, 2.8f, 4f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var go = new GameObject("WarmLight");
                go.transform.SetParent(decor, false);
                go.transform.position = spots[i];
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 6f;
                l.intensity = i == spots.Length - 1 ? 3f : 2f;
                l.color = i == spots.Length - 1 ? new Color(0.85f, 0.5f, 1f) : new Color(1f, 0.75f, 0.45f);   // purple over the dance floor
            }
        }

        /// <summary>Wooden floor tiles, taller walls with windows (front stays low for the camera), a real kitchen door, a terrace.</summary>
        static void Room(Transform decor)
        {
            // floor: 2 x 2 m wooden tiles over the whole dining room
            var floorRoot = new GameObject("FloorTiles").transform; floorRoot.SetParent(decor, false);
            for (float x = -9f; x <= 9f; x += 2f)
                for (float z = 1f; z <= 15f; z += 2f)
                    Stretch("floorFull", floorRoot, new Vector3(x, 0.05f, z), new Vector3(2f, 0.02f, 2f), 0f, "FloorTile", bottom: 0.03f);
            Hide(GameObject.Find("Floor")?.transform);

            // walls: back, left, right at 1.8 m (low enough for the follow camera to see over)
            const float h = 1.8f;
            var wallRoot = new GameObject("Walls").transform; wallRoot.SetParent(decor, false);
            for (int i = 0; i < 10; i++)
                Stretch(i % 3 == 1 ? "wallWindow" : "wall", wallRoot, new Vector3(-9f + i * 2f, 0f, 16f), new Vector3(2f, h, 0.3f), 180f, "Wall_Back");
            for (int i = 0; i < 8; i++)
            {
                Stretch(i == 5 ? "wallWindow" : "wall", wallRoot, new Vector3(-10f, 0f, 1f + i * 2f), new Vector3(2f, h, 0.3f), 90f, "Wall_Left");
                if (i == 3) continue;   // the kitchen door goes here
                Stretch(i % 3 == 0 ? "wallWindow" : "wall", wallRoot, new Vector3(10f, 0f, 1f + i * 2f), new Vector3(2f, h, 0.3f), -90f, "Wall_Right");
            }
            foreach (var n in new[] { "Wall_Back", "Wall_Left", "Wall_Right", "Window_Glass" }) Hide(GameObject.Find(n)?.transform);

            // kitchen: a doorway in the right wall instead of the orange box
            var kitchen = GameObject.Find("KitchenDoor");
            if (kitchen != null)
            {
                Stretch("doorwayFront", wallRoot, new Vector3(10f, 0f, kitchen.transform.position.z), new Vector3(2f, h, 0.3f), -90f, "KitchenDoorway");
                Hide(kitchen.transform);
            }

            // terrace: a rug and plants around the table outside
            var terrace = GameObject.Find("Table_Terrace");
            if (terrace != null)
            {
                var c = terrace.transform.position;
                Place("rugRectangle", decor, new Vector3(c.x, 0f, c.z), 4f, 3f, 0.02f, 0f, "Terrace_Rug");
                foreach (var o in new[] { new Vector3(-2.2f, 0, -1.6f), new Vector3(2.2f, 0, -1.6f), new Vector3(-2.2f, 0, 1.6f), new Vector3(2.2f, 0, 1.6f) })
                    Place("pottedPlant", decor, c + o, 0.6f, 0.6f, 1.2f, 0f, "Terrace_Plant");
            }
        }

        /// <summary>Like Place, but scales each axis separately so the model fills the size exactly (walls, floor tiles).</summary>
        static GameObject Stretch(string model, Transform parent, Vector3 bottomCenter, Vector3 size, float yaw, string name, float bottom = 0.05f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(F + model + ".fbx");
            if (prefab == null) { Debug.LogWarning("[WhisperNPC] Missing furniture model: " + model); return new GameObject(name); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.rotation = Quaternion.identity;
            var b = Bounds(go);
            go.transform.localScale = new Vector3(size.x / Mathf.Max(b.size.x, 0.01f), size.y / Mathf.Max(b.size.y, 0.01f), size.z / Mathf.Max(b.size.z, 0.01f));
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            b = Bounds(go);
            go.transform.position += new Vector3(bottomCenter.x - b.center.x, bottom - b.min.y, bottomCenter.z - b.center.z);
            return go;
        }

        static void Tint(string materialName, Color c)
        {
            foreach (var guid in AssetDatabase.FindAssets(materialName + " t:Material", new[] { "Assets/WhisperNPC" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != materialName) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                EditorUtility.SetDirty(m);
            }
        }

        static void AddCollider(GameObject go)
        {
            var b = Bounds(go);
            var col = go.AddComponent<BoxCollider>();
            col.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.lossyScale;
            col.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
        }

        [MenuItem("Tools/Whisper NPC/Flip Chairs")]
        public static void FlipChairs()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Chair_")) continue;
                var before = Bounds(t.gameObject).center;            // turn around the chair's middle, not its pivot
                t.rotation *= Quaternion.Euler(0, 180, 0);
                var after = Bounds(t.gameObject).center;
                t.position += new Vector3(before.x - after.x, 0f, before.z - after.z);
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        /// <summary>Puts a furniture model so that it fits into sizeX × sizeZ × height (uniform scale), standing on y = bottom.</summary>
        static GameObject Place(string model, Transform parent, Vector3 center, float sizeX, float sizeZ, float height, float yaw, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(F + model + ".fbx");
            if (prefab == null) { Debug.LogWarning("[WhisperNPC] Missing furniture model: " + model); return new GameObject(name); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = Bounds(go);
            float k = Mathf.Min(sizeX / Mathf.Max(b.size.x, 0.01f), sizeZ / Mathf.Max(b.size.z, 0.01f), height / Mathf.Max(b.size.y, 0.01f));
            go.transform.localScale = Vector3.one * k;
            b = Bounds(go);
            go.transform.position += new Vector3(center.x - b.center.x, 0.05f - b.min.y, center.z - b.center.z);   // 0.05 = top of the floor
            return go;
        }

        static void Hide(Transform t) { if (t == null) return; var r = t.GetComponent<Renderer>(); if (r != null) r.enabled = false; }

        static Bounds Box(Transform t)
        {
            var c = t.GetComponent<Collider>();
            if (c != null) return c.bounds;
            var r = t.GetComponent<Renderer>();
            return r != null ? r.bounds : new Bounds(t.position, Vector3.one);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
#endif
