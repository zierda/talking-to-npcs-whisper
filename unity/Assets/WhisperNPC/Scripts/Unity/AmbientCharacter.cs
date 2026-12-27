using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Background people with no dialogue: dancers, guests sitting at the bar, and a second waiter
    /// who walks between the kitchen and the tables but never comes to the player.
    /// Not NpcAgents, so the voice system ignores them. Placed by Tools → Whisper NPC → 5. Dress Restaurant.
    /// </summary>
    public class AmbientCharacter : MonoBehaviour
    {
        public enum Mode { Sit, Dance, Walk }
        public Mode mode;
        public Animator animator;
        public Transform model;
        [Header("Walk")]
        public Vector3[] waypoints;
        public float speed = 1.8f;
        public float pause = 2.5f;

        int _wp;
        float _waitUntil, _phase;
        Vector3 _modelBase;
        static readonly int SpeedId = Animator.StringToHash("Speed"), SitId = Animator.StringToHash("Sit"), DanceId = Animator.StringToHash("Dance");

        void Start()
        {
            _phase = Random.value * 10f;
            if (model != null) _modelBase = model.localPosition;
            if (model != null && mode == Mode.Sit) SeatSnap.AddTo(model, () => true);
            if (animator != null)
            {
                animator.SetBool(SitId, mode == Mode.Sit);
                animator.SetBool(DanceId, mode == Mode.Dance);
                animator.speed = Random.Range(0.9f, 1.1f);   // so the dancers are not perfectly in sync
            }
        }

        void Update()
        {
            switch (mode)
            {
                case Mode.Dance:
                    // chibi dance: bob up and down and sway / turn a little
                    float t = Time.time * 2.2f + _phase;
                    if (model != null) model.localPosition = _modelBase + Vector3.up * (Mathf.Abs(Mathf.Sin(t)) * 0.12f / Mathf.Max(0.01f, transform.lossyScale.y));
                    transform.Rotate(0f, Mathf.Sin(t * 0.5f) * 60f * Time.deltaTime, 0f);
                    break;

                case Mode.Walk:
                    Walk();
                    break;
            }
        }

        static Transform _player;
        static NpcAgent[] _npcs;
        static float _scanAt;
        static System.Collections.Generic.IEnumerable<Transform> Obstacles()
        {
            if (Time.time > _scanAt || _npcs == null)
            {
                _npcs = FindObjectsByType<NpcAgent>(FindObjectsSortMode.None);
                var p = FindFirstObjectByType<SimplePlayerMover>(); _player = p != null ? p.transform : null;
                _scanAt = Time.time + 2f;
            }
            if (_player != null) yield return _player;
            foreach (var n in _npcs) if (n != null) yield return n.transform;
        }

        void Walk()
        {
            if (waypoints == null || waypoints.Length == 0) return;
            float v = 0f;
            if (Time.time >= _waitUntil)
            {
                var target = waypoints[_wp];
                target.y = transform.position.y;
                var to = target - transform.position;
                bool taken = _player != null && Vector3.Distance(new Vector3(_player.position.x, target.y, _player.position.z), target) < 0.8f;   // someone stands on the stop: skip it
                if (to.magnitude < 0.15f || (taken && to.magnitude < 1.5f)) { _wp = (_wp + 1) % waypoints.Length; _waitUntil = Time.time + pause; }
                else
                {
                    // walk around the player and NPCs instead of through them
                    var dir = to.normalized;
                    var steer = Vector3.zero;
                    foreach (var o in Obstacles())
                    {
                        var d = o.position - transform.position; d.y = 0f;
                        float dist = d.magnitude;
                        if (dist > 1.8f || dist < 0.01f || Vector3.Dot(d, dir) < -0.2f) continue;   // only what is near and ahead
                        var side = Vector3.Cross(Vector3.up, dir);                                  // pass on the side away from it
                        float s2 = Vector3.Dot(d, side) > 0f ? -1f : 1f;
                        steer += side * s2 * (1.8f - dist) * 1.6f - d / dist * Mathf.Max(0f, 0.9f - dist) * 2f;
                    }
                    var move = (dir + steer).normalized;
                    var stepLen = Mathf.Min(speed * Time.deltaTime, to.magnitude);
                    transform.position += new Vector3(move.x, 0f, move.z) * stepLen;
                    v = speed;
                    to = move;   // face where we actually walk
                    var look = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, 8f * Time.deltaTime);
                }
            }
            if (animator != null) animator.SetFloat(SpeedId, v);
        }
    }
}
