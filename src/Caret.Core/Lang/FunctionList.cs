using System.Text.RegularExpressions;
using System.Xml.Linq;
using PCRE;
namespace Caret.Core;

public sealed record FunctionNode(string Name, int Position, bool IsClass) { public List<FunctionNode> Children { get; } = []; }

/// <summary>
/// Lists the classes and functions of a text with the rules of an XML file. The file format is the one of Notepad++, so rules
/// people wrote for it work here: "commentExpr" says what to leave out, "classRange" finds blocks that own functions,
/// "function" finds functions, and the name expressions each cut the name out of what the one before it found.
/// </summary>
public sealed class FunctionListParser
{
    readonly record struct Span(int Start, int End) { public bool Has(int at) => at >= Start && at < End; }
    sealed class Rule { public required PcreRegex Match; public List<PcreRegex> Name = [], Owner = []; }
    sealed class BlockRule { public required PcreRegex Header; public PcreRegex? Open, Close; public List<PcreRegex> Name = []; public Rule? Functions; }
    sealed class Block(Span all, FunctionNode node) { public Span All = all; public FunctionNode Node = node; }

    readonly PcreRegex? _comment; readonly BlockRule? _blocks; readonly Rule? _functions;

    FunctionListParser(XElement parser)
    {
        _comment = Compile((string?)parser.Attribute("commentExpr"));
        if (parser.Element("classRange") is { } c && Compile((string?)c.Attribute("mainExpr")) is { } header)
            _blocks = new() { Header = header, Open = Compile((string?)c.Attribute("openSymbole")), Close = Compile((string?)c.Attribute("closeSymbole")), Name = Names(c.Element("className")), Functions = ReadRule(c.Element("function")) };
        _functions = ReadRule(parser.Element("function"));
    }
    static Rule? ReadRule(XElement? e) => Compile((string?)e?.Attribute("mainExpr")) is { } m ? new() { Match = m, Name = Names(e!.Element("functionName")), Owner = Names(e.Element("className")) } : null;
    static List<PcreRegex> Names(XElement? e) => [.. (e?.Elements() ?? []).Select(x => Compile((string?)x.Attribute("expr"))).OfType<PcreRegex>()];
    /// <summary>A rule that isn't valid is left out; the others still work.</summary>
    static PcreRegex? Compile(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return null;
        try { return new("(*ANYCRLF)" + RegexCompat.FromBoost(pattern), PcreOptions.MultiLine | PcreOptions.IgnoreCase | PcreOptions.DotAll | PcreOptions.Compiled | PcreOptions.UseOffsetLimit); } catch (Exception e) when (e is PcreException or ArgumentException) { return null; }
    }

    public static FunctionListParser? Load(string file)
    {
        // XML turns line breaks in attributes into spaces, but comments in "(?x)" expressions end at the line break.
        var xml = Regex.Replace(File.ReadAllText(file), "<!--.*?-->|\"[^\"]*\"|'[^']*'", m => m.Value.StartsWith("<!") ? "" : m.Value.ReplaceLineEndings("&#10;").Replace("\t", "&#9;"), RegexOptions.Singleline);
        return XDocument.Parse(xml).Descendants("parser").FirstOrDefault() is { } p ? new(p) : null;
    }

    /// <exception cref="OperationCanceledException">It was stopped. Rules can take very long for some texts.</exception>
    public List<FunctionNode> Parse(string text, CancellationToken stop = default)
    {
        var comments = new List<Span>(); if (_comment != null) for (int at = 0; at <= text.Length && Search(_comment, text, at, stop) is { Success: true } m; at = m.EndIndex > m.Index ? m.EndIndex : m.EndIndex + 1) if (m.Length > 0) comments.Add(new(m.Index, m.EndIndex));
        var root = new List<FunctionNode>(); var blocks = _blocks == null ? [] : FindBlocks(text, comments, stop);
        foreach (var b in blocks) root.Add(b.Node);
        if (_blocks?.Functions is { } inner)
        {
            int done = 0;   // blocks inside another one were searched with it
            foreach (var b in blocks) if (b.All.End > done) { foreach (var (f, _) in Find(inner, text, comments, Math.Max(done, b.All.Start), b.All.End, stop)) Innermost(blocks, f.Position)?.Node.Children.Add(f); done = b.All.End; }
        }
        if (_functions != null)
            foreach (var (f, owner) in Find(_functions, text, comments, 0, text.Length, stop))
            {
                if (_blocks?.Functions != null && Innermost(blocks, f.Position) != null) continue;
                if (owner == "") { root.Add(f); continue; }
                var c = root.FirstOrDefault(n => n.IsClass && n.Name == owner); if (c == null) root.Add(c = new(owner, f.Position, true)); c.Children.Add(f);
            }
        return [.. root.OrderBy(n => n.Position)];
    }

