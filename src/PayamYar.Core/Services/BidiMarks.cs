using System.Buffers;
using System.Text.RegularExpressions;

namespace PayamYar.Core.Services;

/// <summary>
/// Keeps a number written with hyphens (an account number, "902-806-1389808-1") in one piece on screen.
/// <para>
/// In right-to-left text a number that follows a Persian or Arabic letter is read as an Arabic number (rule W2 of the
/// Unicode bidirectional algorithm), and a hyphen between two of those does not join them, so the groups are put in
/// reverse order: "1-1389808-806-902". An invisible left-to-right mark just before the number makes it follow a
/// left-to-right letter instead, and it stays whole. The mark has no width and no glyph.
/// </para>
/// <para>
/// It also keeps a word joined by a zero-width non-joiner (نیم‌فاصله, as in «بیمه‌نامه» or «کرده‌اند») in one piece:
/// Avalonia's line breaker, for text built from runs (a message with a highlighted number or link), treats the
/// non-joiner as a place to break the line, so the word is split across two lines and the mixed Persian/Latin
/// message reads scrambled next to Samsung Messages, which breaks only at spaces. Drawing the non-joiner as a
/// narrow no-break space instead keeps the letters apart the same way, at the same character position, and the
/// breaker leaves the word whole.
/// </para>
/// <para>
/// <see cref="Mark"/> is for the text that is drawn; whatever is stored, sent, copied or quoted is <see cref="Strip"/>ped back.
/// </para>
/// </summary>
public static class BidiMarks
{
    public const char LeftToRightMark = '\u200E';

    public const char ZeroWidthNonJoiner = '\u200C';

    public const char NarrowNoBreakSpace = '\u202F';

    private const string DigitChars = "0-9\u0660-\u0669\u06F0-\u06F9";

    private const string Digit = "[" + DigitChars + "]";

    private static readonly SearchValues<char> HyphenLike = SearchValues.Create("-\u2010\u2011\u2012\u2013\u2014\u2015\u2212");

    // Digits joined by hyphens or dashes, from where the number starts: not in the middle of one, and not after a mark
    // already put there (the same text is then marked only once).
    private static readonly Regex Grouped = new(
        $"(?<![{DigitChars}\u2010-\u2015\u2212\u200E-])({Digit}+(?:[-\u2010-\u2015\u2212]{Digit}+)+)",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// The text with a mark before each hyphenated number and each zero-width non-joiner drawn as a narrow
    /// no-break space; the same text when it has neither.
    /// </summary>
    public static string Mark(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var marked = text.Contains(ZeroWidthNonJoiner)
            ? text.Replace(ZeroWidthNonJoiner, NarrowNoBreakSpace)
            : text;

        return marked.AsSpan().IndexOfAny(HyphenLike) < 0
            ? marked
            : Grouped.Replace(marked, LeftToRightMark + "$1");
    }

    /// <summary>The text without the marks, as it was received.</summary>
    public static string Strip(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var stripped = text.Contains(NarrowNoBreakSpace)
            ? text.Replace(NarrowNoBreakSpace, ZeroWidthNonJoiner)
            : text;

        return stripped.Contains(LeftToRightMark)
            ? stripped.Replace(LeftToRightMark.ToString(), string.Empty)
            : stripped;
    }
}
