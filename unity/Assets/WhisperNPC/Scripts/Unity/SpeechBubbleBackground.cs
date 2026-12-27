using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Draws a rounded white bubble (with a small tail) behind each NPC's speech text and
    /// resizes it to the text every frame. Added automatically to every NpcAgent's bubble.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class SpeechBubbleBackground : MonoBehaviour
    {
        public Color fill = new Color(1f, 1f, 1f, 0.95f);
        public Color outline = new Color(0.15f, 0.12f, 0.2f, 1f);
        public Vector2 padding = new Vector2(0.35f, 0.25f);
        public float outlineWidth = 0.06f;

        TMP_Text _text;
        SpriteRenderer _border, _body, _tailBorder, _tail;
        static Sprite _rounded, _square;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (var npc in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (npc.bubble != null && npc.bubble.GetComponent<SpeechBubbleBackground>() == null)
                    npc.bubble.gameObject.AddComponent<SpeechBubbleBackground>();
        }

        void Awake()
        {
            _text = GetComponent<TMP_Text>();
            if (_rounded == null) _rounded = MakeRounded(64, 22);
            if (_square == null) _square = MakeRounded(32, 4);
            _border = Make("BubbleOutline", _rounded, outline, 0.03f, -3);
            _tailBorder = Make("TailOutline", _square, outline, 0.03f, -3);
            _body = Make("Bubble", _rounded, fill, 0.02f, -2);
            _tail = Make("Tail", _square, fill, 0.02f, -2);
            var r = _text.GetComponent<Renderer>();
            if (r != null) r.sortingOrder = 1;
        }

        SpriteRenderer Make(string name, Sprite sprite, Color color, float z, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0, z);   // behind the text (text faces -Z)
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            bool show = _text.enabled && !string.IsNullOrEmpty(_text.text);
            _border.enabled = _body.enabled = _tail.enabled = _tailBorder.enabled = show;
            if (!show) return;
            _body.color = _tail.color = fill;
            _border.color = _tailBorder.color = outline;

            _text.ForceMeshUpdate();
            var b = _text.textBounds;
            var size = new Vector2(b.size.x, b.size.y) + padding * 2f;
            size.x = Mathf.Max(size.x, 0.9f);
            Vector3 c = new Vector3(b.center.x, b.center.y, 0f);

            Place(_body, c, size, 0.02f);
            Place(_border, c, size + Vector2.one * outlineWidth * 2f, 0.03f);

            // tail: a small rotated square under the bubble
            float tail = 0.32f;
            var tc = new Vector3(c.x, c.y - size.y * 0.5f, 0f);
            Place(_tail, tc, new Vector2(tail, tail), 0.015f, 45f);
            Place(_tailBorder, tc + Vector3.down * outlineWidth, new Vector2(tail, tail) + Vector2.one * outlineWidth * 2f, 0.03f, 45f);
        }

        static void Place(SpriteRenderer sr, Vector3 center, Vector2 size, float z, float rotZ = 0f)
        {
            sr.transform.localPosition = new Vector3(center.x, center.y, z);
            sr.transform.localRotation = Quaternion.Euler(0, 0, rotZ);
            sr.size = size;
        }

        static Sprite MakeRounded(int px, int radius)
        {
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var cols = new Color32[px * px];
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (px - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (px - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                    cols[y * px + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(cols);
            tex.Apply();
            float b = radius + 1;
            return Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }
}
