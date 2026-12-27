using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// A small "Try saying..." bar at the bottom of the screen with ideas that fit the moment
    /// (at the door, with the Date, at the table, while someone waits for an answer...). It stays faint
    /// and becomes clearly visible after a few seconds of silence, so the player is never stuck.
    /// </summary>
    public class HintBar : MonoBehaviour
    {
        public float silenceSeconds = 5f;

        NpcAgent _date, _host, _waiter;
        DialogueDirector _director;
        Transform _player, _door;
        GUIStyle _style, _small;
        bool _danced;
        string _shown = "";
        float _changedAt, _alpha;
        int _rotate;
        float _rotateAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<NpcAgent>() != null && FindFirstObjectByType<SimplePlayerMover>() != null)
                new GameObject("HintBar").AddComponent<HintBar>();
        }

        void Start()
        {
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
            {
                if (n.npcId == "Date") _date = n;
                if (n.npcId == "Host") _host = n;
                if (n.npcId == "Waiter") _waiter = n;
            }
            _director = FindFirstObjectByType<DialogueDirector>();
            _player = FindFirstObjectByType<SimplePlayerMover>().transform;
            var d = GameObject.Find("Door"); if (d != null) _door = d.transform;
        }

        string Hint()
        {
            if (_date != null && _date.mood <= 0) return "";                                   // level failed
            if (_date != null && _date.State == NpcState.Dancing) _danced = true;

            // someone is waiting for an answer
            if (_director != null && _director.Pending != null)
            {
                var q = _director.Pending;
                switch (q.id)
                {
                    case "order": return "Order:  \"The pasta, please\"  ·  \"What's on the menu?\"  ·  or  \"No, thanks\"";
                    case "pet": return "Answer:  \"Cats!\"  or  \"Dogs!\"";
                    case "where": return "Say a place:  \"The bar\"  ·  \"The terrace\"  ·  \"The dance floor\"";
                    case "seconddate": return "She's asking you out!  \"Yes!\"  or  \"No\"";
                    default: return "Answer her:  \"Yes\"  or  \"No\"";
                }
            }

            bool inside = _door == null || _player.position.z > _door.position.z + 0.3f;
            if (!WaiterService.DoorOpen && !inside)
                return Near(_host, 5f) ? "Ask the Host:  \"Do you have a table for two?\"" : "Walk to the Host at the door (hold V near someone to talk)";

            if (_date == null) return "";
            bool withMe = _date.State == NpcState.Following || _date.State == NpcState.HoldingHands;
            if (!withMe && !TableSeating.DateSitting && !Near(_date, 4f)) return "Go back to your date";
            if (!withMe && !TableSeating.DateSitting) return "Bring your date along:  \"Follow me\"  ·  \"Come with me\"";

            if (withMe && !TableSeating.DateSitting)
                return Rotate("Pick a table: walk to one, or  \"Let's go to the window table\"",
                              "\"Let's sit on the terrace\"  ·  \"Let's go to the bar\"  ·  \"Wait here\"");

            // at the table
            if (!WaiterService.Ordered && Near(_waiter, 3f)) return "Order something:  \"Can I order the pasta?\"  ·  \"What's on the menu?\"";
            if (_date.mood >= 4 && _date.State != NpcState.HoldingHands)
                return Rotate("She likes you!  \"Can I hold your hand?\"", "\"Do you want to dance?\"  ·  \"You look beautiful tonight\"");
            if (_date.mood >= 3 && !_danced) return Rotate("\"Do you want to dance?\"", "\"Tell me a joke\"  ·  \"Do you like cats or dogs?\"");
            return Rotate("Charm her:  \"You look beautiful tonight\"  ·  \"Tell me a joke\"",
                          "Get to know her:  \"Do you like cats or dogs?\"  ·  \"What do you think?\"");
        }

        string Rotate(string a, string b)
        {
            if (Time.time > _rotateAt) { _rotate++; _rotateAt = Time.time + 7f; }
            return _rotate % 2 == 0 ? a : b;
        }

        bool Near(NpcAgent n, float r) => n != null && Vector3.Distance(n.transform.position, _player.position) < r;

        void OnGUI()
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, font = GameFont.Font, wordWrap = true };
                _small = new GUIStyle(_style) { fontSize = 15 };
            }
            var hint = Hint();
            if (hint != _shown) { _shown = hint; _changedAt = Time.time; }
            if (string.IsNullOrEmpty(_shown)) return;

            // faint while things are happening, clear after a few seconds of silence
            float quietFor = Time.time - Mathf.Max(PlayerSpeech.LastSaidAt, NpcAgent.AnyoneSpeakingUntil, _changedAt - 3f);
            float target = quietFor > silenceSeconds ? 1f : 0.35f;
            _alpha = Mathf.MoveTowards(_alpha, target, Time.deltaTime * 1.5f);

            float w = Mathf.Min(Screen.width - 40f, 900f), h = 74f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 22f, w, h);
            GUI.color = new Color(0.12f, 0.08f, 0.14f, 0.55f * _alpha);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.75f, 0.85f, _alpha);
            GUI.Label(new Rect(r.x, r.y + 4f, r.width, 20f), "TRY SAYING  (hold V)", _small);
            GUI.color = new Color(1f, 1f, 1f, _alpha);
            GUI.Label(new Rect(r.x + 12f, r.y + 22f, r.width - 24f, r.height - 24f), _shown, _style);
            GUI.color = Color.white;
        }
    }
}
