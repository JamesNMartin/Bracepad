using System.Globalization;
using System.Text;
using PCRE;
namespace Caret.Core;

public enum SearchMode { Normal, Extended, Regex }

public sealed record FindOptions
{
    public string Find { get; init; } = "";
    public string Replace { get; init; } = "";
    public SearchMode Mode { get; init; }
    public bool MatchCase { get; init; }
    public bool WholeWord { get; init; }
    public bool DotNewline { get; init; }
}

public readonly record struct Hit(int Start, int Length) { public int End => Start + Length; }

/// <summary>Compiled search over UTF-16 text. Normal, extended and regular-expression (PCRE2) modes.</summary>
public sealed class Searcher
{
    readonly string _needle = "", _replace; readonly StringComparison _cmp; readonly bool _whole; readonly PcreRegex? _rx; readonly bool _rxReplace;
    public Searcher(FindOptions o)
    {
        _whole = o.WholeWord; _cmp = o.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (o.Mode == SearchMode.Regex)
        {
            var opt = PcreOptions.MultiLine | (o.MatchCase ? 0 : PcreOptions.IgnoreCase) | (o.DotNewline ? PcreOptions.DotAll : 0);
            string p = RegexCompat.FromBoost(o.Find);
            if (o.WholeWord) p = $@"\b(?:{p})\b";
            _rx = new PcreRegex("(*ANYCRLF)" + p, opt | PcreOptions.Compiled);
            _rxReplace = true; _replace = o.Replace;
        }
        else
        {
            _needle = o.Mode == SearchMode.Extended ? Unescape(o.Find) : o.Find;
            _replace = o.Mode == SearchMode.Extended ? Unescape(o.Replace) : o.Replace;
        }
    }

    public readonly record struct Found(Hit Hit, PcreMatch? Match);

    public Found? Next(string text, int from, int to)
    {
        if (from > to) return null;
        if (_rx != null)
        {
            while (from <= to)
            {
                var m = _rx.Match(text, from);
                if (!m.Success || m.Index > to || m.EndIndex > to) return null;
                // An empty match between \r and \n is never useful.
                if (m.Length == 0 && m.Index > 0 && m.Index < text.Length && text[m.Index - 1] == '\r' && text[m.Index] == '\n') { from = m.Index + 1; continue; }
                return new(new(m.Index, m.Length), m);
            }
            return null;
        }
        if (_needle.Length == 0) return null;
        while (true)
        {
            if (to - from < _needle.Length) return null;
            int i = text.IndexOf(_needle, from, to - from, _cmp);
            if (i < 0) return null;
            if (!_whole || IsWord(text, i, _needle.Length)) return new(new(i, _needle.Length), null);
            from = i + 1;
        }
    }

    public Found? Previous(string text, int from, int to)
    {
        if (_rx != null) { Found? last = null; foreach (var f in All(text, from, to)) last = f; return last; }
        if (_needle.Length == 0) return null;
        while (to - from >= _needle.Length)
        {
            int i = text.LastIndexOf(_needle, to - 1, to - from, _cmp);
            if (i < 0) return null;
            if (!_whole || IsWord(text, i, _needle.Length)) return new(new(i, _needle.Length), null);
            to = i + _needle.Length - 1;
        }
        return null;
    }

    public IEnumerable<Found> All(string text, int from, int to)
    {
        while (Next(text, from, to) is { } f)
        {
            yield return f;
            from = f.Hit.Length > 0 ? f.Hit.End : f.Hit.End + (f.Hit.End + 1 < text.Length && char.IsHighSurrogate(text[f.Hit.End]) ? 2 : 1);
        }
    }

    public string ReplacementFor(string text, Found f) => _rxReplace ? BoostFormat.Expand(_replace, text, f.Match!) : _replace;

