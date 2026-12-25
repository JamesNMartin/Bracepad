using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
namespace Caret.Core;

public enum CaseKind { Upper, Lower, ProperForce, ProperBlend, SentenceForce, SentenceBlend, Invert, Random }
public enum SortKind { Lexicographic, LexicographicIgnoreCase, Locale, Integer, DecimalComma, DecimalDot, Length, Reverse, Random }
public sealed class SortException(int line) : Exception($"Unable to sort numerically because line {line} is not a number.") { public int Line => line; }

public static class TextOps
{
    // ---- case ----------------------------------------------------------------------------
    public static string ConvertCase(string s, CaseKind k)
    {
        switch (k)
        {
            case CaseKind.Upper: return s.ToUpper(CultureInfo.CurrentCulture);
            case CaseKind.Lower: return s.ToLower(CultureInfo.CurrentCulture);
        }
        var r = s.ToCharArray();
        switch (k)
        {
            case CaseKind.Invert:
                for (int i = 0; i < r.Length; i++) r[i] = char.IsUpper(r[i]) ? char.ToLower(r[i]) : char.ToUpper(r[i]);
                break;
            case CaseKind.Random:
                for (int i = 0; i < r.Length; i++) if (char.IsLetter(r[i])) r[i] = Random.Shared.Next(2) == 0 ? char.ToLower(r[i]) : char.ToUpper(r[i]);
                break;
            case CaseKind.ProperForce or CaseKind.ProperBlend:
                for (int i = 0; i < r.Length; i++)
                {
                    if (!char.IsLetter(r[i])) continue;
                    bool inWord = i > 0 && (char.IsLetterOrDigit(r[i - 1]) || r[i - 1] == '_' || r[i - 1] is '\'' or '\u2019' && i > 1 && char.IsLetterOrDigit(r[i - 2]));
                    if (!inWord) r[i] = char.ToUpper(r[i]); else if (k == CaseKind.ProperForce) r[i] = char.ToLower(r[i]);
                }
                break;
            case CaseKind.SentenceForce or CaseKind.SentenceBlend:
                bool start = true; int eols = 0;
                for (int i = 0; i < r.Length; i++)
                {
                    char c = r[i];
                    if (char.IsLetter(c))
                    {
                        bool lone = c is 'i' && (i == 0 || !char.IsLetterOrDigit(r[i - 1])) && (i + 1 == r.Length || !char.IsLetterOrDigit(r[i + 1]) && r[i + 1] != '.');
                        r[i] = start || lone ? char.ToUpper(c) : k == CaseKind.SentenceForce && !(c == 'I' && (i == 0 || !char.IsLetterOrDigit(r[i - 1])) && (i + 1 == r.Length || !char.IsLetterOrDigit(r[i + 1]))) ? char.ToLower(c) : c;
                        start = false; eols = 0;
                    }
                    else if (c is '.' or '!' or '?') start = i + 1 == r.Length || char.IsWhiteSpace(r[i + 1]) || r[i + 1] is '.' or '!' or '?' or '"' or ')';
                    else if (c == '\n' || c == '\r' && (i + 1 == r.Length || r[i + 1] != '\n')) { if (++eols >= 2) start = true; }
                    else if (char.IsDigit(c)) start = false;
                }
                break;
        }
        return new(r);
    }

