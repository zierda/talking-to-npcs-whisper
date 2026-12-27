using System.Collections.Generic;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Keeps characters from walking into each other: after everyone has moved, overlapping
    /// player/NPC capsules are pushed apart sideways. The player is also pushed out of furniture
    /// and walls. (NPCs ignore furniture on purpose: they walk in straight lines and could get
    /// stuck behind a table.) The Date holding the player's hand is allowed to stay close.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PersonalSpace : MonoBehaviour
    {
        readonly List<NpcAgent> _npcs = new List<NpcAgent>();
        Transform _player;
        Collider _playerCol;
        readonly Collider[] _hits = new Collider[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<NpcAgent>() != null && FindFirstObjectByType<SimplePlayerMover>() != null)
                new GameObject("PersonalSpace").AddComponent<PersonalSpace>();
        }

        void Start()
        {
            _npcs.AddRange(FindObjectsByType<NpcAgent>(FindObjectsSortMode.None));
            var p = FindFirstObjectByType<SimplePlayerMover>();
            _player = p.transform;
            _playerCol = p.GetComponent<Collider>();
        }

        void LateUpdate()
        {
            // 1) characters vs characters
            for (int i = 0; i < _npcs.Count; i++)
            {
                var a = _npcs[i];
                if (_player != null && !(a.npcId == "Date" && a.State == NpcState.HoldingHands))
                    Separate(_player, a.transform, 1f, 0f);          // the player stands still, the NPC steps aside
                for (int j = i + 1; j < _npcs.Count; j++)
                    Separate(a.transform, _npcs[j].transform, 0.5f, 0.5f);
            }
            // 2) player vs furniture / walls
            if (_playerCol != null) PushOut(_player, _playerCol);
        }

        static void Separate(Transform a, Transform b, float moveB, float moveA, float minDist = 1.0f)
        {
            var d = b.position - a.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist >= minDist) return;
            var dir = dist > 1e-3f ? d / dist : Vector3.right;
            float push = minDist - dist;
            b.position += dir * push * moveB;
            a.position -= dir * push * moveA;
        }

        void PushOut(Transform t, Collider col)
        {
            var b = col.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, _hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = _hits[i];
                if (other == col || other.transform.IsChildOf(t)) continue;
                if (other.GetComponentInParent<NpcAgent>() != null) continue;     // handled above
                if (other.bounds.max.y < b.min.y + 0.3f) continue;                // floors, rugs, open (sunk) door: walk over them
                if (Physics.ComputePenetration(col, t.position, t.rotation, other, other.transform.position, other.transform.rotation,
                                               out var dir, out var dist))
                {
                    dir.y = 0f;                                                   // ignore the floor
                    if (dir.sqrMagnitude > 1e-4f) t.position += dir.normalized * dist;
                }
            }
        }
    }
}
