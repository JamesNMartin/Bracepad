using System.Xml.Linq;
using PCRE;
namespace Caret.Core;

public sealed record FunctionNode(string Name, int Position, bool IsClass) { public List<FunctionNode> Children { get; } = []; }

// The search through zones, classes and functions follows functionParser.cpp of Notepad++, Copyright (C) Don HO, GPL-3.0-or-later. Rewritten in C# and changed in December 2026.
/// <summary>Function list parser driven by Notepad++'s functionList/*.xml rule files.</summary>
public sealed class FunctionListParser
{
    sealed class Zone { public PcreRegex? Range, Open, Close, OpenClose; public List<PcreRegex> ClassNames = []; public PcreRegex? Function; public List<PcreRegex> FuncNames = [], FuncClassNames = []; }
    readonly PcreRegex? _comment; readonly Zone? _zone; readonly PcreRegex? _func; readonly List<PcreRegex> _funcNames = [], _classNames = [];
    static readonly Dictionary<string, PcreRegex?> Cache = [];

    static PcreRegex? Rx(string? p)
    {
        if (string.IsNullOrEmpty(p)) return null;
        lock (Cache)
        {
            if (Cache.TryGetValue(p, out var r)) return r;
            // Attribute whitespace: "(?x)" rules rely on their line breaks, which FunctionListParser.Load preserves.
            // A rule with an invalid expression is ignored, as in Notepad++ (its Fortran 77 comment rule is one).
            try { r = new PcreRegex("(*ANYCRLF)" + RegexCompat.FromBoost(p), PcreOptions.MultiLine | PcreOptions.IgnoreCase | PcreOptions.DotAll | PcreOptions.Compiled); }
            catch (PcrePatternException) { r = null; }
            return Cache[p] = r;
        }
    }

    FunctionListParser(XElement p)
    {
        static List<PcreRegex> Names(XElement? e, string el) => [.. (e?.Elements(el) ?? []).Select(x => Rx((string?)x.Attribute("expr"))).OfType<PcreRegex>()];
        _comment = Rx((string?)p.Attribute("commentExpr"));
        if (p.Element("classRange") is { } c)
        {
            string? o = (string?)c.Attribute("openSymbole"), cl = (string?)c.Attribute("closeSymbole"); var f = c.Element("function");
            _zone = new()
            {
                Range = Rx((string?)c.Attribute("mainExpr")), Open = Rx(o), Close = Rx(cl), OpenClose = string.IsNullOrEmpty(o) || string.IsNullOrEmpty(cl) ? null : Rx($"({o}|{cl})"),
                ClassNames = Names(c.Element("className"), "nameExpr"), Function = Rx((string?)f?.Attribute("mainExpr")),
                FuncNames = [.. Names(f?.Element("functionName"), "funcNameExpr"), .. Names(f?.Element("functionName"), "nameExpr")]
            };
        }
        if (p.Element("function") is { } fn)
        {
            _func = Rx((string?)fn.Attribute("mainExpr"));
            _funcNames = [.. Names(fn.Element("functionName"), "nameExpr"), .. Names(fn.Element("functionName"), "funcNameExpr")]; _classNames = Names(fn.Element("className"), "nameExpr");
        }
    }

