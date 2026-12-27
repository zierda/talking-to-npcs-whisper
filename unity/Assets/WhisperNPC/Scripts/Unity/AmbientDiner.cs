using System.Collections;
using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// Background guests: a couple sitting at a table, chatting (small speech bubbles) and nodding.
    /// They are not NpcAgents, so the player's voice never goes to them and they don't affect any test.
    /// Placed by Tools → Whisper NPC → 5. Dress Restaurant.
    /// </summary>
    public class AmbientDiner : MonoBehaviour
    {
        public Animator animator;
        public AmbientDiner partner;
        public bool startsTalking;
        [Tooltip("Show chat bubbles. Off = they only sit, nod and look at each other.")]
        public bool chatter = false;
        public float hearRange = 9f;
        [TextArea] public string[] lines;

        TextMeshPro _bubble;
        float _hideAt;
        static readonly int SitId = Animator.StringToHash("Sit");

        void Start()
        {
            if (animator != null) { animator.SetBool(SitId, true); SeatSnap.AddTo(animator.transform, () => true); }
            var go = new GameObject("Bubble");
            go.transform.SetParent(transform, false);
            go.transform.position = transform.position + Vector3.up * 1.5f;
            _bubble = go.AddComponent<TextMeshPro>();
            GameFont.Apply(_bubble);
            _bubble.fontSize = 2.2f;
            _bubble.alignment = TextAlignmentOptions.Center;
            _bubble.color = new Color(0.15f, 0.15f, 0.2f);
            _bubble.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
            _bubble.textWrappingMode = TextWrappingModes.Normal;
            var bg = go.AddComponent<SpeechBubbleBackground>();
            bg.fill = new Color(1f, 0.97f, 0.9f, 0.85f);
            go.SetActive(false);
            if (startsTalking) StartCoroutine(chatter ? Chat() : Nod());
        }

        /// <summary>Silent version: the two take turns nodding, as if talking quietly.</summary>
        IEnumerator Nod()
        {
            var who = this;
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(3f, 7f));
                var other = who.partner != null ? who.partner : who;
                if (other.animator != null) other.animator.SetTrigger(Random.value < 0.85f ? "Yes" : "No");
                who = other;
            }
        }

        IEnumerator Chat()
        {
            yield return new WaitForSeconds(Random.Range(2f, 5f));
            var speaker = this;
            while (true)
            {
                var player = Camera.main != null ? Camera.main.transform : null;
                bool near = player == null || Vector3.Distance(player.position, transform.position) < hearRange;
                // stay quiet while the main characters are talking
                if (near && !NpcAgent.SomeoneIsSpeaking && speaker.lines != null && speaker.lines.Length > 0)
                {
                    speaker.Say(speaker.lines[Random.Range(0, speaker.lines.Length)]);
                    if (speaker.partner != null && speaker.partner.animator != null && Random.value < 0.6f)
                        speaker.partner.animator.SetTrigger(Random.value < 0.8f ? "Yes" : "No");
                    speaker = speaker.partner != null ? speaker.partner : speaker;
                }
                yield return new WaitForSeconds(Random.Range(5f, 9f));
            }
        }

        public void Say(string text)
        {
            _bubble.text = text;
            _bubble.gameObject.SetActive(true);
            _hideAt = Time.time + 3.5f;
        }

        void LateUpdate()
        {
            if (_bubble == null || !_bubble.gameObject.activeSelf) return;
            if (Camera.main != null) _bubble.transform.rotation = Camera.main.transform.rotation;
            if (Time.time > _hideAt) _bubble.gameObject.SetActive(false);
        }
    }
}
