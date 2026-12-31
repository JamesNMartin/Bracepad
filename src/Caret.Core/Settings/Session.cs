using System.Xml.Linq;
namespace Caret.Core;

public sealed class SessionFile
{
    public string Path = "", Lang = "", BackupPath = ""; public int Encoding = -1; public long FirstLine, XOffset, Start, End; public int SelMode; public bool ReadOnly, Pinned, Rtl, Wrap, Renamed; public int TabColor = -1;
    public long OriginalTime; public List<int> Bookmarks = [], Folds = [];
}
/// <summary>Reads and writes Notepad++ session.xml.</summary>
public sealed class Session
{
    public int ActiveView; public List<SessionFile>[] Views = [[], []]; public int[] ActiveIndex = [0, 0]; public List<string> WorkspaceRoots = [];
    public IEnumerable<SessionFile> All => Views[0].Concat(Views[1]);
    /// <summary>
    /// The file in the backup folder that a session names, or null. Only its name counts: the text of a backup is loaded and
    /// the file is deleted later, which must not happen to files elsewhere.
    /// </summary>
    public static string? Backup(string saved, string folder)
    {
        var name = saved[(saved.LastIndexOfAny(['\\', '/']) + 1)..]; if (name.Trim(' ', '.') == "" || name.Contains(':')) return null;
        var path = Path.Combine(folder, name); return File.Exists(path) ? path : null;
    }
    static string YN(bool b) => b ? "yes" : "no";
    public void Save(string path)
    {
        var s = new XElement("Session", new XAttribute("activeView", ActiveView));
        for (int v = 0; v < 2; v++)
            s.Add(new XElement(v == 0 ? "mainView" : "subView", new XAttribute("activeIndex", ActiveIndex[v]), Views[v].Select(f => new XElement("File",
                new XAttribute("firstVisibleLine", f.FirstLine), new XAttribute("xOffset", f.XOffset), new XAttribute("startPos", f.Start), new XAttribute("endPos", f.End), new XAttribute("selMode", f.SelMode),
                new XAttribute("lang", f.Lang), new XAttribute("encoding", f.Encoding), new XAttribute("userReadOnly", YN(f.ReadOnly)), new XAttribute("filename", f.Path), new XAttribute("backupFilePath", f.BackupPath),
                new XAttribute("originalFileLastModifTimestamp", (int)(f.OriginalTime & 0xFFFFFFFF)), new XAttribute("originalFileLastModifTimestampHigh", (int)(f.OriginalTime >> 32)),
                new XAttribute("tabColourId", f.TabColor), new XAttribute("RTL", YN(f.Rtl)), new XAttribute("wordWrap", YN(f.Wrap)), new XAttribute("tabPinned", YN(f.Pinned)), f.Renamed ? new XAttribute("untitleTabRenamed", "yes") : null,
                f.Bookmarks.Select(b => new XElement("Mark", new XAttribute("line", b))), f.Folds.Select(b => new XElement("Fold", new XAttribute("line", b)))))));
        if (WorkspaceRoots.Count > 0) s.Add(new XElement("FileBrowser", WorkspaceRoots.Select(r => new XElement("root", new XAttribute("foldername", r)))));
        AtomicFile.Write(path, p => new XDocument(new XElement("NotepadPlus", s)).Save(p));
    }
    public static Session Load(string path)
    {
        var r = new Session(); var s = XDocument.Load(path).Descendants("Session").FirstOrDefault(); if (s == null) return r;
        static long L(XElement e, string a, long d = 0) => long.TryParse((string?)e.Attribute(a), out long v) ? v : d; static bool B(XElement e, string a) => (string?)e.Attribute(a) == "yes";
        r.ActiveView = (int)L(s, "activeView");
        for (int v = 0; v < 2; v++)
        {
            if (s.Element(v == 0 ? "mainView" : "subView") is not { } n) continue;
            r.ActiveIndex[v] = (int)L(n, "activeIndex");
            foreach (var f in n.Elements("File"))
                r.Views[v].Add(new()
                {
                    Path = (string?)f.Attribute("filename") ?? "", Lang = (string?)f.Attribute("lang") ?? "", BackupPath = (string?)f.Attribute("backupFilePath") ?? "", Encoding = (int)L(f, "encoding", -1), FirstLine = L(f, "firstVisibleLine"), XOffset = L(f, "xOffset"),
                    Start = L(f, "startPos"), End = L(f, "endPos"), SelMode = (int)L(f, "selMode"), ReadOnly = B(f, "userReadOnly"), Pinned = B(f, "tabPinned"), Rtl = B(f, "RTL"), Wrap = B(f, "wordWrap"), Renamed = B(f, "untitleTabRenamed"), TabColor = (int)L(f, "tabColourId", -1),
                    OriginalTime = (uint)L(f, "originalFileLastModifTimestamp") | L(f, "originalFileLastModifTimestampHigh") << 32,
                    Bookmarks = [.. f.Elements("Mark").Select(m => (int)L(m, "line"))], Folds = [.. f.Elements("Fold").Select(m => (int)L(m, "line"))]
                });
        }
        r.WorkspaceRoots = [.. s.Element("FileBrowser")?.Elements("root").Select(x => (string?)x.Attribute("foldername") ?? "").Where(x => x != "") ?? []];
        return r;
    }
}
public static class AtomicFile
{
    /// <summary>Writes to a temporary sibling first so an interrupted write never truncates the real file.</summary>
    public static void Write(string path, Action<string> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); var tmp = path + ".tmp"; write(tmp); File.Move(tmp, path, true);
    }
    public static void WriteText(string path, string text) => Write(path, p => File.WriteAllText(p, text));
}

/// <summary>Project panel workspace in Notepad++'s XML format.</summary>
public sealed class ProjectNode
{
    public enum Kind { Project, Folder, File }
    public Kind Type; public string Name = ""; public List<ProjectNode> Children = [];
    public static List<ProjectNode> Load(string file)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        ProjectNode N(XElement e) => e.Name.LocalName switch
        {
            "File" => new() { Type = Kind.File, Name = Path.GetFullPath(Path.Combine(dir, (string?)e.Attribute("name") ?? "")) },
            var n => new() { Type = n == "Project" ? Kind.Project : Kind.Folder, Name = (string?)e.Attribute("name") ?? "", Children = [.. e.Elements().Select(N)] }
        };
        return [.. XDocument.Load(file).Root?.Elements("Project").Select(N) ?? []];
    }
    public static void Save(string file, IEnumerable<ProjectNode> projects)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        XElement X(ProjectNode n) => n.Type == Kind.File ? new("File", new XAttribute("name", Path.GetRelativePath(dir, n.Name))) : new(n.Type.ToString(), new XAttribute("name", n.Name), n.Children.Select(X));
        AtomicFile.Write(file, p => new XDocument(new XElement("NotepadPlus", projects.Select(X))).Save(p));
    }
}
