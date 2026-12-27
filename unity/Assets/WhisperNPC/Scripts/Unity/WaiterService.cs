using System.Collections;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Table service: when the Host opens the door, the Waiter greets the player, walks to the
    /// centre table and asks for the order (dialogue question "order"). If the player doesn't
    /// answer, the Waiter says it will come back, walks home and returns a bit later
    /// (not while the Date is dancing). Stops as soon as something has been ordered.
    /// Creates itself in scenes with a Host and a Waiter.
    /// </summary>
    public class WaiterService : MonoBehaviour
    {
        public float comeBackAfterSec = 25f;
        public float atPlaceRange = 1.6f;   // player this close to a table or the bar = "sitting there"
        public int maxVisits = 4;
        public float askRange = 5f;
        public float walkSpeed = 2.2f;   // calm walking pace (the default NPC speed looked hurried)

        NpcAgent _waiter, _host, _date;
        DialogueDirector _director;
        Transform _player, _tableSpot;
        bool _doorOpened, _ordered;
        /// <summary>For the hint bar.</summary>
        public static bool DoorOpen, Ordered;
        readonly System.Collections.Generic.List<Collider> _places = new System.Collections.Generic.List<Collider>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            NpcAgent w = null, h = null;
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
            {
                if (n.npcId == "Waiter") w = n;
                if (n.npcId == "Host") h = n;
            }
            if (w != null && h != null) new GameObject("WaiterService").AddComponent<WaiterService>();
        }

        IEnumerator Start()
        {
            foreach (var n in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
            {
                if (n.npcId == "Waiter") _waiter = n;
                if (n.npcId == "Host") _host = n;
                if (n.npcId == "Date") _date = n;
            }
            _director = FindFirstObjectByType<DialogueDirector>();
            _player = _waiter.player;
            _waiter.moveSpeed = walkSpeed;

            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("Table_") || t.name == "Bar")
                {
                    var c = t.GetComponent<Collider>(); if (c == null) continue;
                    _places.Add(c);
                    if (!_waiter.tables.Contains(t)) _waiter.tables.Add(t);   // the extra tables get food too
                }

            var bar = GameObject.Find("Bar");
            if (bar != null && !_waiter.tables.Contains(bar.transform)) _waiter.tables.Add(bar.transform);   // dishes can go on the bar too

            DoorOpen = Ordered = false;
            Hook(_host, "OpenDoor", () => _doorOpened = DoorOpen = true);
            Hook(_waiter, "Trade", () => _ordered = Ordered = true);

            // a spot next to the centre table for the waiter, plus its home, as named locations
            var table = GameObject.Find("Table_Center");
            var spot = new GameObject("WaiterTableSpot").transform;
            spot.position = (table != null ? table.transform.position : new Vector3(0f, 0f, 9f)) + new Vector3(-1.4f, 0.6f, -0.6f);
            _tableSpot = spot;
            AddLocation(_waiter, "service table", spot);
            if (_waiter.home != null) AddLocation(_waiter, "waiter home", _waiter.home);

            yield return new WaitUntil(() => _doorOpened);
            yield return new WaitForSeconds(1.2f);
            if (_ordered) yield break;

            if (PlayerPlace() == null)   // lead the way only if the player hasn't already picked a spot
            {
                yield return Quiet();
                _waiter.Say("Good evening. I'm your waiter. Follow me, your table is this way.", 4f);
                yield return new WaitForSeconds(1f);
                yield return WalkTo("service table", () => PlayerPlace() != null);   // stop if the player sits somewhere else
            }

            for (int visit = 0; visit < maxVisits && !_ordered; visit++)
            {
                // only serve the player at a table or at the bar
                Collider place = null;
                float since = -1f;
                while (true)
                {
                    if (_ordered) yield break;
                    var p = PlayerPlace();
                    if (p != null && p == place) { if (Time.time - since > 1f) break; }
                    else { place = p; since = Time.time; }
                    yield return null;
                }

                // walk to the player's side (not if already standing there)
                _tableSpot.position = ServiceSpot(place);
                if (Vector3.Distance(Flat(_waiter.transform.position), Flat(_tableSpot.position)) > 0.8f)
                    yield return WalkTo("service table", () => { var p2 = PlayerPlace(); if (p2 != null) _tableSpot.position = ServiceSpot(p2); return false; });
                if (_ordered) break;

                yield return Quiet();
                yield return new WaitUntil(() => _director == null || _director.Pending == null);
                if (PlayerPlace() == null) { visit--; continue; }   // player left meanwhile: wait for the next stop
                _waiter.FacePlayer();
                if (visit > 0) { _waiter.Say("Okay, I'm back. Ready now?", 2.5f); yield return new WaitForSeconds(2f); }
                if (_director == null || !_director.AskById(_waiter, "order")) break;
                yield return new WaitUntil(() => _director.Pending == null || _director.PendingNpc != _waiter);
                yield return new WaitForSeconds(0.5f);
                if (_ordered) break;

                // ignored: "I'll come back in a little while then." → go home, come back later
                yield return new WaitForSeconds(1.5f);
                yield return WalkTo("waiter home");
                yield return new WaitForSeconds(comeBackAfterSec);
                yield return new WaitUntil(() => _date == null || _date.State != NpcState.Dancing);
                yield return new WaitUntil(() => !_waiter.IsBusy);
            }
        }

        /// <summary>The table or bar the player is standing at, or null.</summary>
        Collider PlayerPlace()
        {
            Collider best = null; float bestD = atPlaceRange;
            foreach (var c in _places)
            {
                if (c == null) continue;
                var cp = c.ClosestPoint(_player.position);
                float d = Vector3.Distance(Flat(cp), Flat(_player.position));
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>A spot beside the player, on the open side (away from the furniture).</summary>
        Vector3 ServiceSpot(Collider place)
        {
            var cp = place.ClosestPoint(_player.position);
            var outward = Flat(_player.position) - Flat(cp);
            if (outward.sqrMagnitude < 1e-4f) outward = -_player.forward;
            outward.Normalize();
            var side = Vector3.Cross(Vector3.up, outward);
            var spot = _player.position + side * 1.1f + outward * 0.4f;
            spot.y = _waiter.transform.position.y;
            return spot;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Wait until nobody is talking, plus a short pause.</summary>
        static IEnumerator Quiet()
        {
            yield return new WaitUntil(() => !NpcAgent.SomeoneIsSpeaking);
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator WalkTo(string location, System.Func<bool> abort = null)
        {
            _director?.RunAction("Waiter:GoTo:" + location);
            float t0 = Time.time;
            yield return null;
            while (_waiter.State == NpcState.MovingTo && Time.time - t0 < 20f)
            {
                if (abort != null && abort()) yield break;
                yield return null;
            }
        }

        static void AddLocation(NpcAgent npc, string name, Transform target)
        {
            if (!npc.locations.Exists(l => l.name == name)) npc.locations.Add(new NamedLocation { name = name, target = target });
        }

        static void Hook(NpcAgent npc, string intent, UnityEngine.Events.UnityAction call)
        {
            if (npc == null) return;
            var a = npc.actions.Find(x => x.intent == intent);
            if (a == null) { a = new IntentAction { intent = intent, onTriggered = new UnityEngine.Events.UnityEvent() }; npc.actions.Add(a); }
            if (a.onTriggered == null) a.onTriggered = new UnityEngine.Events.UnityEvent();
            a.onTriggered.AddListener(call);
        }
    }
}
