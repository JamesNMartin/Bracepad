using System.Text.Json;
using System.Xml.Linq;
namespace Caret.Core;

public sealed class LanguageInfo
{
    public string Name { get; set; } = ""; public string Short { get; set; } = ""; public string Desc { get; set; } = ""; public string Type { get; set; } = "";
    public string Lexer { get; set; } = "null"; public int Menu { get; set; } public int Lists { get; set; } public int[]? Sub { get; set; } public Dictionary<string, string>? Props { get; set; }
    public int LangId { get; set; }
    public string[] Extensions { get; set; } = []; public string CommentLine { get; set; } = ""; public string CommentStart { get; set; } = ""; public string CommentEnd { get; set; } = "";
    public Dictionary<string, string> Keywords { get; } = [];
    public int TabSettings { get; set; } = -1;
}

public sealed class LanguageCatalog
{
    public static readonly string[] KeywordClasses = ["instre1", "instre2", "type1", "type2", "type3", "type4", "type5", "type6", "type7", "substyle1", "substyle2", "substyle3", "substyle4", "substyle5", "substyle6", "substyle7", "substyle8"];
    public List<LanguageInfo> All { get; } = [];
    readonly Dictionary<string, LanguageInfo> _byName = new(StringComparer.OrdinalIgnoreCase), _byExt = new(StringComparer.OrdinalIgnoreCase);
    public LanguageInfo Normal => _byName["normal"];

