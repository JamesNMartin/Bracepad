using Caret.Core;
using static Caret.Core.Cmd;
namespace Caret;

public sealed partial class MainWindow
{
    readonly Dictionary<string, CaretPanel> _panels = []; internal CaretPanel Panel(string id) => _panels[id]; public WorkspacePanel Workspace { get; private set; } = null!; public ResultsPanel Results { get; private set; } = null!; ProjectPanel[] _projects = [];
    void RegisterPanels()
    {
        Workspace = new(this); Results = new(this); _projects = [new(this, 1), new(this, 2), new(this, 3)]; foreach (var p in new CaretPanel[] { Workspace, Results, new FunctionPanel(this), new DocListPanel(this), new ClipboardPanel(this), new CharPanel(this), new MapPanel(this) }.Concat(_projects)) { _panels[p.Id] = p; if (p.CommandId != 0) On(p.CommandId, () => Dock.Toggle(p), () => Dock.IsShown(p)); }
        foreach (var (id, key) in new[] { (IDM_VIEW_SWITCHTO_PROJECT_PANEL_1, "Project1"), (IDM_VIEW_SWITCHTO_PROJECT_PANEL_2, "Project2"), (IDM_VIEW_SWITCHTO_PROJECT_PANEL_3, "Project3"), (IDM_VIEW_SWITCHTO_FILEBROWSER, "FileBrowser"), (IDM_VIEW_SWITCHTO_FUNC_LIST, "Functions"), (IDM_VIEW_SWITCHTO_DOCLIST, "DocList") }) On(id, () => { Dock.Show(_panels[key]); _panels[key].FocusContent(); });
        Dock.Changed += () => { if (_started) { UpdateMenuState(); App.SaveSettings(); } };
    }
    public IEnumerable<string> ProjectFiles(int i) => _projects[i].Files();
    public static void Launch(string exe, string args) => Shell(exe, args); public static void LaunchIn(string exe, string dir) => ShellIn(exe, dir);
    async Task<bool> ProjectsMayCloseAsync() { foreach (var p in _projects) if (!await p.CanCloseAsync()) return false; return true; }
}
