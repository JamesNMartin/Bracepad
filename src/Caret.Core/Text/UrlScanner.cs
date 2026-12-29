namespace Caret.Core;

// Follows the URL functions of Notepad_plus.cpp in Notepad++, Copyright (C) Don HO, GPL-3.0-or-later. Rewritten in C# and changed in December 2026.
/// <summary>Clickable link detection with the same rules as Notepad++.</summary>
public static class UrlScanner
{
    static bool Start(char c) => char.IsAsciiLetter(c);
    static bool Delim(char c) => !(char.IsLetterOrDigit(c) || c == '_');   // Notepad++ only looks at ASCII letters here
    static bool TextChar(char c) => c > ' ' && c is not ('\u00A0' or (>= '\u2002' and <= '\u200B') or '\u202F' or '\u205F' or '\u3000' or '\uFEFF' or '"' or '#' or '<' or '>' or '{' or '}' or '?' or '\u007F');
    static bool Query(char c) => c is '&' or '+' or '=' or ';';

    public static IEnumerable<Hit> Find(string t, string customSchemes = "")
    {
        string[] schemes = ["ftp://", "http://", "https://", "mailto:", "file://", .. customSchemes.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
        for (int at = 0; at < t.Length;)
        {
            if (!ScanStart(t, at, schemes, out int s, out int sl)) yield break;
            int len = ScanEnd(t, s + sl);
            if (len == 0) { int k = 1; while (s + k < t.Length && Start(t[s + k])) k++; at = s + k; continue; }
            len += sl; at = s + len;
            if (!Plausible(t.AsSpan(s, len))) continue;
            if (s > 0 && t[s - 1] is '\'' or '`' && t[s + len - 1] == t[Math.Max(0, s - 1)]) len--;
            while (Trim(t.AsSpan(s, len))) len--;
            yield return new(s, len);
        }
    }
    static bool Plausible(ReadOnlySpan<char> u)
    {
        int c = u.IndexOf(':'); var rest = u[(c + 1)..];
        if (!rest.StartsWith("//")) return true;
        rest = rest[2..]; int e = rest.IndexOfAny('/', '?', '#'); var host = e < 0 ? rest : rest[..e];
        if (u.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return true;
        int at = host.LastIndexOf('@'); if (at >= 0) host = host[(at + 1)..];
        if (host.StartsWith("[")) return true;
        int p = host.IndexOf(':');
        if (p >= 0) { var port = host[(p + 1)..]; int n = 0; while (n < port.Length && char.IsAsciiDigit(port[n])) n++; if (port.Length > 0 && (n != port.Length || !int.TryParse(port, out int v) || v > 65535)) return false; }
        return true;
    }
    static bool ScanStart(string t, int p, string[] schemes, out int start, out int schemeLen)
    {
        start = 0; schemeLen = 0; int p0 = -1;
        for (; p < t.Length; p++)
        {
            if (p0 < 0) { if (Start(t[p]) && (p == 0 || Delim(t[p - 1]))) p0 = p; }
            else
            {
                if (t[p] == ':') foreach (var s in schemes) if (string.Compare(t, p0, s, 0, s.Length, StringComparison.OrdinalIgnoreCase) == 0) { start = p0; schemeLen = p - p0 + 1; return true; }
                if (!Start(t[p])) p0 = -1;
            }
        }
        return false;
    }
    static int ScanEnd(string t, int start)
    {
        int p = start, st = 0; char q = '\0';   // 0 host/path, 1 query, 2 after delimiter, 3 quotes, 4 after quotes, 5 fragment
        for (; p < t.Length; p++)
        {
            char c = t[p];
            switch (st)
            {
                case 0: if (c == '?') st = 1; else if (c == '#') st = 5; else if (!TextChar(c)) return p - start; break;
                case 1: if (c == '#') st = 5; else if (Query(c)) st = 2; else if (!TextChar(c)) return p - start; break;
                case 2:
                    q = c switch { '\'' or '"' or '`' => c, '(' => ')', '[' => ']', '{' => '}', _ => '\0' };
                    if (q != 0) st = 3; else if (TextChar(c)) st = 1; else return p - start;
                    break;
                case 3: if (c < ' ') return p - start; if (c == q) st = 4; break;
                case 4: if (Query(c)) st = 2; else return p - start; break;
                case 5: if (c != '?' && !TextChar(c)) return p - start; break;
            }
        }
        return p - start;
    }
    static bool Trim(ReadOnlySpan<char> u)
    {
        int l = u.Length - 1; if (l <= 0) return false; char c = u[l];
        if (c is '.' or ',' or ':' or ';' or '?' or '!' or '#') return true;
        char open = c == ')' ? '(' : c == ']' ? '[' : '\0'; if (open == 0) return false;
        int n = 0;
        for (int j = l - 1; j >= 0; j--) { if (u[j] == c) n++; if (u[j] == open) { if (n > 0) n--; else return false; } }
        return n == 0;
    }
}
