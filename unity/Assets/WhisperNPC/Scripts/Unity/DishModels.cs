using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>Food models the Waiter puts on the table (filled by Tools → Whisper NPC → 4. Apply Characters).</summary>
    public class DishModels : MonoBehaviour
    {
        [Serializable] public class Entry { public string dish; public GameObject prefab; }
        public List<Entry> dishes = new List<Entry>();
        public GameObject plate;
        [Tooltip("Size of the food model on the table (longest side, metres).")]
        public float foodSize = 0.3f;

        static readonly HashSet<string> Drinks = new HashSet<string> { "wine", "water", "lemonade" };

        /// <summary>Creates the dish at pos (on the table top). Returns null if there is no model for it.</summary>
        public GameObject Spawn(string dish, Vector3 pos)
        {
            var e = dishes.Find(x => string.Equals(x.dish, dish, StringComparison.OrdinalIgnoreCase));
            if (e == null || e.prefab == null) return null;
            var root = new GameObject("Dish_" + dish);
            root.transform.position = pos;
            float y = 0f;
            if (plate != null && !Drinks.Contains(dish))
            {
                var p = Fit(Instantiate(plate, root.transform), foodSize * 1.3f, pos);
                y = Height(p);
            }
            Fit(Instantiate(e.prefab, root.transform), Drinks.Contains(dish) ? foodSize * 0.8f : foodSize, pos + Vector3.up * y);
            root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            return root;
        }

        static GameObject Fit(GameObject go, float size, Vector3 bottom)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var b = Bounds(go);
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.001f);
            go.transform.localScale *= size / longest;
            b = Bounds(go);
            go.transform.position += new Vector3(bottom.x - b.center.x, bottom.y - b.min.y, bottom.z - b.center.z);
            return go;
        }

        static float Height(GameObject go) => Bounds(go).size.y;

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
