using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace WhisperNpc
{
    /// <summary>
    /// Step 1 of the intent parser: lower-case, strip Whisper noise tags,
    /// expand contractions, remove punctuation, convert number words.
    /// Pure C# (no UnityEngine) so it can be tested outside Unity.
    /// </summary>
    public static class TextNormalizer
    {
        static readonly Dictionary<string, string> Contractions = new Dictionary<string, string>
        {
            {"what's", "what is"}, {"where's", "where is"}, {"who's", "who is"},
            {"how's", "how is"}, {"that's", "that is"}, {"there's", "there is"},
            {"it's", "it is"}, {"let's", "let us"}, {"i'm", "i am"},
            {"you're", "you are"}, {"we're", "we are"}, {"they're", "they are"},
            {"i've", "i have"}, {"i'll", "i will"}, {"you'll", "you will"},
            {"i'd", "i would"}, {"we'd", "we would"}, {"you'd", "you would"},
            {"they'd", "they would"}, {"we'll", "we will"}, {"we've", "we have"}, {"they'll", "they will"}, {"don't", "do not"}, {"doesn't", "does not"},
            {"didn't", "did not"}, {"can't", "cannot"}, {"won't", "will not"},
            {"isn't", "is not"}, {"aren't", "are not"}, {"wasn't", "was not"},
            {"couldn't", "could not"}, {"shouldn't", "should not"},
            {"wouldn't", "would not"}, {"c'mon", "come on"}, {"gonna", "going to"},
            {"wanna", "want to"}, {"gotta", "got to"},
        };

        static readonly Dictionary<string, string> Numbers = new Dictionary<string, string>
        {
            {"zero", "0"}, {"one", "1"}, {"two", "2"}, {"three", "3"}, {"four", "4"},
            {"five", "5"}, {"six", "6"}, {"seven", "7"}, {"eight", "8"}, {"nine", "9"},
            {"ten", "10"},
        };

        // Whisper sometimes outputs things like [BLANK_AUDIO], (music), *coughs*
        static readonly Regex NoiseTags = new Regex(@"\[[^\]]*\]|\([^\)]*\)|\*[^\*]*\*", RegexOptions.Compiled);
        static readonly Regex NonWord = new Regex(@"[^a-z0-9' ]+", RegexOptions.Compiled);
        static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var s = text.ToLowerInvariant().Replace('’', '\'').Replace('-', ' ');
            s = NoiseTags.Replace(s, " ");
            s = NonWord.Replace(s, " ");
            s = Spaces.Replace(s, " ").Trim();
            if (s.Length == 0) return "";

            var sb = new StringBuilder();
            foreach (var raw in s.Split(' '))
            {
                var w = raw;
                if (Contractions.TryGetValue(w, out var expanded)) w = expanded;
                else
                {
                    w = w.Trim('\'');
                    if (w.EndsWith("'s")) w = w.Substring(0, w.Length - 2); // guard's -> guard
                    w = w.Replace("'", "");
                    if (Numbers.TryGetValue(w, out var digit)) w = digit;
                }
                if (w.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(w);
            }
            return sb.ToString();
        }

        public static string[] Tokens(string text)
        {
            var n = Normalize(text);
            return n.Length == 0 ? new string[0] : n.Split(' ');
        }
    }
}
