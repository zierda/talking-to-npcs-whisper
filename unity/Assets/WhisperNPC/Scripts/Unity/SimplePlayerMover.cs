using UnityEngine;

namespace WhisperNpc
{
    /// <summary>Bare-minimum WASD / arrow-key movement + a follow camera, just for testing.</summary>
    public class SimplePlayerMover : MonoBehaviour
    {
        public float speed = 4f;
        public float turnSpeed = 120f;
        public Vector3 cameraOffset = new Vector3(0f, 4f, -6f);

        Camera _cam;

        void Start() => _cam = Camera.main;

        void Update()
        {
            float v = 0f, h = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            }
#else
            v = Input.GetAxisRaw("Vertical");
            h = Input.GetAxisRaw("Horizontal");
#endif
            transform.Rotate(0f, h * turnSpeed * Time.deltaTime, 0f);
            transform.position += transform.forward * (v * speed * Time.deltaTime);
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            _cam.transform.position = transform.TransformPoint(cameraOffset);
            _cam.transform.LookAt(transform.position + Vector3.up * 1.2f);
        }
    }
}
