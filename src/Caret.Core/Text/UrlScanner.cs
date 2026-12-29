using System.Buffers;
namespace Caret.Core;

/// <summary>Finds links in text. What belongs to a link follows RFC 3986, with the letters of other scripts that RFC 3987 adds.</summary>
public static class UrlScanner
{
    public readonly record struct Link(int Start, int End);

    static readonly string[] Usual = ["http://", "https://", "ftp://", "ftps://", "file://", "mailto:"];
    static readonly SearchValues<char> Allowed = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~:/?#[]@!$&'()*+,;=%");
    const string Openers = "([", Closers = ")]";

    /// <param name="moreSchemes">Further link beginnings, separated by spaces: "ssh:// tel:". One without a colon gets "://".</param>
    public static List<Link> Find(string text, string? moreSchemes = null)
    {
        var links = new List<Link>(); var schemes = Usual.Concat((moreSchemes ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Contains(':') ? s : s + "://")).ToArray();
        for (int at = 0; at < text.Length;)
        {
            int colon = text.IndexOf(':', at), www = text.IndexOf("www.", at, StringComparison.OrdinalIgnoreCase); if (colon < 0 && www < 0) break;
            bool bare = www >= 0 && (colon < 0 || www < colon); int from = links.Count > 0 ? links[^1].End : 0; at = bare ? www + 4 : colon + 1;
            if ((bare ? InWord(text, www) ? null : (www, www + 4) : Beginning(text, colon, schemes)) is var (start, body) && start >= from && End(text, start, body) is var end && end > body) { links.Add(new(start, end)); at = end; }
        }
        return links;
    }
    static bool InWord(string text, int start) => start > 0 && (char.IsAsciiLetterOrDigit(text[start - 1]) || text[start - 1] is '+' or '-' or '.' or '_' or '@' or '/');

    /// <summary>Where the link around this colon begins, and where its scheme ends.</summary>
    static (int start, int body)? Beginning(string text, int colon, string[] schemes)
    {
        (int, int)? best = null; int longest = 0;
        foreach (var s in schemes)
        {
            int start = colon - s.IndexOf(':'); if (s.Length <= longest || start < 0 || string.Compare(text, start, s, 0, s.Length, StringComparison.OrdinalIgnoreCase) != 0) continue;
            if (InWord(text, start)) continue;   // the tail of a longer word
            best = (start, start + s.Length); longest = s.Length;
        }
        return best;
    }

    static int End(string text, int start, int body)
    {
        int end = body; while (end < text.Length && Belongs(text, end)) end++;
        // A quotation mark before the link closes it.
        if (start > 0 && text[start - 1] == '\'' && text.IndexOf('\'', body, end - body) is >= 0 and var quote) end = quote;
        // A bracket that was opened before the link closes it, as in "(see http://a.b/c)" and in Markdown links.
        Span<int> open = stackalloc int[2]; open.Clear();
        for (int i = body; i < end; i++) if (Openers.IndexOf(text[i]) is >= 0 and var o) open[o]++; else if (Closers.IndexOf(text[i]) is >= 0 and var c && --open[c] < 0) { end = i; break; }
        // The punctuation of the sentence around the link is not part of it, nor is a bracket that never closes.
        while (end > body && (text[end - 1] is '.' or ',' or ';' or ':' or '!' or '?' or '\'' or '(' or '[' || text[end - 1] == '*' && start > 0 && text[start - 1] == '*')) end--;
        return end;
    }

    static bool Belongs(string text, int i)
    {
        char c = text[i]; if (c < 0x80) return Allowed.Contains(c);
        if (char.IsLowSurrogate(c)) return i > 0 && char.IsHighSurrogate(text[i - 1]); if (char.IsHighSurrogate(c)) return i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
        return char.IsLetterOrDigit(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark or System.Globalization.UnicodeCategory.OtherSymbol or System.Globalization.UnicodeCategory.ConnectorPunctuation;
    }
}
