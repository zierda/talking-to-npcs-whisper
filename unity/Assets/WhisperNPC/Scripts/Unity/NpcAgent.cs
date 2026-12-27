using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace WhisperNpc
{
    public enum NpcState
    {
        Idle, Listening, Thinking, Talking, Following, Waiting, MovingTo, Interacting,
        Dancing, HoldingHands, Delivering, Returning
    }

    [Serializable]
    public class IntentAction
    {
        public string intent;          // e.g. "OpenDoor"
        public UnityEvent onTriggered; // wire anything here in the Inspector (open door, play sound, ...)
    }

    [Serializable]
    public class NamedLocation
    {
        public string name;            // must match a canonical value of the "place" slot in intents.json
        public Transform target;
    }

    /// <summary>
    /// FR-04: one NPC. A finite-state machine driven by intent events, plus a mood value
    /// that gates some actions (Dance, HoldHand). Works without NavMesh (straight-line walking)
    /// and without animations (dancing = bobbing and spinning) so grey-box capsules are enough.
    /// </summary>
    public class NpcAgent : MonoBehaviour
    {
        [Header("Identity")]
        [Tooltip("Must match the npc names in intents.json / dialogue.json: Host, Date or Waiter")]
        public string npcId = "Date";

        [Header("Speech bubble")]
        public TMP_Text bubble;
        public float bubbleSeconds = 3.5f;
        [Tooltip("Optional little heart shown while holding hands.")]
        public GameObject heart;

        [Header("Mood (0..maxMood)")]
        public int mood = 2;
        public int maxMood = 5;

        [Header("Movement")]
        public Transform player;
        public float moveSpeed = 3f;
        public float followDistance = 2f;
        public float handDistance = 0.9f;
        public List<NamedLocation> locations = new List<NamedLocation>();

        [Header("Dancing")]
        public float danceSeconds = 6f;
        [Tooltip("Name of the location to dance at (walks there first). Empty = dance on the spot.")]
        public string danceLocation = "dance floor";

        [Header("Waiter: delivering orders")]
        public bool deliversOrders;
        public Transform home;
        public List<Transform> tables = new List<Transform>();
        public string deliverLine = "Here you go: {slot}! Enjoy.";

        [Header("Optional")]
        [Tooltip("If set, a trigger with the intent name is fired (e.g. 'Greet', 'Dance').")]
        public Animator animator;
        public List<IntentAction> actions = new List<IntentAction>();

        public NpcState State { get; private set; } = NpcState.Idle;
        public bool IsBusy => State == NpcState.Delivering || State == NpcState.Returning ||
                              State == NpcState.Dancing || State == NpcState.MovingTo;

        NavMeshAgent _agent;
        Transform _moveTarget;
        NpcState _afterArrive = NpcState.Waiting;
        float _bubbleHideAt, _stateUntil, _baseY;
        string _pendingDish;
        Transform _label;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            if (player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) player = p.transform;
            }
            _baseY = transform.position.y;
            _label = transform.Find("Label");
            HideBubble();
            if (heart != null) heart.SetActive(false);
        }

        // ------------------------------------------------------------------ called by the controller / dialogue

        public void ChangeMood(int delta)
        {
            if (delta == 0) return;
            mood = Mathf.Clamp(mood + delta, 0, maxMood);
            Debug.Log($"[WhisperNPC] {npcId} mood {(delta > 0 ? "+" : "")}{delta} → {mood}");
        }

        public void OnListening()
        {
            if (!IsBusy) FacePlayer();
            ShowBubble("(listening...)", 30f);
        }

        public void OnThinking() => ShowBubble("...", 30f);

        public void Say(string text, float seconds = -1f) => ShowBubble(text, seconds > 0 ? seconds : bubbleSeconds);

        /// <summary>React to an intent. reply may be null (silent action, e.g. triggered by a dialogue answer).
        /// refused = the NPC's mood was too low: say the reply but don't do the action.</summary>
        public void HandleIntent(IntentResult r, string reply, bool refused = false)
        {
            if (!string.IsNullOrEmpty(reply)) Say(Fill(reply, r.slotValue));
            if (refused || !r.Accepted) return;

            if (animator != null) animator.SetTrigger(r.intent);
            foreach (var a in actions)
                if (a.intent == r.intent) a.onTriggered?.Invoke();

            switch (r.intent)
            {
                case "Follow":
                    if (heart != null) heart.SetActive(false);
                    SetState(NpcState.Following);
                    break;
                case "Wait":
                    StopMoving();
                    if (heart != null) heart.SetActive(false);
                    SetState(NpcState.Waiting);
                    break;
                case "GoTo":
                    var t = FindLocation(r.slotValue);
                    if (t != null) { _moveTarget = t; _afterArrive = NpcState.Waiting; SetState(NpcState.MovingTo); }
                    break;
                case "Dance":
                    StartDance();
                    break;
                case "HoldHand":
                    StopMoving();
                    if (heart != null) heart.SetActive(true);
                    SetState(NpcState.HoldingHands);
                    break;
                case "Trade":
                    if (deliversOrders && !string.IsNullOrEmpty(r.slotValue)) StartDelivery(r.slotValue);
                    break;
                case "Goodbye":
                    StopMoving();
                    if (heart != null) heart.SetActive(false);
                    SetState(NpcState.Idle);
                    break;
            }
        }

        public static string Fill(string text, string slot) =>
            string.IsNullOrEmpty(slot) ? text : text.Replace("{slot}", slot);

        // ------------------------------------------------------------------ FSM update

        void Update()
        {
            if (bubble != null && bubble.gameObject.activeSelf && Time.time > _bubbleHideAt) HideBubble();

            switch (State)
            {
                case NpcState.Following:
                    if (player != null) MoveTowards(player.position, followDistance);
                    break;

                case NpcState.HoldingHands:
                    if (player != null) MoveTowards(player.position + player.right * handDistance, 0.15f);
                    break;

                case NpcState.MovingTo:
                    if (_moveTarget == null || MoveTowards(_moveTarget.position, 0.5f))
                    {
                        if (_afterArrive == NpcState.Dancing) BeginDancing();
                        else SetState(_afterArrive);
                    }
                    break;

                case NpcState.Dancing:
                    float t = Time.time * 6f;
                    var p = transform.position;
                    transform.position = new Vector3(p.x, _baseY + Mathf.Abs(Mathf.Sin(t)) * 0.35f, p.z);
                    transform.Rotate(0f, 240f * Time.deltaTime, 0f);
                    if (Time.time > _stateUntil)
                    {
                        transform.position = new Vector3(p.x, _baseY, p.z);
                        FacePlayer();
                        SetState(NpcState.Waiting);
                    }
                    break;

                case NpcState.Delivering:
                    if (player == null || MoveTowards(player.position, 1.6f))
                    {
                        PlaceDish(_pendingDish);
                        Say(Fill(deliverLine, _pendingDish));
                        SetState(NpcState.Returning);
                    }
                    break;

                case NpcState.Returning:
                    if (home == null || MoveTowards(home.position, 0.3f)) SetState(NpcState.Idle);
                    break;
            }

            // keep bubble (and heart) facing the camera
            if (Camera.main != null)
            {
                var rot = Camera.main.transform.rotation;
                if (bubble != null) bubble.transform.rotation = rot;
                if (heart != null) heart.transform.rotation = rot;
                if (_label != null) _label.rotation = rot;
            }
        }

        // ------------------------------------------------------------------ behaviours

        void StartDance()
        {
            StopMoving();
            var floor = FindLocation(danceLocation, warn: false);
            if (floor != null && Vector3.Distance(Flat(transform.position), Flat(floor.position)) > 1.5f)
            {
                _moveTarget = floor;
                _afterArrive = NpcState.Dancing;
                SetState(NpcState.MovingTo);
            }
            else BeginDancing();
        }

        void BeginDancing()
        {
            _baseY = transform.position.y;
            _stateUntil = Time.time + danceSeconds;
            SetState(NpcState.Dancing);
        }

        void StartDelivery(string dish)
        {
            _pendingDish = dish;
            SetState(NpcState.Delivering);
        }

        void PlaceDish(string dish)
        {
            // put a small "plate" on the table closest to the player (or in front of the player)
            Vector3 pos;
            Transform table = null;
            float best = float.MaxValue;
            var reference = player != null ? player.position : transform.position;
            foreach (var t in tables)
            {
                if (t == null) continue;
                float d = Vector3.Distance(Flat(t.position), Flat(reference));
                if (d < best) { best = d; table = t; }
            }
            if (table != null)   // always on a table or the bar (never on the floor): the side closest to the player
            {
                var r = table.GetComponent<Renderer>();
                float top = r != null ? r.bounds.max.y : table.position.y + 0.5f;
                var col = table.GetComponent<Collider>();
                var cp = col != null ? col.ClosestPoint(reference) : table.position;
                var inward = Flat(table.position) - Flat(cp);
                cp += Vector3.ClampMagnitude(inward, 0.35f);                         // a little in from the edge
                var jitter = new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), 0f, UnityEngine.Random.Range(-0.15f, 0.15f));
                pos = new Vector3(cp.x, top + 0.04f, cp.z) + jitter;
            }
            else
            {
                pos = reference + (player != null ? player.forward : Vector3.forward) * 1f;
                pos.y = 0.05f;
            }

            var models = GetComponent<DishModels>();
            if (models != null && models.Spawn(dish, pos) != null) return;   // real food model (Kenney Food Kit)

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Dish_" + dish;
            plate.transform.position = pos;
            plate.transform.localScale = new Vector3(0.45f, 0.03f, 0.45f);
            Destroy(plate.GetComponent<Collider>());
            var rend = plate.GetComponent<Renderer>();
            if (rend != null)
            {
                int h = Mathf.Abs(dish.GetHashCode());
                rend.material.color = Color.HSVToRGB((h % 360) / 360f, 0.6f, 0.95f);
            }

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(plate.transform, false);
            labelGo.transform.localScale = new Vector3(1f / 0.45f, 1f / 0.03f, 1f / 0.45f);
            labelGo.transform.position = pos + Vector3.up * 0.35f;
            var label = labelGo.AddComponent<TextMeshPro>();
            label.text = dish;
            label.fontSize = 2f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(3f, 1f);
            if (Camera.main != null) labelGo.transform.rotation = Camera.main.transform.rotation;
        }

        /// <summary>Returns true when within stopDistance of the target.</summary>
        static Transform _door;
        static float _doorHalfWidth = 1.1f;

        /// <summary>Walls have no pathfinding: if the target is on the other side of the front wall,
        /// walk to the doorway first (in front of it, then through it).</summary>
        Vector3 Route(Vector3 target, ref float stopDistance)
        {
            if (_door == null) { var d = GameObject.Find("Door"); if (d == null) return target; _door = d.transform; }
            var dp = _door.position;
            float meSide = transform.position.z - dp.z, targetSide = target.z - dp.z;
            bool crossing = Mathf.Sign(meSide) != Mathf.Sign(targetSide) && Mathf.Abs(targetSide) > 0.2f;
            if (!crossing) return target;
            bool inDoorway = Mathf.Abs(transform.position.x - dp.x) < _doorHalfWidth * 0.6f;
            stopDistance = 0.15f;
            // first line up with the doorway on our side, then walk straight through it
            if (!inDoorway) return new Vector3(dp.x, target.y, dp.z + Mathf.Sign(meSide) * 0.8f);
            return new Vector3(dp.x, target.y, dp.z - Mathf.Sign(meSide) * 0.8f);
        }

        bool MoveTowards(Vector3 target, float stopDistance)
        {
            var finalTarget = target;
            target = Route(target, ref stopDistance);
            bool detour = target != finalTarget;
            float dist = Vector3.Distance(Flat(transform.position), Flat(target));
            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.stoppingDistance = stopDistance;
                _agent.SetDestination(target);
                return dist <= stopDistance + 0.1f;
            }
            if (dist <= stopDistance) return !detour;   // reaching a doorway point is not arriving
            var to = Flat(target) - Flat(transform.position);
            transform.position += to.normalized * Mathf.Min(moveSpeed * Time.deltaTime, dist);
            transform.rotation = Quaternion.LookRotation(to.normalized);
            return false;
        }

        void StopMoving()
        {
            _moveTarget = null;
            if (_agent != null && _agent.isOnNavMesh) _agent.ResetPath();
        }

        Transform FindLocation(string name, bool warn = true)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var l in locations)
                if (string.Equals(l.name, name, StringComparison.OrdinalIgnoreCase)) return l.target;
            if (warn) Debug.LogWarning($"[WhisperNPC] {npcId}: no Transform assigned for location '{name}'");
            return null;
        }

        public void FacePlayer()
        {
            if (player == null) return;
            var to = Flat(player.position) - Flat(transform.position);
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void SetState(NpcState s)
        {
            if (s == State) return;
            if (State == NpcState.Dancing) // dance interrupted or finished: back on the ground
            {
                var p = transform.position;
                transform.position = new Vector3(p.x, _baseY, p.z);
            }
            Debug.Log($"[WhisperNPC] {npcId}: {State} → {s}");
            State = s;
        }

        /// <summary>Time until which some NPC is still "talking" (reading time of its last line).
        /// Used so that NPCs don't start talking over each other.</summary>
        public static float AnyoneSpeakingUntil;
        public static bool SomeoneIsSpeaking => Time.time < AnyoneSpeakingUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AnyoneSpeakingUntil = 0f;

        void ShowBubble(string text, float seconds)
        {
            if (text != "..." && text != "(listening...)")
                AnyoneSpeakingUntil = Mathf.Max(AnyoneSpeakingUntil, Time.time + Mathf.Clamp(text.Length * 0.06f, 1.5f, 4.5f));
            if (bubble == null) { Debug.Log($"[{npcId}] {text}"); return; }
            bubble.text = text;
            bubble.gameObject.SetActive(true);
            _bubbleHideAt = Time.time + seconds;
        }

        void HideBubble()
        {
            if (bubble != null) bubble.gameObject.SetActive(false);
        }
    }
}
