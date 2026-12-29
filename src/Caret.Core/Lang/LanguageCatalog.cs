using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
namespace Caret.Core;

/// <summary>A language as Data/languages.json describes it. tools/languages.py writes that file.</summary>
public sealed class LanguageInfo
{
    public string Name { get; init; } = ""; public string Label { get; init; } = ""; public string Lexer { get; init; } = "null"; public int Command { get; init; }
    public string[] Extensions { get; init; } = []; public string LineComment { get; init; } = ""; public string[] BlockComment { get; init; } = [];
    public string CommentStart => BlockComment.ElementAtOrDefault(0) ?? ""; public string CommentEnd => BlockComment.ElementAtOrDefault(1) ?? "";
    /// <summary>Keyword lists in the order in which the lexer takes them.</summary>
    [JsonPropertyName("keywords")] public string[] Lists { get; init; } = [];
    /// <summary>The base style that takes the user's own word lists, and how many lists there are.</summary>
    public int[]? WordStyles { get; init; }
    public int Tab { get; init; } public bool Spaces { get; init; } public string WordCharacters { get; init; } = ""; public Dictionary<string, string> Properties { get; init; } = [];

    static readonly string[] General = ["instre1", "instre2", "type1", "type2", "type3", "type4", "type5", "type6", "type7"], CLike = ["instre1", "type1", "type2", "instre2"];
    /// <summary>The class names that theme files give to the keyword lists.</summary>
    public string[] ListClasses => Lexer == "cpp" ? CLike : General;
    /// <summary>The words of a keyword class, or nothing.</summary>
    public string Words(string listClass) => Array.IndexOf(ListClasses, listClass) is >= 0 and var i && i < Lists.Length ? Lists[i] : "";
}

public sealed class LanguageCatalog
{
    public List<LanguageInfo> All { get; }
    readonly Dictionary<string, LanguageInfo> _byName = new(StringComparer.OrdinalIgnoreCase), _byExt = new(StringComparer.OrdinalIgnoreCase);
    public LanguageInfo Normal => _byName["normal"];

    public LanguageCatalog(string dataDir)
    {
        All = JsonSerializer.Deserialize<List<LanguageInfo>>(File.ReadAllText(Path.Combine(dataDir, "languages.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var l in All) { _byName.TryAdd(l.Name, l); foreach (var e in l.Extensions) _byExt.TryAdd(e, l); }
    }

    public LanguageInfo? ByName(string? n) => n != null && _byName.TryGetValue(n, out var l) ? l : null;
    public LanguageInfo? ByMenu(int id) => All.FirstOrDefault(l => l.Command == id);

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

/// <summary>A theme file in the format of Notepad++, so people can bring their own. Colours are 0xRRGGBB.</summary>
public sealed class ThemeFile
{
    public string Path { get; } public string Name { get; } readonly XDocument _doc;
    public List<LexerStyles> Lexers { get; } = []; public List<StyleDef> Globals { get; } = [];
    public ThemeFile(string path, string name) : this(XDocument.Load(path), path, name) { }
    internal ThemeFile(XDocument doc, string path, string name)
    {
        Path = path; Name = name; _doc = doc;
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
