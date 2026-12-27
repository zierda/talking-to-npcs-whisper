using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// When the player stops at a table while the Date is following (or holding hands), the Date
    /// walks to the opposite side of the table and faces the player. When the player walks away
    /// from the table, the Date follows again (or takes the player's hand again).
    /// </summary>
    public class TableSeating : MonoBehaviour
    {
        public float sitRange = 2.0f;     // player this close to a table centre = "at the table"
        public float leaveRange = 3.2f;   // player this far from it = "left the table"
        public float seatOffset = 1.25f;  // how far behind the table centre the Date stands

        /// <summary>True while the Date sits on a chair at a table (drives the sit animation).</summary>
        public static bool DateSitting;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => DateSitting = false;

        Transform _chair;
        NpcAgent _date;
        DialogueDirector _director;
        Transform _player, _seat, _table;
        Transform[] _tables;
        float _nearSince = -1f;
        bool _seated;
        NpcState _before, _prev;
        bool _wasWithMe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == "Date") { new GameObject("TableSeating").AddComponent<TableSeating>(); return; }
        }

        void Start()
        {
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == "Date") _date = n;
            _director = FindFirstObjectByType<DialogueDirector>();
            _player = _date.player;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var go in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (go.name.StartsWith("Table_")) list.Add(go);
            _tables = list.ToArray();
            _seat = new GameObject("DateSeat").transform;
            if (!_date.locations.Exists(l => l.name == "date seat"))
                _date.locations.Add(new NamedLocation { name = "date seat", target = _seat });
        }

        void Update()
        {
            if (_date == null || _player == null) return;

            // sent to a table by voice ("Let's sit on the terrace"): sit on the chair nearest to where she stopped
            var state = _date.State;
            if (!_seated && _prev == NpcState.MovingTo && state == NpcState.Waiting)
            {
                var tt = NearestTableTo(_date.transform.position, out float dd);
                if (tt != null && dd < 2.0f) { _prev = state; Sit(tt, fromDate: true); return; }
            }
            _prev = state;

            if (!_seated)
            {
                bool withMe = _date.State == NpcState.Following || _date.State == NpcState.HoldingHands;
                var t = NearestTable(out float d);
                if (withMe && t != null && d < sitRange)
                {
                    if (_nearSince < 0f) _nearSince = Time.time;
                    if (Time.time - _nearSince > 0.8f) Sit(t);
                }
                else _nearSince = -1f;
                return;
            }

            // told to do something else (follow, dance, go somewhere): stand up
            if (_date.State != NpcState.Waiting && _date.State != NpcState.MovingTo) { _seated = false; DateSitting = false; _nearSince = -1f; return; }

            // seated: face the player; if the player walks away, come along again
            DateSitting = _chair != null && _date.State == NpcState.Waiting;
            if (DateSitting)
            {
                // walking stops ~0.5 m early: slide the last bit onto the seat and face the table
                var target = new Vector3(_seat.position.x, _date.transform.position.y, _seat.position.z);
                _date.transform.position = Vector3.MoveTowards(_date.transform.position, target, 2f * Time.deltaTime);
                var look = _table.position - _date.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    _date.transform.rotation = Quaternion.Slerp(_date.transform.rotation, Quaternion.LookRotation(look), 8f * Time.deltaTime);
            }
            if (!DateSitting && _date.State == NpcState.Waiting && Time.frameCount % 10 == 0) _date.FacePlayer();
            var dp = _player.position - _table.position; dp.y = 0f;
            if (dp.magnitude > leaveRange && _wasWithMe)
            {
                _seated = false;
                _nearSince = -1f;
                DateSitting = false;
                if (_date.State == NpcState.Waiting || _date.State == NpcState.MovingTo)
                {
                    _director?.RunAction(_before == NpcState.HoldingHands ? "Date:HoldHand" : "Date:Follow");
                    _date.Say("Oh, are we going? Wait for me!", 2f);
                }
            }
        }

        void Sit(Transform table, bool fromDate = false)
        {
            _seated = true;
            _table = table;
            _before = _date.State;
            _wasWithMe = !fromDate && (_before == NpcState.Following || _before == NpcState.HoldingHands);
            var away = table.position - _player.position; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
            _seat.position = new Vector3(table.position.x, _date.transform.position.y, table.position.z) + away.normalized * seatOffset;
            // if there is a chair on the far side of the table, sit on it
            _chair = null; float bestScore = float.MinValue;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name.IndexOf("chair", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var tc = t.position - table.position; tc.y = 0f;
                if (tc.magnitude > 1.8f) continue;
                float score = fromDate
                    ? 10f - Vector3.Distance(t.position, _date.transform.position)                        // the chair next to her
                    : Vector3.Dot(tc.normalized, away.normalized) - tc.magnitude * 0.1f;                 // far side of the table, close to it
                if (score > bestScore && score > 0.3f) { bestScore = score; _chair = t; }
            }
            if (_chair != null)
            {
                var c = ChairCenter(_chair);   // the model's pivot is at a corner, use the middle of the seat
                _seat.position = new Vector3(c.x, _date.transform.position.y, c.z);
            }
            _director?.RunAction("Date:GoTo:date seat");
            if (!fromDate) _date.Say("Oh, this table is nice. I'll sit here.", 2.5f);
        }

        static Vector3 ChairCenter(Transform chair)
        {
            var rs = chair.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return chair.position;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }

        Transform NearestTableTo(Vector3 p, out float dist)
        {
            dist = float.MaxValue; Transform best = null;
            foreach (var t in _tables)
            {
                var d = t.position - p; d.y = 0f;
                if (d.magnitude < dist) { dist = d.magnitude; best = t; }
            }
            return best;
        }

        Transform NearestTable(out float dist)
        {
            dist = float.MaxValue; Transform best = null;
            foreach (var t in _tables)
            {
                var d = t.position - _player.position; d.y = 0f;
                if (d.magnitude < dist) { dist = d.magnitude; best = t; }
            }
            return best;
        }
    }
}
