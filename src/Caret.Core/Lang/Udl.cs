using System.Text;
using System.Xml.Linq;
namespace Caret.Core;

/// <summary>A Notepad++ "User Defined Language" (UDL 2.1) definition.</summary>
public sealed class UdlDefinition
{
    public static readonly string[] ListNames =
    [
        "Comments", "Numbers, prefix1", "Numbers, prefix2", "Numbers, extras1", "Numbers, extras2", "Numbers, suffix1", "Numbers, suffix2", "Numbers, range",
        "Operators1", "Operators2", "Folders in code1, open", "Folders in code1, middle", "Folders in code1, close", "Folders in code2, open", "Folders in code2, middle", "Folders in code2, close",
        "Folders in comment, open", "Folders in comment, middle", "Folders in comment, close",
        "Keywords1", "Keywords2", "Keywords3", "Keywords4", "Keywords5", "Keywords6", "Keywords7", "Keywords8", "Delimiters"
    ];
    public static readonly string[] StyleNames =
    [
        "DEFAULT", "COMMENTS", "LINE COMMENTS", "NUMBERS", "KEYWORDS1", "KEYWORDS2", "KEYWORDS3", "KEYWORDS4", "KEYWORDS5", "KEYWORDS6", "KEYWORDS7", "KEYWORDS8", "OPERATORS",
        "FOLDER IN CODE1", "FOLDER IN CODE2", "FOLDER IN COMMENT", "DELIMITERS1", "DELIMITERS2", "DELIMITERS3", "DELIMITERS4", "DELIMITERS5", "DELIMITERS6", "DELIMITERS7", "DELIMITERS8"
    ];
    public string Name { get; set; } = "New language"; public string Extensions { get; set; } = ""; public bool DarkModeTheme { get; set; }
    public bool CaseIgnored { get; set; } public bool FoldComments { get; set; } public bool FoldCompact { get; set; }
    public int LineCommentPosition { get; set; }   // 0 anywhere, 1 at beginning of line, 2 allow preceding whitespace
    public int DecimalSeparator { get; set; }      // 0 dot, 1 comma, 2 both
    public bool[] Prefix { get; } = new bool[8];
    public Dictionary<string, string> Lists { get; } = ListNames.ToDictionary(n => n, _ => "");
    public UdlStyle[] Styles { get; } = [.. StyleNames.Select(n => new UdlStyle { Name = n })];
    public string? FilePath { get; set; }
    public sealed class UdlStyle { public string Name = ""; public uint Fg = 0, Bg = 0xFFFFFF; public int ColorStyle = 3; public string FontName = ""; public int FontStyle; public int? FontSize; public int Nesting; public bool UseFg => (ColorStyle & 1) != 0; public bool UseBg => (ColorStyle & 2) != 0; }