    public static bool IsWord(string t, int i, int n) =>
        (i == 0 || !IsWordChar(t[i - 1]) || !IsWordChar(t[i])) && (i + n >= t.Length || !IsWordChar(t[i + n]) || !IsWordChar(t[i + n - 1]));
    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    /// <summary>Extended mode: \n \r \t \0 \\ \xHH \uHHHH \bBBBBBBBB \oOOO \dDDD.</summary>
    public static string Unescape(string s)
    {
        if (!s.Contains('\\')) return s;
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 == s.Length) { sb.Append(s[i]); continue; }
            char c = s[++i];
            switch (c)
            {
                case 'r': sb.Append('\r'); break;
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case '0': sb.Append('\0'); break;
                case '\\': sb.Append('\\'); break;
                case 'b' when Num(s, i + 1, 8, 2, out int v): sb.Append((char)v); i += 8; break;
                case 'o' when Num(s, i + 1, 3, 8, out int v): sb.Append((char)v); i += 3; break;
                case 'd' when Num(s, i + 1, 3, 10, out int v): sb.Append((char)v); i += 3; break;
                case 'x' when Num(s, i + 1, 2, 16, out int v): sb.Append((char)v); i += 2; break;
                case 'u' when Num(s, i + 1, 4, 16, out int v): sb.Append((char)v); i += 4; break;
                default: sb.Append('\\').Append(c); break;
            }
        }
        return sb.ToString();
    }
    static bool Num(string s, int at, int len, int b, out int v)
    {
        v = 0; if (at + len > s.Length) return false;
        for (int i = at; i < at + len; i++) { int d = char.IsAsciiHexDigit(s[i]) ? Convert.ToInt32(s[i].ToString(), 16) : 99; if (d >= b) return false; v = v * b + d; }
        return true;
    }
}

