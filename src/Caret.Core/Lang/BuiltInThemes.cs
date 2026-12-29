using System.Text.Json;
using System.Xml.Linq;
namespace Caret.Core;

/// <summary>
/// The themes that come with Bracepad. Data/styles.json says what part each style of a lexer plays (a string, a comment),
/// and Data/themes.json gives those parts their colours. tools/styles.py writes both files.
/// </summary>
public sealed class BuiltInThemes
{
    sealed record Part(List<JsonElement[]> Styles, int Own = 0, string Label = "");
    sealed record Palette(string Name, Dictionary<string, string> Colours, Dictionary<string, string>? Roles = null);
    sealed record File_(string Font, int Size, Dictionary<string, string> Roles, Dictionary<string, string[]> Parts, List<Palette> Themes);
    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    readonly Dictionary<string, Part> _lexers; readonly File_ _file; readonly LanguageCatalog _languages;
    public BuiltInThemes(string dataDir, LanguageCatalog languages)
    {
        _languages = languages; _lexers = JsonSerializer.Deserialize<Dictionary<string, Part>>(File.ReadAllText(Path.Combine(dataDir, "styles.json")), Web)!;
        _file = JsonSerializer.Deserialize<File_>(File.ReadAllText(Path.Combine(dataDir, "themes.json")), Web)!;
    }
    public IEnumerable<string> Names => _file.Themes.Select(t => t.Name);

    public ThemeFile? Create(string name)
    {
        if (_file.Themes.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } theme) return null;
        string Role(string r) => theme.Colours[theme.Roles?.GetValueOrDefault(r) ?? _file.Roles[r]];
        XElement Style(string text, int id, string role, string? words)
        {
            // A role can name a back colour after a slash and bold text at the end: ansi1/ansi4+bold.
            bool bold = role.EndsWith("+bold"); var colours = role.Replace("+bold", "").Split('/'); int look = bold || role is "heading" or "strong" ? 1 : role == "emphasis" ? 2 : 0;
            return new("WordsStyle", new XAttribute("name", text), new XAttribute("styleID", id), new XAttribute("fgColor", Role(colours[0])), new XAttribute("bgColor", colours.Length > 1 ? Role(colours[1]) : theme.Colours["page"]),
                new XAttribute("fontName", ""), new XAttribute("fontStyle", look), new XAttribute("fontSize", ""), words == null ? null : new XAttribute("keywordClass", words));
        }
        XElement Lexer(string id, string label, Part p) => new("LexerType", new XAttribute("name", id), new XAttribute("desc", label), new XAttribute("ext", ""),
            p.Styles.Select(s => Style(s[0].GetString()!, s[1].GetInt32(), s[2].GetString()!, s.Length > 3 ? s[3].GetString() : null)), Enumerable.Range(1, p.Own).Select(i => Style("Own words " + i, 0, "own" + i, "substyle" + i)));

        var lexers = new List<XElement>();
        foreach (var l in _languages.All) if (_lexers.TryGetValue(l.Lexer == "hypertext" || l.Name == "javascript" ? "hypertext." + l.Name : l.Lexer, out var part)) lexers.Add(Lexer(l.Name, l.Label, part));
        lexers.AddRange(_lexers.Where(x => x.Value.Label is { Length: > 0 }).Select(x => Lexer(x.Key, x.Value.Label, x.Value)));
        var parts = _file.Parts.Select(p => new XElement("WidgetStyle", new XAttribute("name", p.Key), new XAttribute("styleID", 0), p.Value[0] == "" ? null : new XAttribute("fgColor", theme.Colours[p.Value[0]]), p.Value[1] == "" ? null : new XAttribute("bgColor", theme.Colours[p.Value[1]]),
            p.Key is "Default Style" or "Global override" ? new object[] { new XAttribute("fontName", _file.Font), new XAttribute("fontStyle", 0), new XAttribute("fontSize", _file.Size) } : p.Key == "Brace highlight style" ? [new XAttribute("fontStyle", 1)] : null));
        return new(new XDocument(new XElement("NotepadPlus", new XElement("LexerStyles", lexers), new XElement("GlobalStyles", parts))), "", theme.Name);
    }
}