    List<Block> FindBlocks(string text, List<Span> comments, CancellationToken stop)
    {
        var found = new List<Block>();
        foreach (var m in Matches(_blocks!.Header, text, comments, 0, text.Length, m => Cut(_blocks!.Name, text, m) is var (name, at) ? at + name.Length : m.End, stop))
        {
            var (name, at) = Cut(_blocks.Name, text, m); if (name == "") continue;
            found.Add(new(new(m.Start, _blocks.Open != null && _blocks.Close != null ? BlockEnd(text, comments, m, stop) : m.End), new(name, at, true)));
        }
        return found;
    }

    /// <summary>Follows the opening and closing marks. The header can already hold the first opening mark.</summary>
    int BlockEnd(string text, List<Span> comments, Span header, CancellationToken stop)
    {
        int depth = 0, at = header.Start; bool opened = false; var none = new Span(text.Length + 1, text.Length + 1);
        Span? o = null, c = null;
        while (true)
        {
            if (o == null || o.Value.Start < at) o = Next(_blocks!.Open!, text, comments, at, stop) ?? none; if (c == null || c.Value.Start < at) c = Next(_blocks!.Close!, text, comments, at, stop); if (c == null) return text.Length;
            if (o is { } open && open.Start <= c.Value.Start && open != c) { depth++; opened = true; at = Math.Max(open.End, at + 1); continue; }
            at = Math.Max(c.Value.End, at + 1); if (!opened) { if (c.Value.Start < header.End) continue; return c.Value.End; }
            if (--depth == 0) { if (at < header.End) { opened = false; continue; } return c.Value.End; }
        }
    }
    /// <summary>Text decoded from UTF-8 has no broken characters. Checking that again for each match would read the whole text every time.</summary>
    static PcreMatch? Search(PcreRegex r, string text, int from, CancellationToken stop)
    {
        // One search can take very long by itself, so it goes piece by piece: a match has to begin in the piece but can end anywhere.
        while (true)
        {
            stop.ThrowIfCancellationRequested(); int last = Math.Min(text.Length, from + 1024); if (last < text.Length && char.IsLowSurrogate(text[last])) last++; var m = r.Match(text, from, PcreMatchOptions.NoUtfCheck, null, new() { OffsetLimit = (uint)last });
            if (m.Success) return m; if (last == text.Length) return null; from = last;
        }
    }
    static Span? Next(PcreRegex r, string text, List<Span> comments, int from, CancellationToken stop)
    {
        while (from <= text.Length && Search(r, text, from, stop) is { Success: true } m) { if (Covering(comments, m.Index) is { } c) from = c.End; else return new(m.Index, m.EndIndex); }
        return null;
    }

    static IEnumerable<(FunctionNode node, string owner)> Find(Rule rule, string text, List<Span> comments, int from, int to, CancellationToken stop)
    {
        foreach (var m in Matches(rule.Match, text, comments, from, to, m => m.End, stop))
        {
            var (name, at) = Cut(rule.Name, text, m); if (name != "") yield return (new(name, at, false), rule.Owner.Count == 0 ? "" : Cut(rule.Owner, text, m, true).name);
        }
    }