    public static IEnumerable<UdlDefinition> Load(string path)
    {
        foreach (var u in XDocument.Load(path, LoadOptions.PreserveWhitespace).Descendants("UserLang")) { var d = FromXml(u); d.FilePath = path; yield return d; }
    }
    public static UdlDefinition FromXml(XElement u)
    {
        static bool Yes(XElement? e, string a) => (string?)e?.Attribute(a) == "yes"; static int I(XElement? e, string a, int d = 0) => int.TryParse((string?)e?.Attribute(a), out int v) ? v : d;
        static uint C(XElement e, string a, uint d) => uint.TryParse((string?)e.Attribute(a), System.Globalization.NumberStyles.HexNumber, null, out uint v) ? v : d;
        var g = u.Element("Settings")?.Element("Global"); var p = u.Element("Settings")?.Element("Prefix");
        var r = new UdlDefinition
        {
            Name = (string?)u.Attribute("name") ?? "", Extensions = (string?)u.Attribute("ext") ?? "", DarkModeTheme = Yes(u, "darkModeTheme"), CaseIgnored = Yes(g, "caseIgnored"),
            FoldComments = Yes(g, "allowFoldOfComments"), FoldCompact = Yes(g, "foldCompact"), LineCommentPosition = I(g, "forcePureLC"), DecimalSeparator = I(g, "decimalSeparator")
        };
        for (int i = 0; i < 8; i++) r.Prefix[i] = Yes(p, "Keywords" + (i + 1));
        foreach (var k in u.Element("KeywordLists")?.Elements("Keywords") ?? []) if ((string?)k.Attribute("name") is { } n && r.Lists.ContainsKey(n)) r.Lists[n] = k.Value.Replace("\r\n", "\n");
        foreach (var s in u.Element("Styles")?.Elements("WordsStyle") ?? [])
        {
            int i = Array.IndexOf(StyleNames, (string?)s.Attribute("name")); if (i < 0) continue;
            r.Styles[i] = new() { Name = StyleNames[i], Fg = C(s, "fgColor", 0), Bg = C(s, "bgColor", 0xFFFFFF), ColorStyle = I(s, "colorStyle", 3), FontName = (string?)s.Attribute("fontName") ?? "", FontStyle = I(s, "fontStyle"), FontSize = int.TryParse((string?)s.Attribute("fontSize"), out int fs) ? fs : null, Nesting = I(s, "nesting") };
        }
        return r;
    }
    public XElement ToXml()
    {
        static string YN(bool b) => b ? "yes" : "no";
        return new("UserLang", new XAttribute("name", Name), new XAttribute("ext", Extensions), DarkModeTheme ? new XAttribute("darkModeTheme", "yes") : null, new XAttribute("udlVersion", "2.1"),
            new XElement("Settings",
                new XElement("Global", new XAttribute("caseIgnored", YN(CaseIgnored)), new XAttribute("allowFoldOfComments", YN(FoldComments)), new XAttribute("foldCompact", YN(FoldCompact)), new XAttribute("forcePureLC", LineCommentPosition), new XAttribute("decimalSeparator", DecimalSeparator)),
                new XElement("Prefix", Enumerable.Range(1, 8).Select(i => new XAttribute("Keywords" + i, YN(Prefix[i - 1]))))),
            new XElement("KeywordLists", ListNames.Select(n => new XElement("Keywords", new XAttribute("name", n), Lists[n]))),
            new XElement("Styles", Styles.Select(s => new XElement("WordsStyle", new XAttribute("name", s.Name), new XAttribute("fgColor", s.Fg.ToString("X6")), new XAttribute("bgColor", s.Bg.ToString("X6")), new XAttribute("colorStyle", s.ColorStyle), new XAttribute("fontName", s.FontName), new XAttribute("fontStyle", s.FontStyle), s.FontSize is { } z ? new XAttribute("fontSize", z) : null, new XAttribute("nesting", s.Nesting)))));
    }
    public void Save(string path) { System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!); new XDocument(new XElement("NotepadPlus", ToXml())).Save(path); FilePath = path; }
    public UdlDefinition Clone() { var c = FromXml(ToXml()); c.FilePath = FilePath; return c; }

    /// <summary>Splits "00// 01 02((EOL)) 03/* 04*/" into its numbered slots.</summary>
    public static List<string>[] Slots(string s, int count)
    {
        var r = new List<string>[count]; for (int i = 0; i < count; i++) r[i] = [];
        foreach (var t in Tokens(s, false))
            if (t.Length >= 2 && char.IsAsciiDigit(t[0]) && char.IsAsciiDigit(t[1]) && int.Parse(t[..2]) is var n && n < count) { if (t.Length > 2) r[n].Add(t[2..]); }
        return r;
    }
    /// <summary>Whitespace separated tokens; quotes and ((…)) keep blanks together.</summary>
    public static IEnumerable<string> Tokens(string s, bool unquote = true)
    {
        int i = 0;
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i])) { i++; continue; }
            int b = i; int paren = 0;
            if (unquote && s[i] is '"' or '\'' && s.IndexOf(s[i], i + 1) is var qe && qe > i + 1 && (qe + 1 == s.Length || char.IsWhiteSpace(s[qe + 1]))) { yield return s[(i + 1)..qe]; i = qe + 1; continue; }
            for (; i < s.Length && (paren > 0 || !char.IsWhiteSpace(s[i])); i++)
            {
                if (s[i] == '(' && i + 1 < s.Length && s[i + 1] == '(' && paren == 0 && s.IndexOf("))", i, StringComparison.Ordinal) > 0) { paren = 1; i++; }
                else if (paren > 0 && s[i] == ')' && i + 1 < s.Length && s[i + 1] == ')') { paren = 0; i++; }
            }
            yield return s[b..i];
        }
    }
}

