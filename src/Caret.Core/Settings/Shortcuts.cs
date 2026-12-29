using System.Text.Json;
using System.Xml.Linq;
namespace Caret.Core;

public readonly record struct KeyCombo(bool Ctrl, bool Alt, bool Shift, int Key)
{
    public bool IsEmpty => Key == 0;
    public override string ToString() => Key == 0 ? "" : (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + KeyNames.Name(Key);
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
    public sealed class MenuKey { public int Id; public string? Name; public List<KeyCombo> Keys = [], Defaults = []; }
    public Dictionary<int, MenuKey> Menu { get; } = []; public List<SciBinding> Editor { get; } = []; public List<MacroDef> Macros { get; } = []; public List<RunCommand> Commands { get; } = []; public List<PluginShortcut> Plugins { get; } = [];
    sealed record MenuRow(int Key, int Id, bool Ctrl, bool Alt, bool Shift, string? Name); sealed record SciRow(string Name, int Msg, bool Ctrl, bool Alt, bool Shift, int Key, int Menu); sealed record Root(List<MenuRow> Menu, List<SciRow> Scintilla);

    public ShortcutMap(string defaultsJson)
    {
        var r = JsonSerializer.Deserialize<Root>(defaultsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var m in r.Menu)
        {
            if (m.Id == 0) continue;
            if (!Menu.TryGetValue(m.Id, out var k)) Menu[m.Id] = k = new() { Id = m.Id, Name = m.Name };
            if (m.Key != 0) { var c = new KeyCombo(m.Ctrl, m.Alt, m.Shift, m.Key); k.Keys.Add(c); k.Defaults.Add(c); }
        }
        foreach (var s in r.Scintilla)
        {
            var c = new KeyCombo(s.Ctrl, s.Alt, s.Shift, s.Key);
            if (s.Name == "" && Editor.Count > 0) { if (s.Key != 0) { Editor[^1].Keys.Add(c); Editor[^1].Defaults.Add(c); } continue; }
            Editor.Add(new() { Name = s.Name, Msg = s.Msg, MenuId = s.Menu, Keys = s.Key != 0 ? [c] : [], Defaults = s.Key != 0 ? [c] : [] });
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

/// <summary>Menu translations from Notepad++'s nativeLang files.</summary>
public sealed class Localization
{
    readonly Dictionary<int, string> _cmd = []; readonly Dictionary<string, string> _menu = new(StringComparer.OrdinalIgnoreCase);
    public static readonly Localization English = new();
    readonly Dictionary<string, string> _text = [];
    static string Key(string s) => string.Join(' ', Plain(s).ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd(':', '.', '\u2026', ' ');
    /// <summary>Drops "&" access keys and the "(F)" that Asian translations add for them.</summary>
    public static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s, @"\s*\(&\w\)", "").Replace("&&", "\u0001"), @"&(?=\S)", "").Replace('\u0001', '&').Trim();
    /// <summary>Every text of a language file by its place in the file, which is the same in all languages.</summary>
    static IEnumerable<(string Place, string Text)> Texts(XDocument d)
    {
        IEnumerable<(string, string)> F(XElement e, string at)
        {
            foreach (var a in e.Attributes()) if (a.Name.LocalName is "value" or "message" or "name" || a.Name.LocalName.StartsWith("title")) yield return ($"{at}@{a.Name}", a.Value);
            foreach (var c in e.Elements()) foreach (var x in F(c, $"{at}/{c.Name}#{Id(c) ?? Nth(c)}")) yield return x;
        }
        static string? Id(XElement c) => new[] { "id", "CMID", "menuId", "subMenuId" }.Select(a => (string?)c.Attribute(a)).Where(v => v != null) is var ids && ids.Any() ? string.Concat(ids) : null;
        // Entries of a drop-down list have no id. They match by position, and only if both languages have the same number of them.
        static string Nth(XElement c) { int n = c.ElementsBeforeSelf(c.Name).Count(), all = n + 1 + c.ElementsAfterSelf(c.Name).Count(); return all == 1 ? "" : $"{n + 1} of {all}"; }
        var root = d.Descendants("Native-Langue").FirstOrDefault(); if (root == null) yield break; foreach (var part in new[] { "Dialog", "MiscStrings", "MessageBox" }.SelectMany(n => root.Elements(n)).Concat(root.Elements().Where(e => e.Name.LocalName is not ("Dialog" or "MiscStrings" or "MessageBox")))) foreach (var x in F(part, part.Name.LocalName)) yield return x;
    }
    /// <summary>Pairs the English file with another language, so Bracepad's own dialogs can look texts up by their English wording.</summary>
    public void Pair(string englishFile, string file)
    {
        var to = new Dictionary<string, string>(); foreach (var (p, t) in Texts(XDocument.Load(file))) to.TryAdd(p, t);
        // A short text such as "Enable" occurs in several places, not always translated alike; take the commonest.
        foreach (var g in Texts(XDocument.Load(englishFile)).Where(x => Key(x.Text) != "" && to.GetValueOrDefault(x.Place, "").Trim() != "").GroupBy(x => Key(x.Text), x => (English: x.Text, Other: Plain(to[x.Place]))))
            if (g.GroupBy(x => x.Other).MaxBy(v => v.Count())!.First() is var best && best.Other != best.English) _text.TryAdd(g.Key, best.Other.Replace("Notepad++", "Bracepad"));
    }
    /// <summary>The translation of a text in Bracepad's windows, or the text itself.</summary>
    public string Text(string english)
    {
        if (_text.Count == 0 || english.Length is 0 or > 400) return english; if (!_text.TryGetValue(Key(english), out var t) && !(UiAliases.Map.TryGetValue(english, out var a) && _text.TryGetValue(Key(a), out t))) return english;
        t = t.Trim(':', ' '); return english.EndsWith('\u2026') && !t.EndsWith('\u2026') ? t.TrimEnd('.') + "\u2026" : english.EndsWith('.') || t.EndsWith("...") ? t : t.TrimEnd('.');
    }
    public static Localization Load(string file)
    {
        var l = new Localization();
        foreach (var i in XDocument.Load(file).Descendants("Menu").Descendants("Item"))
        {
            if ((string?)i.Attribute("name") is not { } n) continue; n = n.Replace("Notepad++", "Bracepad");
            if ((int?)Num(i, "id") is { } id) l._cmd.TryAdd(id, n); else if (((string?)i.Attribute("menuId") ?? (string?)i.Attribute("subMenuId")) is { } k) l._menu.TryAdd(k, n);
        }
        return l;
    }
    static int? Num(XElement e, string a) => int.TryParse((string?)e.Attribute(a), out int v) ? v : null;
    public static IEnumerable<(string Name, string File)> Available(string dir)
    {
        foreach (var f in Directory.Exists(dir) ? Directory.GetFiles(dir, "*.xml") : [])
        {
            string? n = null;
            try { using var r = System.Xml.XmlReader.Create(f, new() { IgnoreComments = true }); while (r.Read()) if (r.NodeType == System.Xml.XmlNodeType.Element && r.Name == "Native-Langue") { n = r.GetAttribute("name"); break; } } catch (System.Xml.XmlException) { }
            if (n != null) yield return (n, f);
        }
    }
    public string Command(int id, string english) => _cmd.GetValueOrDefault(id, english);
    public string Menu(string? key, string english) => key != null && _menu.TryGetValue(key, out var v) ? v : english;
}
