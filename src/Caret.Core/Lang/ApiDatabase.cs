using System.Xml.Linq;
namespace Caret.Core;

public sealed record ApiOverload(string RetVal, string Description, string[] Params);
public sealed record ApiEntry(string Name, bool IsFunction, List<ApiOverload> Overloads);

/// <summary>Auto-completion and parameter hints from Notepad++'s autoCompletion/*.xml.</summary>
public sealed class ApiDatabase
{
    public bool IgnoreCase { get; private init; } public char Start { get; private init; } = '('; public char Stop { get; private init; } = ')'; public char Separator { get; private init; } = ','; public char Terminal { get; private init; } = ';';
    public string AdditionalWordChars { get; private init; } = ""; public List<ApiEntry> Entries { get; } = [];
    readonly Dictionary<string, ApiEntry> _by;
    ApiDatabase(bool ic) { IgnoreCase = ic; _by = new(ic ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal); }
    static readonly Dictionary<string, string> FileNames = new() { ["javascript.js"] = "javascript", ["coffeescript"] = "coffee", ["golang"] = "go", ["baanc"] = "BaanC" };
    public static ApiDatabase? Load(IEnumerable<string> dirs, string language)
    {
        var f = FileNames.GetValueOrDefault(language, language) + ".xml"; var p = dirs.Select(d => Path.Combine(d, f)).FirstOrDefault(File.Exists);
        if (p == null || XDocument.Load(p).Descendants("AutoComplete").FirstOrDefault() is not { } ac) return null;
        var e = ac.Element("Environment"); char C(string a, char d) => ((string?)e?.Attribute(a))?.FirstOrDefault() is { } c and not '\0' ? c : d;
        var db = new ApiDatabase((string?)e?.Attribute("ignoreCase") != "no") { Start = C("startFunc", '('), Stop = C("stopFunc", ')'), Separator = C("paramSeparator", ','), Terminal = C("terminal", ';'), AdditionalWordChars = (string?)e?.Attribute("additionalWordChar") ?? "" };
        foreach (var k in ac.Elements("KeyWord"))
        {
            if ((string?)k.Attribute("name") is not { Length: > 0 } n) continue;
            var x = new ApiEntry(n, (string?)k.Attribute("func") == "yes", [.. k.Elements("Overload").Select(o => new ApiOverload((string?)o.Attribute("retVal") ?? "", (string?)o.Attribute("descr") ?? "", [.. o.Elements("Param").Select(q => (string?)q.Attribute("name") ?? "")]))]);
            db.Entries.Add(x); db._by.TryAdd(n, x);
        }
        return db;
    }
    public ApiEntry? Find(string name) => _by.GetValueOrDefault(name);
}
