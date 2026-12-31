using System.Text.RegularExpressions;

namespace PayamYar.Core.Services;

public enum LinkKind
{
    Url,
    Phone,
    /// <summary>A USSD code ("*815*3453#"): a tap opens the dialer with it filled in.</summary>
    Ussd,
    /// <summary>A one-time code ("Your code is 482913"): a tap offers to copy it.</summary>
    Code,
    /// <summary>Any other number worth the eye (an amount, a balance, a count): shown bold, nothing to tap.</summary>
    Number,
    /// <summary>A latitude/longitude pair ("35.846813, 50.999949"): one span, copied whole, never dialled as a number.</summary>
    Coordinate
}

/// <summary>A link, a phone number, a USSD code or a one-time code inside a message: where it is in the text, and what it is.</summary>
public readonly record struct LinkSpan(int Start, int Length, LinkKind Kind)
{
    public int End => Start + Length;
}

/// <summary>Finds the links, phone numbers, USSD codes and one-time codes in a message, so they can be shown highlighted and be tapped.</summary>
public static partial class TextLinker
{
    private const int MinPhoneDigits = 8;
    private const int MinPlainPhoneDigits = 10;
    private const int MaxPhoneDigits = 15;
    private const int MaxDigitsInOneGroup = 5;
    private const int MaxUssdLength = 32;
    private const int MinCodeDigits = 4;
    private const int MinNumberDigits = 3;
    private const int MaxNumbers = 40;

    private const string TrailingPunctuation = ".,;:!?'\"»›«‹…،؛؟";