public static class RegexCompat
{
    /// <summary>Rewrites the few Boost constructs PCRE2 does not share (\&lt; \&gt; \l \u \L \U).</summary>
    public static string FromBoost(string p)
    {
        if (!p.Contains('\\')) return p;
        var sb = new StringBuilder(p.Length + 16); bool cls = false;
        for (int i = 0; i < p.Length; i++)
        {
            char c = p[i];
            if (c == '\\' && i + 1 < p.Length)
            {
                char n = p[++i];
                if (n == 'Q') { int e = p.IndexOf(@"\E", i, StringComparison.Ordinal); if (e < 0) e = p.Length; sb.Append(@"\Q").Append(p, i + 1, e - i - 1); if (e < p.Length) { sb.Append(@"\E"); i = e + 1; } else i = p.Length; continue; }
                sb.Append(n switch
                {
                    '<' when !cls => @"\b(?=\w)", '>' when !cls => @"\b(?<=\w)",
                    'l' => cls ? "[:lower:]" : "(?-i:[[:lower:]])", 'u' => cls ? "[:upper:]" : "(?-i:[[:upper:]])",
                    'L' when !cls => "(?-i:[^[:lower:]])", 'U' when !cls => "(?-i:[^[:upper:]])",
                    '`' when !cls => @"\A", '\'' when !cls => @"\z",
                    _ => "\\" + n
                });
                continue;
            }
            if (cls) { if (c == '[' && i + 1 < p.Length && p[i + 1] is ':' or '.' or '=') { int e = p.IndexOf(p[i + 1] + "]", i + 2, StringComparison.Ordinal); if (e > 0) { sb.Append(p, i, e + 2 - i); i = e + 1; continue; } } if (c == ']') cls = false; }
            else if (c == '[') { cls = true; sb.Append(c); if (i + 1 < p.Length && p[i + 1] == '^') { sb.Append('^'); i++; } if (i + 1 < p.Length && p[i + 1] == ']') { sb.Append(@"\]"); i++; } continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>Boost "format_all" replacement syntax, as used by Notepad++.</summary>
public static class BoostFormat
{
    public static string Expand(string f, string text, PcreMatch m) { var x = new Ctx(f, text, m); x.Run('\0', true); return x.Sb.ToString(); }
    sealed class Ctx(string f, string text, PcreMatch m)
    {
        public readonly StringBuilder Sb = new(); int _i; char _run, _once;
        void Put(ReadOnlySpan<char> s, bool on)
        {
            if (!on) return;
            foreach (char c in s)
            {
                char r = _run == 'U' ? char.ToUpper(c) : _run == 'L' ? char.ToLower(c) : c;
                if (_once != 0) { r = _once == 'u' ? char.ToUpper(c) : char.ToLower(c); _once = '\0'; }
                Sb.Append(r);
            }
        }
        string Group(int n) => n <= m.CaptureCount && m[n].Success ? m[n].Value : "";
        bool Has(int n) => n <= m.CaptureCount && m[n].Success;
        string Group(string n) { try { return m[n].Success ? m[n].Value : ""; } catch (Exception) { return ""; } }
        bool Has(string n) { try { return m[n].Success; } catch (Exception) { return false; } }
        int Digits(int max) { int v = 0, n = 0; while (_i < f.Length && n < max && char.IsAsciiDigit(f[_i])) { v = v * 10 + f[_i++] - '0'; n++; } return v; }
        string? Braced() { int e = f.IndexOf('}', _i); if (e < 0) return null; var s = f[(_i + 1).._e(e)]; _i = e + 1; return s; }
        static int _e(int e) => e;
        public void Run(char stop, bool on)
        {
            while (_i < f.Length)
            {
                char c = f[_i];
                if (c == ')' && stop != 0 || c == ':' && stop == ':') return;
                _i++;
                switch (c)
                {
                    case '\\': Escape(on); break;
                    case '$': Dollar(on); break;
                    case '(': Run(')', on); if (_i < f.Length && f[_i] == ')') _i++; break;
                    case ')': break;
                    case '?' when _i < f.Length && (char.IsAsciiDigit(f[_i]) || f[_i] == '{'):
                        bool has;
                        if (f[_i] == '{') { var n = Braced(); has = n != null && (int.TryParse(n, out int k) ? Has(k) : Has(n)); }
                        else has = Has(Digits(2));
                        Run(':', on && has);
                        if (_i < f.Length && f[_i] == ':') { _i++; Run(stop == 0 ? '\0' : ')', on && !has); }
                        return;
                    default: Put([c], on); break;
                }
            }
        }
        void Escape(bool on)
        {
            if (_i >= f.Length) { Put("\\", on); return; }
            char c = f[_i++];
            switch (c)
            {
                case 'n': Put("\n", on); break;
                case 'r': Put("\r", on); break;
                case 't': Put("\t", on); break;
                case 'a': Put("\a", on); break;
                case 'f': Put("\f", on); break;
                case 'v': Put("\v", on); break;
                case 'e': Put("\u001b", on); break;
                case 'x':
                    if (_i < f.Length && f[_i] == '{') { var h = Braced(); if (int.TryParse(h, NumberStyles.HexNumber, null, out int v) && Rune.IsValid(v)) Put(new Rune(v).ToString(), on); }
                    else { int s = _i; while (_i < f.Length && _i - s < 2 && char.IsAsciiHexDigit(f[_i])) _i++; if (_i > s) Put([(char)Convert.ToInt32(f[s.._i], 16)], on); }
                    break;
                case 'U' or 'L': if (on) { _run = c; _once = '\0'; } break;
                case 'E': if (on) { _run = '\0'; _once = '\0'; } break;
                case 'u' or 'l': if (on) _once = c; break;
                case >= '0' and <= '9': _i--; Put(Group(Digits(1)), on); break;
                default: Put([c], on); break;
            }
        }
        void Dollar(bool on)
        {
            if (_i >= f.Length) { Put("$", on); return; }
            char c = f[_i];
            if (char.IsAsciiDigit(c)) { int save = _i, n = Digits(2); if (n > m.CaptureCount && n > 9) { _i = save; n = Digits(1); } Put(Group(n), on); return; }
            _i++;
            switch (c)
            {
                case '&': Put(Group(0), on); break;
                case '$': Put("$", on); break;
                case '`': Put(text.AsSpan(0, m.Index), on); break;
                case '\'': Put(text.AsSpan(m.EndIndex), on); break;
                case '+' when _i < f.Length && f[_i] == '{': { var n = Braced(); if (n != null) Put(Group(n), on); break; }
                case '+': Put(Group(m.CaptureCount), on); break;
                case '{': { _i--; var n = Braced(); if (n == null) { _i++; Put("${", on); } else Put(int.TryParse(n, out int k) ? Group(k) : Group(n), on); break; }
                default: Put("$", on); _i--; break;
            }
        }
    }
}
