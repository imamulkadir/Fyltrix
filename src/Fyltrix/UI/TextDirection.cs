using System.Globalization;
using System.Text;
using System.Windows;

namespace Fyltrix.UI;

/// <summary>Which way a text runs, by its first letter, as Windows and browsers decide it for a paragraph of its own.</summary>
internal static class TextDirection
{
    internal static FlowDirection Of(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            int c = rune.Value;
            if (c is >= 0x0590 and <= 0x08FF or >= 0xFB1D and <= 0xFDFF or >= 0xFE70 and <= 0xFEFC or >= 0x10800 and <= 0x10FFF or >= 0x1E800 and <= 0x1EFFF)
            {
                if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.OtherLetter or UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.ModifierLetter) return FlowDirection.RightToLeft;
            }
            else if (Rune.IsLetter(rune)) return FlowDirection.LeftToRight;
        }
        return FlowDirection.LeftToRight;
    }
}
