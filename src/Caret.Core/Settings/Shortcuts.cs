using System.Text.Json;
using System.Xml.Linq;
namespace Caret.Core;

public readonly record struct KeyCombo(bool Ctrl, bool Alt, bool Shift, int Key)
{
    public bool IsEmpty => Key == 0;
    public override string ToString() => Key == 0 ? "" : (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + KeyNames.Name(Key);
    /// <summary>Reads what ToString writes, such as "Ctrl+Shift+Page up".</summary>
    public static KeyCombo Parse(string s)
    {
        bool Take(string p) { if (!s.StartsWith(p, StringComparison.Ordinal)) return false; s = s[p.Length..]; return true; }
        bool c = Take("Ctrl+"), a = Take("Alt+"), h = Take("Shift+"); return new(c, a, h, KeyNames.All.FirstOrDefault(k => k.Value == s) is { Key: > 0 } k ? k.Key : throw new FormatException($"Unknown key: {s}"));
    }
}
public static class KeyNames
{
    static readonly Dictionary<int, string> N = new()
    {
        [8]="Backspace",[9]="Tab",[13]="Enter",[27]="Esc",[32]="Space",[33]="Page up",[34]="Page down",[35]="End",[36]="Home",[37]="Left",[38]="Up",[39]="Right",[40]="Down",[45]="INS",[46]="DEL",
        [0x6A]="Num *",[0x6B]="Num +",[0x6D]="Num -",[0x6E]="Num .",[0x6F]="Num /",[0xBA]=";",[0xBB]="=",[0xBC]=",",[0xBD]="-",[0xBE]=".",[0xBF]="/",[0xC0]="`",[0xDB]="[",[0xDC]="\\",[0xDD]="]",[0xDE]="'",[0xE2]="<>"
    };
    static KeyNames()
    {
        for (int i = 'A'; i <= 'Z'; i++) N[i] = ((char)i).ToString(); for (int i = '0'; i <= '9'; i++) N[i] = ((char)i).ToString();
        for (int i = 0; i < 10; i++) N[0x60 + i] = "Numpad " + i; for (int i = 1; i <= 24; i++) N[0x6F + i] = "F" + i;
    }
    public static string Name(int k) => N.GetValueOrDefault(k, $"VK {k}");
    public static IEnumerable<KeyValuePair<int, string>> All => N.OrderBy(k => k.Key);
}

public sealed record MacroStep(int Type, int Message, long WParam, long LParam, string SParam);   // 0 = lParam, 1 = sParam, 2 = menu command, 3 = saved search
public sealed class MacroDef { public string Name = ""; public string Folder = ""; public KeyCombo Key; public List<MacroStep> Steps = []; }
public sealed class RunCommand { public string Name = ""; public string Folder = ""; public KeyCombo Key; public string Command = ""; }
public sealed class SciBinding { public string Name = ""; public int Msg; public int MenuId; public List<KeyCombo> Keys = []; public List<KeyCombo> Defaults = []; }
public sealed class PluginShortcut { public string Module = ""; public int InternalId; public KeyCombo Key; }

/// <summary>Key map plus macros and run commands; persists as Notepad++ shortcuts.xml.</summary>
public sealed class ShortcutMap
{
    public sealed class MenuKey { public int Id; public List<KeyCombo> Keys = [], Defaults = []; }
    public Dictionary<int, MenuKey> Menu { get; } = []; public List<SciBinding> Editor { get; } = []; public List<MacroDef> Macros { get; } = []; public List<RunCommand> Commands { get; } = []; public List<PluginShortcut> Plugins { get; } = [];
    sealed record EditorRow(string Name, string Message, string[]? Keys, string? Command); sealed record Root(Dictionary<string, string[]> Commands, List<EditorRow> Editor);

    /// <summary>Starts with the default keys, from keys.json.</summary>
    public ShortcutMap(string defaultsJson)
    {
        var r = JsonSerializer.Deserialize<Root>(defaultsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var id in CommandId.ByName.Values) Menu[id] = new() { Id = id };
        foreach (var (name, keys) in r.Commands) { var k = Menu[CommandId.ByName[name]]; k.Keys = [.. keys.Select(KeyCombo.Parse)]; k.Defaults = [.. k.Keys]; }
        foreach (var e in r.Editor)
        {
            List<KeyCombo> keys = [.. (e.Keys ?? []).Select(KeyCombo.Parse)];
            Editor.Add(new() { Name = e.Name, Msg = (int)typeof(Sci).GetField(e.Message)!.GetRawConstantValue()!, MenuId = e.Command == null ? 0 : CommandId.ByName[e.Command], Keys = keys, Defaults = [.. keys] });
        }
    }
    static KeyCombo Combo(XElement e) => new((string?)e.Attribute("Ctrl") == "yes", (string?)e.Attribute("Alt") == "yes", (string?)e.Attribute("Shift") == "yes", (int?)e.Attribute("Key") ?? 0);
    static object[] Attrs(KeyCombo k) { static string Y(bool b) => b ? "yes" : "no"; return [new XAttribute("Ctrl", Y(k.Ctrl)), new XAttribute("Alt", Y(k.Alt)), new XAttribute("Shift", Y(k.Shift)), new XAttribute("Key", k.Key)]; }

    public void Load(string path)
    {
        var root = XDocument.Load(path).Root; if (root == null) return;
        var ics = (root.Element("InternalCommands")?.Elements("Shortcut") ?? []).Where(x => x.Attribute("id") != null).GroupBy(x => (int)x.Attribute("id")!);
        foreach (var g in ics) { if (!Menu.TryGetValue(g.Key, out var k)) Menu[g.Key] = k = new() { Id = g.Key }; k.Keys = [.. g.Select(Combo).Where(c => !c.IsEmpty).Distinct()]; }
        Macros.Clear(); Commands.Clear(); Plugins.Clear();
        foreach (var m in root.Element("Macros")?.Elements("Macro") ?? [])
            Macros.Add(new() { Name = (string?)m.Attribute("name") ?? "", Folder = (string?)m.Attribute("FolderName") ?? "", Key = Combo(m), Steps = [.. m.Elements("Action").Select(a => new MacroStep((int?)a.Attribute("type") ?? 0, (int?)a.Attribute("message") ?? 0, (long?)a.Attribute("wParam") ?? 0, (long?)a.Attribute("lParam") ?? 0, (string?)a.Attribute("sParam") ?? ""))] });
        foreach (var c in root.Element("UserDefinedCommands")?.Elements("Command") ?? []) Commands.Add(new() { Name = (string?)c.Attribute("name") ?? "", Folder = (string?)c.Attribute("FolderName") ?? "", Key = Combo(c), Command = c.Value });
        foreach (var c in root.Element("PluginCommands")?.Elements("PluginCommand") ?? []) Plugins.Add(new() { Module = (string?)c.Attribute("moduleName") ?? "", InternalId = (int?)c.Attribute("internalID") ?? 0, Key = Combo(c) });
        foreach (var s in root.Element("ScintillaKeys")?.Elements("ScintKey") ?? [])
            if ((int?)s.Attribute("ScintID") is { } id && Editor.FirstOrDefault(x => x.Msg == id) is { } b) b.Keys = [.. new[] { Combo(s) }.Concat(s.Elements("NextKey").Select(Combo)).Where(c => !c.IsEmpty)];
    }
    public void Save(string path)
    {
        static bool Same(List<KeyCombo> a, List<KeyCombo> b) => a.SequenceEqual(b);
        var root = new XElement("NotepadPlus",
            new XElement("InternalCommands", Menu.Values.Where(m => !Same(m.Keys, m.Defaults)).SelectMany(m => (m.Keys.Count == 0 ? [default(KeyCombo)] : m.Keys).Select(k => new XElement("Shortcut", new XAttribute("id", m.Id), Attrs(k))))),
            new XElement("Macros", Macros.Select(m => new XElement("Macro", new XAttribute("name", m.Name), Attrs(m.Key), m.Folder != "" ? new XAttribute("FolderName", m.Folder) : null, m.Steps.Select(a => new XElement("Action", new XAttribute("type", a.Type), new XAttribute("message", a.Message), new XAttribute("wParam", a.WParam), new XAttribute("lParam", a.LParam), new XAttribute("sParam", XmlSafe(a.SParam))))))),
            new XElement("UserDefinedCommands", Commands.Select(c => new XElement("Command", new XAttribute("name", c.Name), Attrs(c.Key), c.Folder != "" ? new XAttribute("FolderName", c.Folder) : null, c.Command))),
            new XElement("PluginCommands", Plugins.Select(c => new XElement("PluginCommand", new XAttribute("moduleName", c.Module), new XAttribute("internalID", c.InternalId), Attrs(c.Key)))),
            new XElement("ScintillaKeys", Editor.Where(e => !Same(e.Keys, e.Defaults)).Select(e => new XElement("ScintKey", new XAttribute("ScintID", e.Msg), new XAttribute("menuCmdID", e.MenuId), Attrs(e.Keys.FirstOrDefault()), e.Keys.Skip(1).Select(k => new XElement("NextKey", Attrs(k)))))));
        AtomicFile.Write(path, p => new XDocument(root).Save(p));
    }
    static string XmlSafe(string s) => string.Concat(s.Where(System.Xml.XmlConvert.IsXmlChar));
}

/// <summary>
/// A translation of Bracepad's texts. Bracepad comes in English; a file such as localization/german.json in the settings
/// folder adds a language: { "name": "Deutsch", "texts": { "Open…": "Öffnen…" } }. Texts it lacks stay in English.
/// </summary>
public sealed class Localization
{
    sealed record File_(string Name, Dictionary<string, string>? Texts);
    readonly Dictionary<string, string> _text = [];
    public static readonly Localization English = new();
    /// <summary>Drops the "&" of access keys, and the "(&F)" that some languages add for them.</summary>
    public static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\s*\(&\w\)|&(&)|&(?=\S)", "$1").Trim();
    static File_ Read(string file) => JsonSerializer.Deserialize<File_>(File.ReadAllText(file), new JsonSerializerOptions(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) ?? throw new JsonException("The file is empty.");
    public static Localization Load(string file)
    {
        var l = new Localization(); foreach (var (k, v) in Read(file).Texts ?? []) if (!string.IsNullOrWhiteSpace(v)) l._text[Plain(k)] = v;
        return l;
    }
    /// <summary>The translation of a menu text, with its access key, or the text itself.</summary>
    public string Menu(string english) => _text.GetValueOrDefault(Plain(english), english);
    /// <summary>The translation of a text in a window, or the text itself.</summary>
    public string Text(string english) => _text.TryGetValue(Plain(english), out var t) ? Plain(t) : english;
    /// <summary>The language files in a folder. Files that can't be read are left out.</summary>
    public static IEnumerable<(string Name, string File)> Available(string dir)
    {
        foreach (var f in Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json").Order().ToArray() : [])
        {
            string? n = null; try { n = Read(f).Name; } catch (Exception e) when (e is JsonException or IOException) { }
            if (!string.IsNullOrEmpty(n)) yield return (n, f);
        }
    }
}
