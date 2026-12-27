using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Drives a character model's Animator from what the character is doing:
    /// walking speed (measured from movement), sitting at a table, dancing.
    /// Added by Tools → Whisper NPC → 4. Apply Characters.
    /// </summary>
    public class CharacterAnimDriver : MonoBehaviour
    {
        public Animator animator;
        public Transform model;

        NpcAgent _npc;
        Vector3 _last;
        float _speed;
        static readonly int SpeedId = Animator.StringToHash("Speed"), SitId = Animator.StringToHash("Sit"),
                            DanceId = Animator.StringToHash("Dance");

        void Start()
        {
            _npc = GetComponent<NpcAgent>();
            _last = transform.position;
            if (model != null) SeatSnap.AddTo(model, () => _npc != null && _npc.npcId == "Date" && TableSeating.DateSitting);
        }

        void LateUpdate()
        {
            if (animator == null) return;
            var d = transform.position - _last; d.y = 0f;
            _last = transform.position;
            float v = Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f;
            _speed = Mathf.Lerp(_speed, v, 0.25f);

            bool dancing = _npc != null && _npc.State == NpcState.Dancing;
            bool sitting = _npc != null && _npc.npcId == "Date" && TableSeating.DateSitting;
            animator.SetFloat(SpeedId, dancing || sitting ? 0f : _speed);
            animator.SetBool(SitId, sitting);
            animator.SetBool(DanceId, dancing);
        }

        public void Trigger(string name) { if (animator != null) animator.SetTrigger(name); }
    }
}