/// <summary>
/// Managed styler for user defined languages. Works on UTF-8 bytes; every line start has an immutable
/// state so Scintilla can ask for any range to be restyled.
/// </summary>
public sealed class UdlLexer
{
    // Style numbers match Notepad++'s user lexer.
    const byte Default = 0, Comment = 1, LineComment = 2, Number = 3, Kw = 4, Operator = 12, Fold1 = 13, Fold2 = 14, FoldC = 15, Delim = 16;
    // Bit numbers of the "nesting" attribute (SCE_USER_MASK_NESTING_*): 0-7 are the delimiters.
    const int NComment = 8, NLineComment = 9, NKeyword = 10, NFold2 = 18, NFoldC = 21, NOp1 = 24, NOp2 = 25, NNumber = 26, NNever = 31;
    sealed class Region { public byte Style; public List<Tok> Open = [], Esc = [], Close = []; public bool CloseAtEol; public int Nesting; }
    readonly record struct Tok(byte[] T, bool Eol);
    public sealed record State(int Region, State? Parent, bool LineCont)
    {
        public static readonly State Root = new(-1, null, false);
        public int Depth => Parent == null ? 0 : Parent.Depth + 1;
    }

    readonly bool _ci, _foldComments, _foldCompact; readonly int _lcPos;
    readonly List<Region> _regions = [];                     // 0 = block comment, 1 = line comment, 2.. = delimiters
    readonly List<Tok> _lcCont = [];
    readonly HashSet<string>[] _kw = new HashSet<string>[8]; readonly string[][] _kwPrefix = new string[8][]; readonly List<byte[]>[] _kwMulti = new List<byte[]>[8];
    readonly byte[][] _op1; readonly HashSet<string> _op2; readonly byte[][][] _f1 = new byte[3][][]; readonly HashSet<string>[] _f2 = new HashSet<string>[3]; readonly byte[][][] _fc = new byte[3][][];
    readonly string[] _npre, _nsuf; readonly string _nextra1, _nextra2; readonly string[] _nrange; readonly int _dec; readonly bool[] _firstByte = new bool[256];

