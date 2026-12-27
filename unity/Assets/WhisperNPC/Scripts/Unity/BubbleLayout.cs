using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Stops speech bubbles from overlapping: every frame the visible bubbles are measured on screen and,
    /// where two overlap, the one that is further back (or appeared later) is lifted above the other.
    /// Works for the NPC bubbles, the player's bubble and the guests'.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public class BubbleLayout : MonoBehaviour
    {
        public float gapPixels = 8f;
        readonly Dictionary<Transform, Vector3> _base = new Dictionary<Transform, Vector3>();
        readonly List<TMP_Text> _all = new List<TMP_Text>();
        float _rescanAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<NpcAgent>() != null) new GameObject("BubbleLayout").AddComponent<BubbleLayout>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (Time.time > _rescanAt)
            {
                _all.Clear();
                foreach (var b in FindObjectsByType<SpeechBubbleBackground>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    _all.Add(b.GetComponent<TMP_Text>());
                _rescanAt = Time.time + 1f;
            }

            // visible bubbles, back at their normal height
            var vis = new List<(TMP_Text t, Rect r, float dist)>();
            foreach (var t in _all)
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                var tr = t.transform;
                if (!_base.ContainsKey(tr)) _base[tr] = tr.localPosition;
                tr.localPosition = _base[tr];
                var r = ScreenRect(cam, t);
                if (r.width > 0f) vis.Add((t, r, Vector3.Distance(cam.transform.position, tr.position)));
            }
            if (vis.Count < 2) return;

            // nearest bubble keeps its place; others move up until they don't overlap anything placed before them
            vis.Sort((a, b) => a.dist.CompareTo(b.dist));
            var placed = new List<Rect>();
            for (int i = 0; i < vis.Count; i++)
            {
                var (t, r, dist) = vis[i];
                float lift = 0f;
                for (int guard = 0; guard < 6; guard++)
                {
                    bool moved = false;
                    foreach (var p in placed)
                    {
                        var rr = new Rect(r.x, r.y + lift, r.width, r.height);
                        if (rr.Overlaps(p)) { lift = p.yMax + gapPixels - r.y; moved = true; }
                    }
                    if (!moved) break;
                }
                if (lift > 0f)
                {
                    float unitsPerPixel = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                    t.transform.position += Vector3.up * lift * unitsPerPixel;
                }
                placed.Add(new Rect(r.x, r.y + lift, r.width, r.height));
            }
        }

        /// <summary>The bubble's rectangle on screen (text bounds + padding), in pixels, y up.</summary>
        static Rect ScreenRect(Camera cam, TMP_Text t)
        {
            var b = t.textBounds;
            if (b.size.x <= 0f) return new Rect();
            var pad = new Vector3(0.4f, 0.35f, 0f);
            var min = t.transform.TransformPoint(b.min - pad);
            var max = t.transform.TransformPoint(b.max + pad);
            var a = cam.WorldToScreenPoint(min);
            var c = cam.WorldToScreenPoint(max);
            if (a.z < 0f || c.z < 0f) return new Rect();
            return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
        }
    }
}
