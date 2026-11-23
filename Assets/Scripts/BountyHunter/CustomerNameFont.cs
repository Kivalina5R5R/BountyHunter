using TMPro;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // Keeps one label readable for a customer's name from the Fortal launcher: a name with Thai
    // letters is drawn in the Thai font (made into a dynamic TMP font over the label's own), anything
    // else in the label's own font and look. Also cuts a long name short. Call Apply after each
    // change of the label's words.
    public sealed class CustomerNameFont
    {
        private readonly TMP_Text label;
        private readonly TMP_FontAsset ownFont;
        private readonly Material ownMaterial;
        private readonly Font thaiFont;

        // label keeps the font it has now for anything without Thai letters; thaiFont may be null.
        public CustomerNameFont(TMP_Text label, Font thaiFont)
        {
            this.label = label;
            this.thaiFont = thaiFont;
            if (label == null) return;
            ownFont = label.font;
            ownMaterial = label.fontSharedMaterial;
        }

        public void Apply()
        {
            if (label == null || ownFont == null) return;

            TMP_FontAsset thai = HasThai(label.text) ? Fortal.Displays.GameLanguage.ThaiFontAsset(thaiFont, ownFont) : null;
            if (thai != null)
            {
                if (label.font != thai) label.font = thai;
                return;
            }

            if (label.font == ownFont) return;
            label.font = ownFont;
            if (ownMaterial != null) label.fontSharedMaterial = ownMaterial;
        }

        // The name trimmed and, past most letters, cut short with "…". Letters are counted as the eye
        // does, so Thai marks and emoji are never split.
        public static string Shorten(string name, int most)
        {
            string text = name == null ? "" : name.Trim();
            var letters = new System.Globalization.StringInfo(text);
            if (letters.LengthInTextElements <= most) return text;
            return letters.SubstringByTextElements(0, most - 1) + "…";
        }

        private static bool HasThai(string text)
        {
            foreach (char letter in text)
            {
                if (letter >= '\u0E00' && letter <= '\u0E7F') return true;
            }

            return false;
        }
    }
}