    public UdlLexer(UdlDefinition d)
    {
        _ci = d.CaseIgnored; _foldComments = d.FoldComments; _foldCompact = d.FoldCompact; _lcPos = d.LineCommentPosition; _dec = d.DecimalSeparator;
        var c = UdlDefinition.Slots(d.Lists["Comments"], 5);
        _regions.Add(new() { Style = Comment, Open = Toks(c[3]), Close = Toks(c[4]), Nesting = d.Styles[1].Nesting });
        _regions.Add(new() { Style = LineComment, Open = Toks(c[0]), Close = Toks(c[2]), CloseAtEol = true, Nesting = d.Styles[2].Nesting });
        _lcCont = Toks(c[1]);
        var dl = UdlDefinition.Slots(d.Lists["Delimiters"], 24);
        for (int i = 0; i < 8; i++)
        {
            var close = Toks(dl[i * 3 + 2]);
            _regions.Add(new() { Style = (byte)(Delim + i), Open = Toks(dl[i * 3]), Esc = Toks(dl[i * 3 + 1]), Close = close, CloseAtEol = close.Any(t => t.Eol), Nesting = d.Styles[16 + i].Nesting });
        }
        for (int i = 0; i < 8; i++)
        {
            var t = UdlDefinition.Tokens(d.Lists["Keywords" + (i + 1)]).Select(L).ToArray();
            _kw[i] = [.. t]; _kwPrefix[i] = d.Prefix[i] ? [.. t.OrderByDescending(x => x.Length)] : [];
            _kwMulti[i] = [.. t.Where(x => x.Any(ch => ch <= 32)).Select(B).OrderByDescending(x => x.Length)];
        }
        byte[][] Bs(string n) => [.. UdlDefinition.Tokens(d.Lists[n]).Select(L).Select(B).OrderByDescending(x => x.Length)];
        _op1 = Bs("Operators1"); _op2 = [.. UdlDefinition.Tokens(d.Lists["Operators2"]).Select(L)];
        string[] ocm = ["open", "middle", "close"];
        for (int i = 0; i < 3; i++) { _f1[i] = Bs("Folders in code1, " + ocm[i]); _f2[i] = [.. UdlDefinition.Tokens(d.Lists["Folders in code2, " + ocm[i]]).Select(L)]; _fc[i] = Bs("Folders in comment, " + ocm[i]); }
        _npre = [.. UdlDefinition.Tokens(d.Lists["Numbers, prefix1"]).Concat(UdlDefinition.Tokens(d.Lists["Numbers, prefix2"])).Select(L).OrderByDescending(x => x.Length)];
        _nsuf = [.. UdlDefinition.Tokens(d.Lists["Numbers, suffix1"]).Concat(UdlDefinition.Tokens(d.Lists["Numbers, suffix2"])).Select(L).OrderByDescending(x => x.Length)];
        _nextra1 = string.Concat(UdlDefinition.Tokens(d.Lists["Numbers, extras1"]).Select(L)); _nextra2 = string.Concat(UdlDefinition.Tokens(d.Lists["Numbers, extras2"]).Select(L));
        _nrange = [.. UdlDefinition.Tokens(d.Lists["Numbers, range"]).Select(L)];
        foreach (var x in _op1.Concat(_f1[0]).Concat(_f1[1]).Concat(_f1[2])) Mark(x);
        foreach (var r in _regions) foreach (var o in r.Open) if (o.T.Length > 0) Mark(o.T);
    }
    void Mark(byte[] x) { if (x.Length == 0) return; _firstByte[x[0]] = true; _firstByte[(byte)char.ToUpperInvariant((char)x[0])] = true; }
    // Text is handled as Latin-1 characters over the raw UTF-8 bytes, so indexes are byte offsets.
    string L(string s) { var x = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(s)); return _ci ? Lower(x) : x; }
    static string Lower(string s) => string.Create(s.Length, s, (sp, src) => { for (int i = 0; i < sp.Length; i++) sp[i] = src[i] is >= 'A' and <= 'Z' ? (char)(src[i] + 32) : src[i]; });
    static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    List<Tok> Toks(List<string> l)
    {
        var r = new List<Tok>();
        foreach (var s in l)
            if (s.StartsWith("((") && s.EndsWith("))")) foreach (var p in s[2..^2].Split(' ', StringSplitOptions.RemoveEmptyEntries)) r.Add(p == "EOL" ? new([], true) : new(B(L(p)), false));
            else r.Add(new(B(L(s)), false));
        return [.. r.OrderByDescending(t => t.T.Length)];
    }
    bool At(ReadOnlySpan<byte> t, int i, byte[] tok)
    {
        if (tok.Length == 0 || i + tok.Length > t.Length) return false;
        for (int k = 0; k < tok.Length; k++) { byte b = t[i + k]; if (_ci && b is >= 65 and <= 90) b += 32; if (b != tok[k]) return false; }
        return true;
    }
    int Match(ReadOnlySpan<byte> t, int i, List<Tok> l) { foreach (var k in l) if (!k.Eol && At(t, i, k.T)) return k.T.Length; return 0; }
    int Match(ReadOnlySpan<byte> t, int i, byte[][] l) { foreach (var k in l) if (At(t, i, k)) return k.Length; return 0; }
    static bool Sep(byte b) => b <= 32;
    bool Allowed(int region, int bit) => bit != NNever && (_regions[region].Nesting & 1 << bit) != 0;

    /// <summary>Styles one line (including its line ending). Returns the state for the next line and the fold delta.</summary>
    public State StyleLine(ReadOnlySpan<byte> t, Span<byte> style, State st, out int opens, out int closes, out int minDelta)
    {
        opens = closes = minDelta = 0; int delta = 0, i = 0; int eol = t.Length; while (eol > 0 && t[eol - 1] is 10 or 13) eol--;
        bool blankSoFar = true;
        if (st.Region == 1 && !st.LineCont) st = st.Parent ?? State.Root;
        void Fold(int kind, ref int o, ref int c, ref int min) { if (kind == 0) { delta++; o++; } else if (kind == 2) { delta--; c++; min = Math.Min(min, delta); } else { min = Math.Min(min, delta - 1); c++; o++; } }
        while (i < eol)
        {
            byte cur = t[i];
            if (st.Region >= 0)
            {
                var r = _regions[st.Region]; int n;
                if ((n = Match(t, i, r.Esc)) > 0) { int e = Math.Min(eol, i + n + 1); style[i..e].Fill(r.Style); i = e; continue; }
                if (st.Region == 1 && _lcCont.Count > 0 && (n = Match(t, i, _lcCont)) > 0 && i + n >= eol) { style[i..].Fill(r.Style); return new(1, st.Parent, true); }
                if (cur > 32 && (n = Match(t, i, r.Close)) > 0)
                {
                    style.Slice(i, n).Fill(r.Style); i += n;
                    if (st.Region == 0 && _foldComments && st.Parent != null) Fold(2, ref opens, ref closes, ref minDelta);
                    st = st.Parent ?? State.Root; continue;
                }
                if (st.Region <= 1)
                {
                    bool hit = false;
                    for (int k = 0; k < 3 && !hit; k++) if (((r.Nesting & 1 << NFoldC + k) != 0 || r.Nesting == 0) && (n = Match(t, i, _fc[k])) > 0) { style.Slice(i, n).Fill(FoldC); Fold(k, ref opens, ref closes, ref minDelta); i += n; hit = true; }
                    if (hit) continue;
                }
                if (r.Nesting != 0 && Token(t, style, ref i, eol, ref st, blankSoFar, st.Region, ref delta, ref opens, ref closes, ref minDelta)) { blankSoFar = false; continue; }
                style[i++] = r.Style; if (cur > 32) blankSoFar = false;
                continue;
            }
            if (Sep(cur)) { style[i++] = Default; continue; }
            if (Token(t, style, ref i, eol, ref st, blankSoFar, -1, ref delta, ref opens, ref closes, ref minDelta)) { blankSoFar = false; continue; }
            // Unknown word: colour up to the next separator or operator.
            do style[i++] = Default; while (i < eol && !Sep(t[i]) && !(_firstByte[t[i]] && StartsToken(t, i)));
            blankSoFar = false;
        }
        byte tail = st.Region >= 0 ? _regions[st.Region].Style : Default;
        style[eol..].Fill(tail);
        while (st.Region >= 0 && (_regions[st.Region].CloseAtEol) && !(st.Region == 1 && st.LineCont)) st = st.Parent ?? State.Root;
        return st.LineCont ? st with { LineCont = false } : st;
    }

    bool StartsToken(ReadOnlySpan<byte> t, int i)
    {
        if (Match(t, i, _op1) > 0 || Match(t, i, _f1[0]) > 0 || Match(t, i, _f1[1]) > 0 || Match(t, i, _f1[2]) > 0) return true;
        for (int r = 0; r < _regions.Count; r++) if ((r != 1 || _lcPos == 0) && Match(t, i, _regions[r].Open) > 0) return true;
        return false;
    }

    bool Token(ReadOnlySpan<byte> t, Span<byte> style, ref int i, int eol, ref State st, bool blank, int inRegion, ref int delta, ref int opens, ref int closes, ref int min)
    {
        int n; bool Ok(int what) => inRegion < 0 || Allowed(inRegion, what);
        void F(int kind, ref int d, ref int o, ref int c, ref int m) { if (kind == 0) { d++; o++; } else if (kind == 2) { d--; c++; m = Math.Min(m, d); } else { m = Math.Min(m, d - 1); c++; o++; } }
        for (int r = 0; r < _regions.Count; r++)
        {
            if (!Ok(r == 0 ? NComment : r == 1 ? NLineComment : r - 2) || r == inRegion && r < 2) continue;
            if (r == 1 && (_lcPos == 1 && i != 0 || _lcPos == 2 && !blank)) continue;
            if ((n = Match(t, i, _regions[r].Open)) == 0) continue;
            style.Slice(i, n).Fill(_regions[r].Style); i += n;
            if (r == 0 && _foldComments) F(0, ref delta, ref opens, ref closes, ref min);
            if (st.Depth < 32) st = new(r, st, false);
            return true;
        }
        bool wordStart = i == 0 || Sep(t[i - 1]) || Match(t, i - 1, _op1) > 0 || !IsWord(t[i - 1]) || !IsWord(t[i]);
        if (wordStart)
        {
            int e = i; while (e < eol && !Sep(t[e]) && (e == i || !(_firstByte[t[e]] && StartsToken(t, e)))) e++;
            int full = i; while (full < eol && !Sep(t[full])) full++;
            var word = Encoding.Latin1.GetString(t[i..e]); if (_ci) word = Lower(word);
            var whole = full == e ? word : Encoding.Latin1.GetString(t[i..full]); if (_ci && full != e) whole = Lower(whole);
            for (int k = 0; k < 3; k++)
                if (Ok(NFold2 + k))
                    foreach (var w in (ReadOnlySpan<string>)[whole, word]) if (_f2[k].Contains(w)) { style.Slice(i, w.Length).Fill(Fold2); F(k, ref delta, ref opens, ref closes, ref min); i += w.Length; return true; }
            if (Ok(NNever)) { for (int k = 0; k < 3; k++) if ((n = Match(t, i, _f1[k])) > 0) { style.Slice(i, n).Fill(Fold1); F(k, ref delta, ref opens, ref closes, ref min); i += n; return true; } }
            for (int g = 0; g < 8; g++)
            {
                if (!Ok(NKeyword + g)) continue;
                foreach (var m in _kwMulti[g]) if (At(t, i, m) && (i + m.Length >= eol || !IsWord(t[i + m.Length]))) { style.Slice(i, m.Length).Fill((byte)(Kw + g)); i += m.Length; return true; }
                foreach (var w in (ReadOnlySpan<string>)[whole, word]) if (_kw[g].Contains(w)) { style.Slice(i, w.Length).Fill((byte)(Kw + g)); i += w.Length; return true; }
                foreach (var p in _kwPrefix[g]) if (whole.StartsWith(p, StringComparison.Ordinal)) { int len = Math.Max(word.Length, p.Length); style.Slice(i, len).Fill((byte)(Kw + g)); i += len; return true; }
            }
            if (Ok(NNumber) && (n = NumberLength(whole, i == 0 || Sep(t[i - 1]))) > 0) { style.Slice(i, n).Fill(Number); i += n; return true; }
            if (Ok(NOp2) && _op2.Contains(whole)) { style.Slice(i, whole.Length).Fill(Operator); i += whole.Length; return true; }
        }
        else if (Ok(NNever)) for (int k = 0; k < 3; k++) if ((n = Match(t, i, _f1[k])) > 0) { style.Slice(i, n).Fill(Fold1); F(k, ref delta, ref opens, ref closes, ref min); i += n; return true; }
        if (Ok(NOp1) && (n = Match(t, i, _op1)) > 0) { style.Slice(i, n).Fill(Operator); i += n; return true; }
        return false;
    }
    static bool IsWord(byte b) => b >= 128 || char.IsAsciiLetterOrDigit((char)b) || b == '_';

    int NumberLength(string w, bool sign)
    {
        int i = 0; if (sign && w.Length > 1 && w[0] is '-' or '+') i = 1; bool pre = false;
        foreach (var p in _npre) if (string.CompareOrdinal(w, i, p, 0, p.Length) == 0 && w.Length > i + p.Length) { i += p.Length; pre = true; break; }
        int s = i; bool dot = false, exp = false;
        for (; i < w.Length; i++)
        {
            char c = w[i];
            if (char.IsAsciiDigit(c)) continue;
            if (pre && _nextra1.Contains(c) || _nextra2.Contains(c) && i > s) continue;
            if (!dot && i > s && (c == '.' && _dec != 1 || c == ',' && _dec != 0) && i + 1 < w.Length && char.IsAsciiDigit(w[i + 1])) { dot = true; continue; }
            if (!pre && !exp && c is 'e' or 'E' && i > s && i + 1 < w.Length && (char.IsAsciiDigit(w[i + 1]) || w[i + 1] is '+' or '-' && i + 2 < w.Length && char.IsAsciiDigit(w[i + 2]))) { exp = true; i++; continue; }
            break;
        }
        if (i == s) return 0;
        foreach (var r in _nrange) if (string.CompareOrdinal(w, i, r, 0, r.Length) == 0 && i + r.Length < w.Length && char.IsAsciiDigit(w[i + r.Length])) { i += r.Length; while (i < w.Length && char.IsAsciiDigit(w[i])) i++; break; }
        foreach (var x in _nsuf) if (string.CompareOrdinal(w, i, x, 0, x.Length) == 0) { i += x.Length; break; }
        return i == w.Length || !IsWord((byte)w[i]) ? i : 0;
    }
}
