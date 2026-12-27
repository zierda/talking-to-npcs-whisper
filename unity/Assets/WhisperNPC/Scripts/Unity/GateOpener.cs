using UnityEngine;

namespace WhisperNpc
{
    /// <summary>Placeholder gate: slides down into the ground when opened. Swap for a real animation later.</summary>
    public class GateOpener : MonoBehaviour
    {
        public float openDepth = 3f;
        public float speed = 2f;
        bool _open;
        Vector3 _closedPos;

        void Awake() => _closedPos = transform.position;

        public void Open() => _open = true;
        public void Close() => _open = false;

        void Update()
        {
            var target = _open ? _closedPos + Vector3.down * openDepth : _closedPos;
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        }
    }
}