    public LanguageCatalog(string dataDir)
    {
        All = JsonSerializer.Deserialize<List<LanguageInfo>>(File.ReadAllText(Path.Combine(dataDir, "languages.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        for (int i = 0; i < All.Count; i++) { All[i].LangId = i; _byName.TryAdd(All[i].Name, All[i]); }
        // "javascript.js" is the standalone JavaScript language; langs.model.xml describes it under that name.
        foreach (var l in XDocument.Load(Path.Combine(dataDir, "langs.model.xml")).Descendants("Language"))
        {
            if (!_byName.TryGetValue((string?)l.Attribute("name") ?? "", out var li)) continue;
            li.Extensions = ((string?)l.Attribute("ext") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            li.CommentLine = (string?)l.Attribute("commentLine") ?? ""; li.CommentStart = (string?)l.Attribute("commentStart") ?? ""; li.CommentEnd = (string?)l.Attribute("commentEnd") ?? "";
            if (int.TryParse((string?)l.Attribute("tabSettings"), out int ts)) li.TabSettings = ts;
            foreach (var k in l.Elements("Keywords")) if ((string?)k.Attribute("name") is { } n) li.Keywords[n] = k.Value;
            foreach (var e in li.Extensions) _byExt.TryAdd(e, li);
        }
        // For HTML family pages every embedded language shares the hypertext lexer.
        foreach (var n in new[] { "php", "asp", "jsp" }) if (_byName.TryGetValue(n, out var x)) x.Lexer = "hypertext";
        if (_byName.TryGetValue("objc", out var oc)) oc.Lexer = "cpp";   // Lexilla has no separate Objective-C lexer
    }

    public LanguageInfo? ByName(string? n) => n != null && _byName.TryGetValue(n, out var l) ? l : null;
    public LanguageInfo? ByMenu(int id) => All.FirstOrDefault(l => l.Menu == id);

    static readonly Dictionary<string, string> SpecialNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["makefile"] = "makefile", ["gnumakefile"] = "makefile", ["CMakeLists.txt"] = "cmake", ["SConstruct"] = "python", ["SConscript"] = "python", ["wscript"] = "python",
        ["Rakefile"] = "ruby", ["Vagrantfile"] = "ruby", ["crontab"] = "bash", ["PKGBUILD"] = "bash", ["APKBUILD"] = "bash"
    };

    public LanguageInfo ForFile(string path, ReadOnlySpan<byte> head, Func<string, string?>? userExt = null)
    {
        var name = Path.GetFileName(path); var ext = Path.GetExtension(path).TrimStart('.');
        if (userExt?.Invoke(ext) is { } u && ByName(u) is { } ul) return ul;
        if (SpecialNames.TryGetValue(name, out var s)) return _byName[s];
        if (ext.Length > 0 && _byExt.TryGetValue(ext, out var l)) return l;
        return FromContent(head) ?? Normal;
    }

    public LanguageInfo? FromContent(ReadOnlySpan<byte> head)
    {
        var t = System.Text.Encoding.Latin1.GetString(head[..Math.Min(head.Length, 512)]).TrimStart('\uFEFF', '\u00EF', '\u00BB', '\u00BF', ' ', '\t', '\r', '\n');
        int e = t.AsSpan().IndexOfAny('\r', '\n'); var line = e < 0 ? t : t[..e];
        if (line.StartsWith("#!"))
        {
            foreach (var (k, n) in new[] { ("python", "python"), ("perl", "perl"), ("php", "php"), ("ruby", "ruby"), ("node", "javascript.js"), ("lua", "lua"), ("sh", "bash") }) if (line.Contains(k)) return ByName(n);
        }
        if (line.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase)) return ByName("xml");
        if (line.StartsWith("<?php", StringComparison.OrdinalIgnoreCase)) return ByName("php");
        if (line.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) || line.StartsWith("<html", StringComparison.OrdinalIgnoreCase)) return ByName("html");
        return null;
    }
}

// ---- themes (stylers.xml format) ---------------------------------------------------------------

public sealed class StyleDef
{
    public string Name = ""; public int Id; public uint? Fg, Bg; public string Font = ""; public int? FontStyle; public int? FontSize; public string? KeywordClass; public string UserKeywords = "";
    public bool Bold => (FontStyle & 1) != 0; public bool Italic => (FontStyle & 2) != 0; public bool Underline => (FontStyle & 4) != 0;
    public XElement? Source;
    public StyleDef Clone() => (StyleDef)MemberwiseClone();
    internal static StyleDef Read(XElement e) => new()
    {
        Name = (string?)e.Attribute("name") ?? "", Id = int.TryParse((string?)e.Attribute("styleID"), out int id) ? id : 0, Fg = Color(e, "fgColor"), Bg = Color(e, "bgColor"),
        Font = (string?)e.Attribute("fontName") ?? "", FontStyle = Int(e, "fontStyle"), FontSize = Int(e, "fontSize"), KeywordClass = (string?)e.Attribute("keywordClass"), UserKeywords = e.Value.Trim(), Source = e
    };
    static int? Int(XElement e, string a) => int.TryParse((string?)e.Attribute(a), out int v) ? v : null;
    static uint? Color(XElement e, string a) => uint.TryParse((string?)e.Attribute(a), System.Globalization.NumberStyles.HexNumber, null, out uint v) ? v : null;
    internal void Write()
    {
        if (Source == null) return;
        void Set(string a, string? v) { if (v != null || Source.Attribute(a) != null) Source.SetAttributeValue(a, v ?? ""); }
        Set("fgColor", Fg?.ToString("X6")); Set("bgColor", Bg?.ToString("X6"));
        if (Source.Attribute("fontName") != null || Font != "") Set("fontName", Font);
        Set("fontStyle", FontStyle?.ToString()); Set("fontSize", FontSize?.ToString());
        if (Source.Value.Trim() != UserKeywords) Source.Value = UserKeywords;
    }
}

public sealed class LexerStyles { public string Name = "", Desc = ""; public string UserExt = ""; public List<StyleDef> Styles = []; public XElement? Source; }

/// <summary>A Notepad++ theme file. Colours are 0xRRGGBB.</summary>
public sealed class ThemeFile
{
    public string Path { get; } public string Name { get; } readonly XDocument _doc;
    public List<LexerStyles> Lexers { get; } = []; public List<StyleDef> Globals { get; } = [];
    public ThemeFile(string path, string name)
    {
        Path = path; Name = name; _doc = XDocument.Load(path);
        foreach (var l in _doc.Descendants("LexerType"))
            Lexers.Add(new() { Name = (string?)l.Attribute("name") ?? "", Desc = (string?)l.Attribute("desc") ?? "", UserExt = (string?)l.Attribute("ext") ?? "", Source = l, Styles = [.. l.Elements("WordsStyle").Select(StyleDef.Read)] });
        Globals = [.. _doc.Descendants("WidgetStyle").Select(StyleDef.Read)];
    }
    public LexerStyles? Lexer(string name) => Lexers.FirstOrDefault(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    public StyleDef? Global(string name) => Globals.FirstOrDefault(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || Norm(g.Name) == Norm(name));
    static string Norm(string s) => s.ToLowerInvariant().Replace("colour", "color");
    public StyleDef Default => Global("Default Style") ?? new StyleDef { Fg = 0, Bg = 0xFFFFFF, Font = "Consolas", FontSize = 10 };
    public bool IsDark { get { uint b = Default.Bg ?? 0xFFFFFF; return ((b >> 16 & 255) * 299 + (b >> 8 & 255) * 587 + (b & 255) * 114) / 1000 < 128; } }
    public void Save(string path)
    {
        foreach (var l in Lexers) { l.Source?.SetAttributeValue("ext", l.UserExt); foreach (var s in l.Styles) s.Write(); }
        foreach (var g in Globals) { if (g.Source == null && _doc.Descendants("GlobalStyles").FirstOrDefault() is { } gs) { g.Source = new XElement("WidgetStyle", new XAttribute("name", g.Name), new XAttribute("styleID", g.Id)); gs.Add(g.Source); } g.Write(); }
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!); _doc.Save(path);
    }
    /// <summary>Adds languages and widget styles that an older theme lacks, taking them from the model theme.</summary>
    public void MergeMissing(ThemeFile model)
    {
        foreach (var g in model.Globals) if (Global(g.Name) == null) { var c = g.Clone(); c.Source = null; Globals.Add(c); }
    }
}
