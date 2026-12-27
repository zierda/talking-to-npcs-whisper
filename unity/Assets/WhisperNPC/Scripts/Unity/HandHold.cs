using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Makes "holding hands" visible: while the Date is in the HoldingHands state she walks right next to the
    /// player, faces the same way, and the two arms closest to each other reach out and meet.
    /// Purely visual: it only bends two arm bones after the Animator has posed them (LateUpdate), so it can't
    /// change any game logic. Created automatically when the scene loads.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class HandHold : MonoBehaviour
    {
        public float sideDistance = 0.7f;   // distance between the two characters while holding hands
        public float reach = 0.65f;         // how far the arm swings out sideways (0 = hanging, 1 = horizontal)

        NpcAgent _date;
        Transform _player, _dateModel, _playerModel;
        Arm _dateArm, _playerArm;
        float _w;

        class Arm { public Transform bone; public Vector3 localDown; public bool ready; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { new GameObject("HandHold").AddComponent<HandHold>(); }

        void Start()
        {
            foreach (var a in FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (a.npcId == "Date") _date = a;
            var p = GameObject.FindGameObjectWithTag("Player");
            if (_date == null || p == null) { enabled = false; return; }
            _player = p.transform;
            _date.handDistance = sideDistance;
            _dateModel = _date.transform.Find("Model");
            _playerModel = _player.Find("Model");
        }

        void LateUpdate()
        {
            if (_date == null) return;
            bool holding = _date.State == NpcState.HoldingHands;
            float gap = Vector3.Distance(Flat(_date.transform.position), Flat(_player.position));
            bool close = holding && gap < sideDistance + 0.35f;   // reach out only once she is beside the player
            _w = Mathf.MoveTowards(_w, close ? 1f : 0f, Time.deltaTime * 4f);
            if (_w <= 0f) { _dateArm = _playerArm = null; return; }
            if (_dateArm == null) { _dateArm = Closest(_date.transform, _player); _playerArm = Closest(_player, _date.transform); }

            // walk side by side: turn her the same way as the player
            var dModel = _dateModel != null ? _dateModel : _date.transform;
            var pModel = _playerModel != null ? _playerModel : _player;
            if (close)
            {
                var fd = Flat(dModel.forward); var fp = Flat(pModel.forward);
                if (fd.sqrMagnitude > 0.01f && fp.sqrMagnitude > 0.01f)
                {
                    var turn = Quaternion.FromToRotation(fd.normalized, fp.normalized);
                    _date.transform.rotation = Quaternion.Slerp(_date.transform.rotation, turn * _date.transform.rotation, Time.deltaTime * 6f);
                }
            }

            Reach(_dateArm, _player.position);
            Reach(_playerArm, _date.transform.position);
        }

        void Reach(Arm arm, Vector3 other)
        {
            if (arm == null || arm.bone == null) return;
            if (!arm.ready)   // the arm's "pointing down" axis, read from the idle pose
            {
                Vector3 best = Vector3.down; float bestDot = -2f;
                foreach (var ax in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    float d = Vector3.Dot(arm.bone.TransformDirection(ax), Vector3.down);
                    if (d > bestDot) { bestDot = d; best = ax; }
                }
                arm.localDown = best; arm.ready = true;
            }
            var side = Flat(other - arm.bone.position);
            if (side.sqrMagnitude < 0.0001f) return;
            var want = (Vector3.down * (1f - reach) + side.normalized * reach).normalized;
            var cur = arm.bone.TransformDirection(arm.localDown);
            var rot = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), _w);
            arm.bone.rotation = rot * arm.bone.rotation;
        }

        static Arm Closest(Transform who, Transform other)
        {
            Transform best = null; float bestD = float.MaxValue;
            foreach (var t in who.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (!(n.Contains("arm-left") || n.Contains("arm-right") || n.Contains("arm_left") || n.Contains("arm_right"))) continue;
                float d = Vector3.Distance(t.position, other.position);
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) { Debug.LogWarning("[WhisperNPC] HandHold: no arm bone found on " + who.name); return null; }
            return new Arm { bone = best };
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
