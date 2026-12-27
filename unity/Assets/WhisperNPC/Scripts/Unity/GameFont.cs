using TMPro;
using UnityEngine;

namespace WhisperNpc
{
    /// <summary>
    /// One font for the whole game (Fredoka SemiBold, SIL Open Font License, in Resources/UI).
    /// Speech bubbles use a TextMeshPro font asset made from it at runtime; the hearts and banners use it directly.
    /// To try another font, put a .ttf in Resources/UI and change FontName.
    /// </summary>
    public static class GameFont
    {
        const string FontName = "UI/Fredoka-SemiBold";
        static Font _font;
        static TMP_FontAsset _tmp;

        public static Font Font => _font != null ? _font : (_font = Resources.Load<Font>(FontName));

        public static TMP_FontAsset Tmp
        {
            get
            {
                if (_tmp == null && Font != null) _tmp = TMP_FontAsset.CreateFontAsset(Font);
                return _tmp;
            }
        }

        public static void Apply(TMP_Text t) { if (t != null && Tmp != null) t.font = Tmp; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyToScene()
        {
            if (Tmp == null) return;
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.font = Tmp;
        }
    }
}