    /// <summary>The matches that begin in the range and outside comments. <paramref name="next"/> says where to go on after one.</summary>
    static IEnumerable<Span> Matches(PcreRegex r, string text, List<Span> comments, int from, int to, Func<Span, int> next, CancellationToken stop)
    {
        for (int at = from; at < to && Search(r, text, at, stop) is { Success: true } m && m.Index < to;)
        {
            // White space before a match can hold a comment, so what counts is where its text begins.
            int start = m.Index; while (start < m.EndIndex && char.IsWhiteSpace(text[start])) start++;
            if (Covering(comments, start) is { } c) { at = Math.Max(c.End, m.Index + 1); continue; }
            var found = new Span(m.Index, m.EndIndex); if (m.Length > 0) yield return found;
            at = Math.Max(m.Index + 1, m.Length > 0 ? next(found) : 0);
        }
    }
    static Span? Covering(List<Span> spans, int at)
    {
        int lo = 0, hi = spans.Count - 1; while (lo <= hi) { int mid = (lo + hi) / 2; if (spans[mid].Has(at)) return spans[mid]; if (spans[mid].Start > at) hi = mid - 1; else lo = mid + 1; }
        return null;
    }
    static Block? Innermost(List<Block> blocks, int at) => blocks.Where(b => b.All.Has(at)).MinBy(b => b.All.End - b.All.Start);

    /// <summary>Applies the name expressions one after the other. An expression that finds nothing gives no name when <paramref name="strict"/> is set, else it is skipped.</summary>
    static (string name, int at) Cut(List<PcreRegex> steps, string text, Span found, bool strict = false)
    {
        int at = found.Start, end = found.End, first = Math.Max(0, at - 200); if (first > 0 && char.IsLowSurrogate(text[first])) first++;   // a little text before the part, so "look behind" works
        foreach (var s in steps)
        {
            if (s.Match(text[first..end], at - first) is { Success: true, Length: > 0 } m) (at, end) = (first + m.Index, first + m.EndIndex); else if (strict) return ("", at);
        }
        while (at < end && char.IsWhiteSpace(text[at])) at++; while (end > at && char.IsWhiteSpace(text[end - 1])) end--;
        return (Regex.Replace(text[at..end], @"\s+", " "), at);
    }
}

/// <summary>Finds the rule file for a language. An "overrideMap.xml" next to the rules can name another file for a language.</summary>
public sealed class FunctionListCatalog(params string[] dirs)
{
    readonly Dictionary<string, FunctionListParser?> _loaded = new(StringComparer.OrdinalIgnoreCase); Dictionary<string, string>? _named;

    /// <summary>Languages by name, languages people defined as "udl:name". The first folder wins.</summary>
    Dictionary<string, string> Named()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in dirs.Select(d => Path.Combine(d, "overrideMap.xml")).Where(File.Exists))
            try
            {
                foreach (var a in XDocument.Load(f).Descendants("association"))
                {
                    if ((string?)a.Attribute("id") is not { Length: > 0 } id) continue; if (!id.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) id += ".xml";
                    if ((string?)a.Attribute("userDefinedLangName") is { Length: > 0 } u) map.TryAdd("udl:" + u, id); else if (int.TryParse((string?)a.Attribute("langID"), out int n) && NppImport.LanguageAt(n) is { } l) map.TryAdd(l, id);
                }
            }
            catch (System.Xml.XmlException) { }
        return map;
    }

    public FunctionListParser? For(LanguageInfo lang, string? udl)
    {
        _named ??= Named(); var own = (udl ?? lang.Name) + ".xml";
        foreach (var file in new[] { _named.GetValueOrDefault(udl != null ? "udl:" + udl : lang.Name), own }.OfType<string>())
        {
            if (!_loaded.TryGetValue(file, out var p))
            {
                try { p = dirs.Select(d => Path.Combine(d, file)).FirstOrDefault(File.Exists) is { } path ? FunctionListParser.Load(path) : null; } catch (Exception e) when (e is System.Xml.XmlException or IOException) { p = null; }
                _loaded[file] = p;
            }
            if (p != null) return p;
        }
        return null;
    }
}
