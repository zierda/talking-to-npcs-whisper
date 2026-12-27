using System;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// The Kenney "sit" animation sits at the character's own foot level, so on a chair the character
    /// sank into the seat. While sitting, this lifts the model so that its hips rest on the nearest
    /// chair or bar stool (measured every frame after the animation), and lowers it back when standing.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class SeatSnap : MonoBehaviour
    {
        public Func<bool> isSitting;
        [Tooltip("Seat height as a fraction of the chair's height (stools use their top).")]
        public float chairSeatFraction = 0.46f;
        [Tooltip("Extra height between the hips and the seat, in metres.")]
        public float clearance = 0.06f;

        Transform _model, _legL, _legR;
        Vector3 _base;
        float _offset, _seat = float.NaN, _seatCheckAt;

        public static SeatSnap AddTo(Transform model, Func<bool> sitting)
        {
            var s = model.gameObject.GetComponent<SeatSnap>();
            if (s == null) s = model.gameObject.AddComponent<SeatSnap>();
            s.isSitting = sitting;
            return s;
        }

        void Start()
        {
            _model = transform;
            _base = _model.localPosition;
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (t.name == "leg-left") _legL = t;
                if (t.name == "leg-right") _legR = t;
            }
        }

        void LateUpdate()
        {
            float target = 0f;
            if (isSitting != null && isSitting() && _legL != null && _legR != null)
            {
                if (Time.time > _seatCheckAt) { _seat = SeatHeight(); _seatCheckAt = Time.time + 1f; }   // look for the chair once a second
                float seat = _seat;
                if (!float.IsNaN(seat))
                {
                    float hips = (_legL.position.y + _legR.position.y) * 0.5f - _offset * _model.parent.lossyScale.y;   // hips without our lift
                    target = (seat + clearance - hips) / Mathf.Max(0.0001f, _model.parent.lossyScale.y);
                }
            }
            _offset = Mathf.Lerp(_offset, target, 12f * Time.deltaTime);
            _model.localPosition = _base + Vector3.up * _offset;
        }

        /// <summary>Top of the seat under us (nearest chair/stool within 0.9 m), or NaN.</summary>
        float SeatHeight()
        {
            Transform best = null; float bestD = 0.9f;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                string n = r.name.ToLowerInvariant();
                if (!(n.Contains("chair") || n.Contains("stool"))) continue;
                var p = r.bounds.center; var me = transform.position;
                float d = new Vector2(p.x - me.x, p.z - me.z).magnitude;
                if (d < bestD) { bestD = d; best = r.transform; }
            }
            if (best == null) return float.NaN;
            var b = best.GetComponent<Renderer>().bounds;
            bool stool = best.name.ToLowerInvariant().Contains("stool");
            return stool ? b.max.y : b.min.y + b.size.y * chairSeatFraction;
        }
    }
}