    public static FunctionListParser? Load(string file)
    {
        if (!File.Exists(file)) return null;
        // XML normalises newlines inside attributes to spaces, which would let one "#" comment in an (?x)
        // expression swallow the rest of the rule. Encode them first, as pugixml keeps them verbatim.
        var x = XDocument.Parse(KeepAttributeNewlines(File.ReadAllText(file)));
        var p = x.Descendants("parser").FirstOrDefault();
        return p == null ? null : new(p);
    }
    static string KeepAttributeNewlines(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length + 4096); char q = '\0'; bool tag = false;
        for (int i = 0; i < s.Length; i++)
        {
            if (!tag && string.CompareOrdinal(s, i, "<!--", 0, 4) == 0) { int e = s.IndexOf("-->", i, StringComparison.Ordinal); if (e < 0) e = s.Length - 3; i = e + 2; continue; }
            char c = s[i];
            if (!tag) { if (c == '<') tag = true; }
            else if (q == 0) { if (c is '"' or '\'') q = c; else if (c == '>') tag = false; }
            else if (c == q) q = '\0';
            else if (c == '\n') { sb.Append("&#10;"); continue; }
            else if (c == '\r') { sb.Append("&#13;"); continue; }
            else if (c == '\t') { sb.Append("&#9;"); continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    public List<FunctionNode> Parse(string text)
    {
        var found = new List<(int pos, string name, string cls, int clsPos)>(); var comments = new List<(int s, int e)>(); int end = text.Length;
        if (_comment != null)
            for (int i = 0; i < end;)
            {
                var m = M(_comment, text, i, end); if (!m.Success) break;
                comments.Add((m.Index, m.EndIndex)); i = m.EndIndex;
            }
        // The three modes and their zone boundaries follow Notepad++'s FunctionZone/Unit/MixParser.
        if (_zone != null && _func != null)
        {
            var scanned = Classes(found, text, 0, end, comments);
            foreach (var (s, e) in scanned) Classes(found, text, s, e, comments);
            foreach (var (s, e) in Invert(scanned, end)) Functions(found, text, s, e, _func, _funcNames, null, -1, comments);
        }
        else if (_zone != null) foreach (var (s, e) in Invert(comments, end)) Classes(found, text, s, e, comments);
        else if (_func != null) foreach (var (s, e) in Invert(comments, end)) Functions(found, text, s, e, _func, _funcNames, null, -1, []);
        var root = new List<FunctionNode>(); var classes = new Dictionary<string, FunctionNode>();
        foreach (var f in found)
        {
            if (f.cls.Length == 0) { root.Add(new(f.name, f.pos, false)); continue; }
            if (!classes.TryGetValue(f.cls, out var c)) { classes[f.cls] = c = new(f.cls, f.clsPos, true); root.Add(c); }
            c.Children.Add(new(f.name, f.pos, false));
        }
        return root;
    }

    void Functions(List<(int, string, string, int)> found, string text, int from, int to, PcreRegex? main, List<PcreRegex> names, string? cls, int clsPos, List<(int, int)> comments)
    {
        if (main == null) return;
        for (int b = from; b < to;)
        {
            var m = M(main, text, b, to); if (!m.Success || m.Index >= to || m.EndIndex >= to) break;   // Notepad++ also drops a match that ends exactly at the end of the range
            int s = m.Index, e = m.EndIndex; string name = text[s..e]; int pos = s;
            if (names.Count > 0) (name, pos) = SubLevel(text, s, e, names);
            var (c, cp) = cls != null ? (cls, clsPos) : _classNames.Count > 0 ? SubLevel(text, s, e, _classNames) : ("", -1);
            name = name.Trim();
            if (name.Length > 0 && !InZones(pos, comments)) found.Add((pos, Squash(name), Squash(c.Trim()), cp));
            b = Math.Max(e, b + 1);
        }
    }
    readonly record struct Rg(bool Success, int Index, int EndIndex);
    /// <summary>Searches [at, end): the subject really ends at "end", like a Scintilla target search, so \Z and look-aheads see the range limit.</summary>
    static Rg M(PcreRegex r, string text, int at, int end) { var m = r.Match(text.AsSpan(0, end), at, PcreMatchOptions.NotEmpty); return m.Success ? new(true, m.Index, m.EndIndex) : default; }
    static List<(int s, int e)> Invert(List<(int s, int e)> z, int end)
    {
        if (z.Count == 0) return [(0, end)];
        var r = new List<(int, int)>(); if (z[0].s > 0) r.Add((0, z[0].s - 1));
        for (int i = 0; i + 1 < z.Count; i++) if (z[i].e + 1 < z[i + 1].s - 1) r.Add((z[i].e + 1, z[i + 1].s - 1));
        if (z[^1].e + 1 < end) r.Add((z[^1].e + 1, end));
        return r;
    }
    List<(int s, int e)> Classes(List<(int, string, string, int)> found, string text, int b, int end, List<(int s, int e)> comments)
    {
        var scanned = new List<(int s, int e)>(); var z = _zone!; if (z.Range == null) return scanned;
        while (b < end)
        {
            var m = M(z.Range, text, b, end); if (!m.Success || m.EndIndex > end) break;
            int s = m.Index, e = m.EndIndex; var (cls, clsPos) = SubLevel(text, s, e, z.ClassNames);
            if (z.OpenClose != null) e = BodyEnd(text, e, z, comments);
            if (e > end) break;
            scanned.Add((s, e)); if (e == end) break;
            if (!InZones(s, comments)) Functions(found, text, s, e, z.Function, z.FuncNames, cls, clsPos, comments);
            b = e;
        }
        return scanned;
    }
    static string Squash(string s) => s.AsSpan().IndexOfAny('\r', '\n') < 0 ? s : string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    static (string name, int pos) SubLevel(string text, int s, int e, List<PcreRegex> exprs)
    {
        if (exprs.Count == 0) return ("", -1);
        foreach (var x in exprs)
        {
            var m = M(x, text, s, e); if (!m.Success) return ("", -1);
            s = m.Index; e = m.EndIndex;
        }
        return (text[s..e], s);
    }
    static int BodyEnd(string text, int at, Zone z, List<(int, int)> comments)
    {
        int open = 1; int from = at;
        while (at < text.Length)
        {
            var m = M(z.OpenClose!, text, at, text.Length); if (!m.Success) return from;
            int e = Math.Max(m.EndIndex, at + 1);
            if (!InZones(m.Index, comments)) { if (z.Open!.Match(text[m.Index..m.EndIndex]).Success) open++; else if (--open == 0) return m.EndIndex; }
            at = e;
        }
        return text.Length;
    }
    static bool InZones(int p, List<(int s, int e)> z)
    {
        int lo = 0, hi = z.Count - 1;
        while (lo <= hi) { int m = (lo + hi) / 2; if (p < z[m].s) hi = m - 1; else if (p >= z[m].e) lo = m + 1; else return true; }
        return false;
    }
}

/// <summary>Finds the rule file for a language, honouring overrideMap.xml.</summary>
public sealed class FunctionListCatalog(params string[] dirs)
{
    readonly Dictionary<string, FunctionListParser?> _cache = [];
    Dictionary<int, string>? _byLang; Dictionary<string, string>? _byUdl;
    void LoadMap()
    {
        if (_byLang != null) return;
        _byLang = []; _byUdl = new(StringComparer.OrdinalIgnoreCase);
        foreach (var f in dirs.Reverse().Select(d => Path.Combine(d, "overrideMap.xml")).Where(File.Exists))
            foreach (var a in XDocument.Load(f).Descendants("association"))
            {
                if ((string?)a.Attribute("id") is not { } id) continue;
                if ((int?)a.Attribute("langID") is { } l) _byLang[l] = id; else if ((string?)a.Attribute("userDefinedLangName") is { } u) _byUdl[u] = id;
            }
    }
    public FunctionListParser? For(LanguageInfo lang, string? udl)
    {
        LoadMap();
        string file = udl != null ? _byUdl!.GetValueOrDefault(udl, udl + ".xml") : _byLang!.GetValueOrDefault(lang.LangId, lang.Name + ".xml");
        if (_cache.TryGetValue(file, out var p)) return p;
        var path = dirs.Select(d => Path.Combine(d, file)).FirstOrDefault(File.Exists);
        return _cache[file] = path == null ? null : FunctionListParser.Load(path);
    }
}
