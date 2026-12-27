using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>Shows what the player said (Whisper's transcript) in a light-blue bubble above the player.</summary>
    public class PlayerSpeech : MonoBehaviour
    {
        public float seconds = 3f;
        public float height = 1.65f;   // above the head (world metres from the feet)
        static PlayerSpeech _instance;
        TextMeshPro _text;
        float _hideAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            _instance = null;
            var player = FindFirstObjectByType<SimplePlayerMover>();
            if (player == null || FindFirstObjectByType<NpcAgent>() == null) return;
            _instance = player.gameObject.AddComponent<PlayerSpeech>();
        }

        /// <summary>When the player last said something (used by the hint bar).</summary>
        public static float LastSaidAt;

        public static void Show(string text)
        {
            LastSaidAt = Time.time;
            if (_instance == null || string.IsNullOrWhiteSpace(text)) return;
            _instance._text.text = text.Trim();
            _instance._text.gameObject.SetActive(true);
            _instance._hideAt = Time.time + _instance.seconds;
        }

        void Awake()
        {
            var go = new GameObject("PlayerBubble");
            go.transform.SetParent(transform, false);
            var s = transform.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            go.transform.position = new Vector3(transform.position.x, 0.05f + height, transform.position.z);
            _text = go.AddComponent<TextMeshPro>();
            GameFont.Apply(_text);
            _text.fontSize = 3f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.color = Color.black;
            _text.rectTransform.sizeDelta = new Vector2(6f, 2f);
            _text.textWrappingMode = TextWrappingModes.Normal;
            var bg = go.AddComponent<SpeechBubbleBackground>();
            bg.fill = new Color(0.78f, 0.9f, 1f, 0.95f);   // light blue = the player
            go.SetActive(false);
        }

        void LateUpdate()
        {
            if (_text == null || !_text.gameObject.activeSelf) return;
            if (Camera.main != null) _text.transform.rotation = Camera.main.transform.rotation;
            if (Time.time > _hideAt) _text.gameObject.SetActive(false);
        }
    }
}