    // ---- lines ---------------------------------------------------------------------------
    public static List<string> SplitLines(string s)
    {
        var l = new List<string>(); int b = 0;
        for (int i = 0; i < s.Length; i++)
            if (s[i] is '\r' or '\n') { l.Add(s[b..i]); if (s[i] == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++; b = i + 1; }
        l.Add(s[b..]);
        return l;
    }

    public static List<string> RemoveDuplicateLines(List<string> l) { var seen = new HashSet<string>(StringComparer.Ordinal); return [.. l.Where(seen.Add)]; }
    public static List<string> RemoveConsecutiveDuplicates(List<string> l) => [.. l.Where((x, i) => i == 0 || x != l[i - 1])];
    public static List<string> RemoveEmptyLines(List<string> l, bool blanksToo) => [.. l.Where(x => blanksToo ? x.AsSpan().Trim(" \t").Length > 0 : x.Length > 0)];
    public static string TrimTrailing(string l) => l.TrimEnd(' ', '\t');
    public static string TrimLeading(string l) => l.TrimStart(' ', '\t');

    public static List<string> Sort(List<string> lines, SortKind k, bool descending, int colStart = 0, int colEnd = -1)
    {
        string Key(string s) => colEnd < 0 ? s : colStart >= s.Length ? "" : s[colStart..Math.Min(colEnd, s.Length)];
        IEnumerable<string> r;
        switch (k)
        {
            case SortKind.Reverse: r = Enumerable.Reverse(lines); return [.. r];
            case SortKind.Random: var a = lines.ToArray(); Random.Shared.Shuffle(a); return [.. a];
            case SortKind.DecimalComma or SortKind.DecimalDot:
                var keyed = new List<(string line, int rank, decimal v)>();
                for (int i = 0; i < lines.Count; i++)
                {
                    var t = Key(lines[i]).Trim();
                    if (t.Length == 0) { keyed.Add((lines[i], 0, 0)); continue; }
                    if (k == SortKind.DecimalComma) t = t.Replace(',', '.');
                    int n = 0; while (n < t.Length && (char.IsAsciiDigit(t[n]) || t[n] == '.' || n == 0 && t[n] is '-' or '+')) n++;
                    if (!decimal.TryParse(t[..n], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) throw new SortException(i + 1);
                    keyed.Add((lines[i], 1, v));
                }
                r = descending ? keyed.OrderByDescending(x => x.rank).ThenByDescending(x => x.v).Select(x => x.line) : keyed.OrderBy(x => x.rank).ThenBy(x => x.v).Select(x => x.line);
                return [.. r];
            case SortKind.Length:
                static int Len(string s) => new StringInfo(s).LengthInTextElements;
                r = descending ? lines.OrderByDescending(x => Len(Key(x))) : lines.OrderBy(x => Len(Key(x)));
                return [.. r];
        }
        IComparer<string> cmp = k switch
        {
            SortKind.LexicographicIgnoreCase => StringComparer.OrdinalIgnoreCase,
            SortKind.Locale => StringComparer.CurrentCulture,
            SortKind.Integer => NaturalComparer.Instance,
            _ => StringComparer.Ordinal
        };
        r = descending ? lines.OrderByDescending(Key, cmp) : lines.OrderBy(Key, cmp);
        return [.. r];
    }

    /// <summary>Compares digit runs (optionally signed at the start of the line) by value and everything else ordinally.</summary>
    public sealed class NaturalComparer : IComparer<string>
    {
        public static readonly NaturalComparer Instance = new();
        public int Compare(string? a, string? b)
        {
            a ??= ""; b ??= ""; int i = 0, j = 0; bool first = true;
            while (i < a.Length && j < b.Length)
            {
                bool na = StartsNumber(a, i, first), nb = StartsNumber(b, j, first);
                if (na && nb)
                {
                    int c = ReadNumber(a, ref i).CompareTo(ReadNumber(b, ref j));
                    if (c != 0) return c;
                }
                else { int c = a[i].CompareTo(b[j]); if (c != 0) return c; i++; j++; }
                first = false;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
        static bool StartsNumber(string s, int i, bool first) => char.IsAsciiDigit(s[i]) || first && s[i] == '-' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1]);
        static BigInteger ReadNumber(string s, ref int i) { int b = i; if (s[i] == '-') i++; while (i < s.Length && char.IsAsciiDigit(s[i])) i++; return BigInteger.Parse(s.AsSpan(b, i - b), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
    }

    // ---- whitespace ----------------------------------------------------------------------
    public static string TabsToSpaces(string line, int tab)
    {
        if (!line.Contains('\t')) return line;
        var sb = new StringBuilder(line.Length + 16); int col = 0;
        foreach (char c in line)
            if (c == '\t') { int n = tab - col % tab; sb.Append(' ', n); col += n; } else { sb.Append(c); if (!char.IsLowSurrogate(c)) col++; }
        return sb.ToString();
    }

    public static string SpacesToTabs(string line, int tab, bool leadingOnly)
    {
        var sb = new StringBuilder(line.Length); int col = 0, pend = 0, i = 0;
        for (; i < line.Length; i++)
        {
            char c = line[i];
            if (c == ' ') { pend++; col++; if (col % tab == 0) { if (pend > 1 || leadingOnly) sb.Append('\t'); else sb.Append(' '); pend = 0; } }
            else if (c == '\t') { sb.Append('\t'); pend = 0; col += tab - col % tab; }
            else
            {
                sb.Append(' ', pend); pend = 0;
                if (leadingOnly) { sb.Append(line, i, line.Length - i); return sb.ToString(); }
                sb.Append(c); if (!char.IsLowSurrogate(c)) col++;
            }
        }
        return sb.Append(' ', pend).ToString();
    }

    // ---- numbers for the column editor -----------------------------------------------------
    public enum LeadKind { None, Zeros, Spaces }
    public static IEnumerable<string> NumberSeries(long first, long step, int repeat, int numberBase, bool upperHex, LeadKind lead, int count)
    {
        repeat = Math.Max(1, repeat);
        var vals = new List<string>(count);
        for (int i = 0; i < count; i++) vals.Add(ToBase(first + step * (i / repeat), numberBase, upperHex));
        int w = vals.Count == 0 ? 0 : vals.Max(v => v.Length);
        foreach (var v in vals)
            yield return lead switch { LeadKind.Zeros => v.StartsWith('-') ? "-" + v[1..].PadLeft(w - 1, '0') : v.PadLeft(w, '0'), LeadKind.Spaces => v.PadLeft(w), _ => v };
    }
    public static string ToBase(long v, int b, bool upper)
    {
        if (b == 10) return v.ToString(CultureInfo.InvariantCulture);
        if (v == 0) return "0";
        bool neg = v < 0; ulong u = neg ? (ulong)(-(v + 1)) + 1 : (ulong)v; var sb = new StringBuilder();
        while (u > 0) { sb.Insert(0, (upper ? "0123456789ABCDEF" : "0123456789abcdef")[(int)(u % (ulong)b)]); u /= (ulong)b; }
        return neg ? "-" + sb : sb.ToString();
    }

    // ---- hashes --------------------------------------------------------------------------
    public static string Hash(string algo, ReadOnlySpan<byte> d) => Convert.ToHexStringLower(algo switch
    {
        "MD5" => MD5.HashData(d), "SHA-1" => SHA1.HashData(d), "SHA-256" => SHA256.HashData(d), _ => SHA512.HashData(d)
    });
    public static async Task<string> HashFileAsync(string algo, string path)
    {
        await using var s = File.OpenRead(path);
        return Convert.ToHexStringLower(algo switch
        {
            "MD5" => await MD5.HashDataAsync(s), "SHA-1" => await SHA1.HashDataAsync(s), "SHA-256" => await SHA256.HashDataAsync(s), _ => await SHA512.HashDataAsync(s)
        });
    }

    // ---- utf-8 <-> utf-16 offsets -----------------------------------------------------------
    /// <summary>Maps ascending UTF-16 offsets to UTF-8 byte offsets without allocating a table.</summary>
    public struct ByteMapper(string text, bool ascii)
    {
        int _c, _b;
        public int ToByte(int charIndex)
        {
            if (ascii) return charIndex;
            if (charIndex < _c) { _c = 0; _b = 0; }
            _b += Encoding.UTF8.GetByteCount(text.AsSpan(_c, charIndex - _c)); _c = charIndex;
            return _b;
        }
    }
}

public static partial class Eol
{
    [System.Text.RegularExpressions.GeneratedRegex("\r\n|\r|\n")] private static partial System.Text.RegularExpressions.Regex Any();
    /// <summary>Changes CR LF, CR and LF only. String.ReplaceLineEndings would also turn form feeds and Unicode separators into line ends.</summary>
    public static string WithEol(this string s, string eol) => s.AsSpan().IndexOfAny('\r', '\n') < 0 ? s : Any().Replace(s, eol.Replace("$", "$$"));
}
