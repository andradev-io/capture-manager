using System.Globalization;
using System.Text;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Makes the name a viewer typed safe to show as plain text. Same rule as the viewer page: strip control,
    /// bidirectional-control (overrides, isolates, marks) and zero-width characters, collapse whitespace, trim; empty
    /// means refused. At most 40 UTF-16 chars without splitting a character. Markup is kept as literal text: the UI
    /// never interprets it.
    /// </summary>
    internal static class ViewerNameSanitizer
    {
        /// <returns>The cleaned name, or null when nothing readable is left.</returns>
        public static string Sanitize(string name)
        {
            if (name == null) return null;

            var cleaned = new StringBuilder(name.Length);
            var pendingSpace = false;
            foreach (var c in name)
            {
                if (IsRemoved(c)) continue;
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = cleaned.Length > 0;
                    continue;
                }
                if (pendingSpace) cleaned.Append(' ');
                pendingSpace = false;
                cleaned.Append(c);
            }

            var result = Truncate(cleaned.ToString(), InviteProtocol.NameMaxChars);
            return result.Length == 0 ? null : result;
        }

        private static bool IsRemoved(char c)
        {
            if (char.IsControl(c)) return true;
            int code = c;
            if (code >= 0x202A && code <= 0x202E) return true; // LRE, RLE, PDF, LRO, RLO
            if (code >= 0x2066 && code <= 0x2069) return true; // LRI, RLI, FSI, PDI
            if (code == 0x200E || code == 0x200F || code == 0x061C) return true; // LRM, RLM, ALM
            if (code == 0x2028 || code == 0x2029) return true; // line / paragraph separators
            if (code >= 0x200B && code <= 0x200D) return true; // zero-width space, non-joiner, joiner
            if (code == 0x2060 || code == 0xFEFF) return true; // word joiner, BOM / zero-width no-break space
            return CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.OtherNotAssigned && !char.IsSurrogate(c);
        }

        // Whole text elements only: an emoji or accented letter is never cut in half.
        private static string Truncate(string text, int maxChars)
        {
            if (text.Length <= maxChars) return text;
            var length = 0;
            var elements = StringInfo.GetTextElementEnumerator(text);
            while (elements.MoveNext())
            {
                var next = length + ((string)elements.Current).Length;
                if (next > maxChars) break;
                length = next;
            }
            return text.Substring(0, length).TrimEnd();
        }
    }
}