    [GeneratedRegex(@"(?:https?://|www\.)[^\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SchemeUrlRegex();

    // A short link texted without its scheme ("bit.ly/abc"). Only well-known endings, or every "file.name" would be one.
    [GeneratedRegex(
        @"(?<![\w@./:\-])(?:[a-z0-9](?:[a-z0-9\-]{0,61}[a-z0-9])?\.)+(?:com|net|org|ir|io|co|me|ly|gl|gd|to|app|dev|info|biz|xyz|link|online|site|shop|top|tv|ai|edu|gov|us|uk|de|fr|ru|cn|in)(?::\d+)?(?:[/?#][^\s]*)?(?![\w@\-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareUrlRegex();

    // "*100#", "*815*3453#", "*#06#": stars, digits and hashes, set apart from the words around it, ending in a hash.
    [GeneratedRegex(@"(?<![\w*#])(?=[*#]*\d)[*#][\d*#]{1,31}#(?!\w)", RegexOptions.CultureInvariant)]
    private static partial Regex UssdRegex();

    // A latitude/longitude pair as shared from a map: two decimals set apart by a comma, kept as one span so a
    // hold or a double tap takes the whole pair, not the half under the finger.
    [GeneratedRegex(@"(?<![\w.+\-])[-+]?\d{1,2}[.\u066B]\d{4,}\s*[,\u060C]\s*[-+]?\d{1,3}[.\u066B]\d{4,}(?![\w.\u066B])", RegexOptions.CultureInvariant)]
    private static partial Regex CoordinateRegex();

    // An amount or a count as written: digits, in groups of thousands or with decimals. Not part of a word, a date, a time or a range.
    [GeneratedRegex(@"(?<![\w.,٬٫/:+*#\-])(?:\d{4,6}(?:[ \-]?[*•]+)+[ \-]?\d{4}|\d{4}(?:[ \-]\d{4}){3}(?![\w.,٬٫]\d)|\d+(?:[,٬٫.]\d+)*)(?![A-Za-z0-9_])", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();

    /// <returns>The links in order of appearance, or null when there are none (nearly every message).</returns>
    public static LinkSpan[]? Find(string? text)
    {
        if (string.IsNullOrEmpty(text) || !MayContainLink(text))
            return null;

        List<LinkSpan>? found = null;

        foreach (Match match in SchemeUrlRegex().Matches(text))
            AddUrl(ref found, text, match);

        if (text.Contains('.'))
        {
            foreach (Match match in BareUrlRegex().Matches(text))
            {
                if (!Overlaps(found, match.Index, match.Length))
                    AddUrl(ref found, text, match);
            }
        }

        FindCoordinates(ref found, text);
        FindUssd(ref found, text);
        FindPhones(ref found, DateMask.Apply(text));
        FindCodes(ref found, text);
        FindNumbers(ref found, text);

        if (found is null)
            return null;

        found.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        return found.ToArray();
    }

    /// <summary>
    /// The one-time code of a message, the way the message's links were found: a number that is part of a link or a phone
    /// number is never the code. Null when it has none.
    /// </summary>
    public static OtpCode? FindOtp(string? text, LinkSpan[]? links = null)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        links ??= Find(text);
        if (links is null || !Array.Exists(links, static span => span.Kind == LinkKind.Code))
            return null;

        return OtpDetector.Find(text, (start, length) =>
        {
            foreach (var span in links)
            {
                if (span.Kind is not (LinkKind.Code or LinkKind.Number) && start < span.End && span.Start < start + length)
                    return true;
            }

            return false;
        });
    }

    /// <summary>
    /// What a tap on the link opens: a web address with its scheme, a number or code as Latin digits (with a leading
    /// "+" if it had one), or a USSD code with its stars and hashes.
    /// </summary>
    public static string Target(string text, LinkSpan span)
    {
        var shown = text.Substring(span.Start, span.Length);
        if (span.Kind == LinkKind.Url)
            return shown.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? shown : "https://" + shown;

        if (span.Kind == LinkKind.Coordinate)
        {
            // The pair whole, as a map takes it: Latin digits, a dot for the decimal point and a comma between.
            var pair = new char[shown.Length];
            for (var i = 0; i < shown.Length; i++)
            {
                var c = shown[i];
                pair[i] = char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c))
                    : c == '\u066B' ? '.'
                    : c == '\u060C' ? ','
                    : c;
            }

            return new string(pair);
        }

        var target = new char[shown.Length];
        var length = 0;
        foreach (var c in shown)
        {
            if (char.IsDigit(c))
                target[length++] = (char)('0' + (int)char.GetNumericValue(c));
            else if (c == '*' || c == '#' || (c == '+' && length == 0))
                target[length++] = c;
        }

        return new string(target, 0, length);
    }

    private static bool MayContainLink(string text)
    {
        var digits = 0;
        foreach (var c in text)
        {
            if (c == '.' || c == '/' || c == '#')
                return true;

            if (char.IsDigit(c) && ++digits >= MinNumberDigits)
                return true;
        }

        return false;
    }

    private static void AddUrl(ref List<LinkSpan>? found, string text, Match match)
    {
        var end = match.Index + match.Length;
        while (end > match.Index && IsTrailingNoise(text, match.Index, end))
            end--;

        if (end > match.Index)
            (found ??= []).Add(new LinkSpan(match.Index, end - match.Index, LinkKind.Url));
    }

    private static bool IsTrailingNoise(string text, int start, int end)
    {
        var last = text[end - 1];
        if (TrailingPunctuation.Contains(last))
            return true;

        // A closing bracket belongs to the link when the link has the opening one.
        var (open, close) = last switch { ')' => ('(', ')'), ']' => ('[', ']'), '}' => ('{', '}'), _ => ('\0', '\0') };
        if (open == '\0')
            return false;

        var balance = 0;
        for (var i = start; i < end; i++)
        {
            if (text[i] == open)
                balance++;
            else if (text[i] == close)
                balance--;
        }

        return balance < 0;
    }

    private static bool Overlaps(List<LinkSpan>? found, int start, int length)
    {
        if (found is null)
            return false;

        foreach (var span in found)
        {
            if (start < span.End && span.Start < start + length)
                return true;
        }

        return false;
    }

    private static void FindCoordinates(ref List<LinkSpan>? found, string text)
    {
        foreach (Match match in CoordinateRegex().Matches(text))
        {
            if (Overlaps(found, match.Index, match.Length))
                continue;

            // Only a real place on Earth: a latitude past 90 or a longitude past 180 is two amounts, not a pair.
            var parts = match.Value.Split(',', '\u060C');
            if (parts.Length != 2 ||
                !TryParseCoordinate(parts[0], out var latitude) || Math.Abs(latitude) > 90 ||
                !TryParseCoordinate(parts[1], out var longitude) || Math.Abs(longitude) > 180)
                continue;

            (found ??= []).Add(new LinkSpan(match.Index, match.Length, LinkKind.Coordinate));
        }
    }

    private static bool TryParseCoordinate(string part, out double value)
    {
        var chars = new char[part.Length];
        var length = 0;
        foreach (var c in part)
        {
            if (char.IsDigit(c))
                chars[length++] = (char)('0' + (int)char.GetNumericValue(c));
            else if (c == '.' || c == '\u066B')
                chars[length++] = '.';
            else if ((c == '-' || c == '+') && length == 0)
                chars[length++] = c;
            else if (!char.IsWhiteSpace(c))
            {
                value = 0;
                return false;
            }
        }

        return double.TryParse(new string(chars, 0, length),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static void FindPhones(ref List<LinkSpan>? found, string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            var starts = char.IsDigit(c) || (c == '+' && i + 1 < text.Length && char.IsDigit(text[i + 1]));
            if (!starts || (i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '+')))
            {
                i++;
                continue;
            }

            var end = ScanNumber(text, i, out var digits);
            if (IsPhone(text, i, end, digits) && !Overlaps(found, i, end - i))
                (found ??= []).Add(new LinkSpan(i, end - i, LinkKind.Phone));

            // Past the whole number either way, so the tail of a card number is not taken for a phone number.
            i = end;
        }
    }

    /// <summary>The end of the number that starts at <paramref name="start"/>: digits in groups, set apart by spaces, dashes, dots or brackets.</summary>
    private static int ScanNumber(string text, int start, out int digits)
    {
        digits = 0;
        var group = 0;
        var end = start;
        var i = text[start] == '+' ? start + 1 : start;

        while (i < text.Length)
        {
            if (char.IsDigit(text[i]))
            {
                digits++;
                group++;
                end = ++i;
                continue;
            }

            if (!IsSeparator(text[i]))
                break;

            // A long group ends the number: "09121234567 09351234567" is two.
            if (group > MaxDigitsInOneGroup)
                break;

            var next = i + 1;
            if (next < text.Length && IsSeparator(text[next]))
                next++;

            if (next >= text.Length || !char.IsDigit(text[next]))
                break;

            group = 0;
            i = next;
        }

        return end;
    }

    private static void FindUssd(ref List<LinkSpan>? found, string text)
    {
        if (!text.Contains('#'))
            return;

        foreach (Match match in UssdRegex().Matches(text))
        {
            if (match.Length <= MaxUssdLength && !Overlaps(found, match.Index, match.Length))
                (found ??= []).Add(new LinkSpan(match.Index, match.Length, LinkKind.Ussd));
        }
    }

    private static void FindCodes(ref List<LinkSpan>? found, string text)
    {
        // The detector gets the spans taken already, so that a code is never read out of a phone number or a link.
        var taken = found;
        foreach (var code in OtpDetector.FindAll(text, (start, length) => Overlaps(taken, start, length)))
            (found ??= []).Add(new LinkSpan(code.Start, code.Length, LinkKind.Code));
    }

    private static void FindNumbers(ref List<LinkSpan>? found, string text)
    {
        // The dates are blanked first: "1405/07/29" is a date, not a number to stress.
        var masked = DateMask.Apply(text);
        var added = 0;
        foreach (Match match in NumberRegex().Matches(masked))
        {
            if (CountDigits(match.ValueSpan) < MinNumberDigits || Overlaps(found, match.Index, match.Length))
                continue;

            (found ??= []).Add(new LinkSpan(match.Index, match.Length, LinkKind.Number));
            if (++added == MaxNumbers)
                return;
        }
    }

    private static int CountDigits(ReadOnlySpan<char> text)
    {
        var digits = 0;
        foreach (var c in text)
        {
            if (char.IsDigit(c))
                digits++;
        }

        return digits;
    }

    private static bool IsSeparator(char c) => c is ' ' or '-' or '.' or '(' or ')' or ' ';

    private static bool IsPhone(string text, int start, int end, int digits)
    {
        if (end < text.Length && char.IsLetterOrDigit(text[end]))
            return false;

        var plus = text[start] == '+';
        return (plus ? digits >= MinPhoneDigits : digits >= MinPlainPhoneDigits) && digits <= MaxPhoneDigits;
    }
}
