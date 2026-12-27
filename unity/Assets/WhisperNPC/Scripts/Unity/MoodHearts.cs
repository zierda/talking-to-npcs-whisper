using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Always-visible mood display for the Date: five hearts in the top-right corner.
    /// When the mood changes, the changed heart pops, a "+1" / "-1" floats away and the
    /// screen flashes (pink up, red down; the row also shakes when the mood drops).
    /// Creates itself in any scene that has an NPC called "Date", so no scene setup is needed.
    /// </summary>
    public class MoodHearts : MonoBehaviour
    {
        public string npcId = "Date";
        public float heartSize = 72f;
        public float animSeconds = 1.2f;

        NpcAgent _npc;
        int _last = -1, _delta, _changedIndex;
        float _changedAt = -10f;
        GUIStyle _heart, _label, _float;

        // ---- banner ("LEVEL 2 UNLOCKED|Second Date"), started from a dialogue action
        static string _bannerTitle, _bannerSub;
        static float _bannerAt = -100f;
        static bool _bannerBad;
        bool _failed;
        GUIStyle _bTitle, _bSub;
        public static void ShowBanner(string text, float delay = 2.5f, bool bad = false)
        {
            _bannerBad = bad;
            var p = text.Split('|');
            _bannerTitle = p[0].Trim();
            _bannerSub = p.Length > 1 ? p[1].Trim() : "";
            _bannerAt = Time.time + delay;   // after the NPC lines have been read
        }

        static readonly Color Pink = new Color(1f, 0.25f, 0.55f);
        static readonly Color Empty = new Color(0.35f, 0.35f, 0.38f, 0.85f);
        static readonly Color Red = new Color(1f, 0.12f, 0.12f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            _bannerAt = -100f; _bannerTitle = null; _bannerBad = false;   // statics survive Play mode without domain reload
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == "Date") { new GameObject("MoodHearts").AddComponent<MoodHearts>(); return; }
        }

        void Update()
        {
            if (_npc == null)
            {
                foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                    if (n.npcId == npcId) _npc = n;
                if (_npc == null) return;
            }
            if (_npc.mood == _last) return;
            if (_last >= 0)
            {
                _delta = _npc.mood - _last;
                _changedAt = Time.time;
                _changedIndex = _delta > 0 ? _npc.mood - 1 : _npc.mood;   // the heart that filled / broke
            }
            _last = _npc.mood;
            if (_npc.mood <= 0 && !_failed) StartCoroutine(Fail());
        }

        /// <summary>Mood reached 0: the Date gives up and leaves with the Waiter.</summary>
        System.Collections.IEnumerator Fail()
        {
            _failed = true;
            var director = FindFirstObjectByType<DialogueDirector>();
            if (director != null) { director.spontaneousQuestions = false; director.ClearPending(_npc); }
            yield return new WaitForSeconds(2.5f);   // let the last line be read
            _npc.Say("I think I'll... go now. Oh, hi there. Are you free after your shift?", 4f);
            if (director != null) director.RunAction("Waiter:Say:Me? ...Finally, something interesting tonight.");
            yield return new WaitForSeconds(1.5f);
            // the Waiter has no locations of its own: lend it the Date's "entrance"
            var entrance = _npc.locations.Find(l => string.Equals(l.name, "entrance", System.StringComparison.OrdinalIgnoreCase));
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == "Waiter" && entrance != null && !n.locations.Exists(l => l.name == entrance.name)) n.locations.Add(entrance);
            if (director != null) { director.RunAction("Date:GoTo:entrance"); director.RunAction("Waiter:GoTo:entrance"); }
            ShowBanner("LEVEL FAILED|Your date left with the waiter", 1.5f, true);
        }

        void OnGUI()
        {
            if (_npc == null) return;
            if (_heart == null)
            {
                _heart = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };   // hearts keep the default font (it has the ♥ glyph)
                _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 34, font = GameFont.Font };
                _float = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 40, fontStyle = FontStyle.Bold };
            }

            float t = Time.time - _changedAt;
            bool animating = t < animSeconds && _delta != 0;
            int max = Mathf.Max(1, _npc.maxMood);
            float step = heartSize * 1.15f;
            float x0 = Screen.width - 20f - max * step;
            float cy = 20f + heartSize * 0.5f;

            // 1) screen flash
            if (animating && t < 0.5f)
            {
                var c = _delta > 0 ? Pink : Red;
                c.a = 0.22f * (1f - t / 0.5f);
                GUI.color = c;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }

            // 2) shake when the mood drops
            float shake = (animating && _delta < 0 && t < 0.6f) ? Mathf.Sin(t * 70f) * 9f * (1f - t / 0.6f) : 0f;

            GUI.color = Color.white;
            GUI.Label(new Rect(x0 - 130f + shake, cy - 24f, 120f, 48f), _npc.npcId, _label);

            // 3) hearts
            for (int i = 0; i < max; i++)
            {
                float scale = 1f;
                Color col = i < _npc.mood ? Pink : Empty;
                if (animating && i == _changedIndex)
                {
                    float p = Mathf.Clamp01(t / 0.7f);
                    scale = 1f + (_delta > 0 ? 0.9f : 0.6f) * Mathf.Sin(p * Mathf.PI);
                    if (_delta < 0 && t < 0.7f) col = Mathf.Repeat(t * 8f, 1f) < 0.5f ? Red : Empty;   // broken heart blinks
                }
                float size = heartSize * scale;
                _heart.fontSize = Mathf.RoundToInt(size);
                float cx = x0 + i * step + step * 0.5f + shake;
                GUI.color = col;
                GUI.Label(new Rect(cx - size, cy - size, size * 2f, size * 2f), "♥", _heart);
            }

            // 4) floating "+1" / "-1"
            if (animating)
            {
                float a = 1f - t / animSeconds;
                var c = _delta > 0 ? Pink : Red;
                c.a = a;
                GUI.color = c;
                float fx = x0 + _changedIndex * step + step * 0.5f;
                float fy = cy + heartSize * 0.9f + t * 45f;
                string txt = (_delta > 0 ? "+" : "−") + Mathf.Abs(_delta) + " ♥";
                GUI.Label(new Rect(fx - 60f, fy - 20f, 120f, 40f), txt, _float);
            }
            DrawBanner();
            GUI.color = Color.white;
        }

        void DrawBanner()
        {
            float bt = Time.time - _bannerAt;
            float hold = _bannerBad ? 9999f : 4.5f;
            if (bt < 0f || bt > hold || string.IsNullOrEmpty(_bannerTitle)) return;
            if (_bTitle == null)
            {
                _bTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = GameFont.Font };
                _bSub = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = GameFont.Font };
            }
            float fadeIn = Mathf.Clamp01(bt / 0.4f), fadeOut = Mathf.Clamp01((hold - bt) / 0.6f);
            float a = Mathf.Min(fadeIn, fadeOut);
            // dark band across the middle
            GUI.color = new Color(0f, 0f, 0f, 0.55f * a);
            float bandH = Screen.height * 0.26f;
            GUI.DrawTexture(new Rect(0, Screen.height * 0.5f - bandH * 0.5f, Screen.width, bandH), Texture2D.whiteTexture);
            // pop-in scale (overshoot) and a slow heartbeat afterwards
            float pop = bt < 0.35f ? Mathf.Lerp(0.2f, 1.15f, bt / 0.35f)
                      : bt < 0.6f ? Mathf.Lerp(1.15f, 1f, (bt - 0.35f) / 0.25f)
                      : 1f + 0.04f * Mathf.Sin((bt - 0.6f) * 7f);
            pop = Mathf.Max(0.01f, pop);
            _bTitle.fontSize = Mathf.RoundToInt(Screen.height * 0.075f * pop);
            _bSub.fontSize = Mathf.RoundToInt(Screen.height * 0.04f);
            var c = _bannerBad ? Red : Pink; c.a = a; GUI.color = c;
            string deco = _bannerBad ? "" : "\u2665 ";
            GUI.Label(new Rect(0, Screen.height * 0.5f - bandH * 0.38f, Screen.width, bandH * 0.5f), deco + _bannerTitle + (_bannerBad ? "" : " \u2665"), _bTitle);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(0, Screen.height * 0.5f + bandH * 0.05f, Screen.width, bandH * 0.3f), _bannerSub, _bSub);
        }
    }
}
