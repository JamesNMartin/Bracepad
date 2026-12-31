using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Caret;

/// <summary>What a tree row shows. Public with plain properties so the template can bind to it.</summary>
public sealed partial class TreeEntry { public string Name { get; set; } = ""; public string Glyph { get; set; } = ""; public string Tip { get; set; } = ""; public double Opacity { get; set; } = 1; public string? Path; public object? Tag; public override string ToString() => Name; }

static class Trees
{
    static DataTemplate? _t;
    public static DataTemplate Template => _t ??= (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <TreeViewItem AutomationProperties.Name="{Binding Content.Name}" ToolTipService.ToolTip="{Binding Content.Tip}" MinHeight="26">
            <StackPanel Orientation="Horizontal" Spacing="8" Opacity="{Binding Content.Opacity}"><FontIcon Glyph="{Binding Content.Glyph}" FontSize="13" /><TextBlock Text="{Binding Content.Name}" VerticalAlignment="Center" /></StackPanel>
          </TreeViewItem>
        </DataTemplate>
        """);
    public static TreeView Make() => new() { ItemTemplate = Template, CanDragItems = false, AllowDrop = false, CanReorderItems = false, SelectionMode = TreeViewSelectionMode.Single, HorizontalAlignment = HorizontalAlignment.Stretch };
    public static TreeEntry Of(TreeViewNode n) => (TreeEntry)n.Content;
    public static TreeViewNode? NodeAt(TreeView t, object source) { for (var o = source as DependencyObject; o != null; o = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(o)) if (o is TreeViewItem i) return t.NodeFromContainer(i); return null; }
    public static IEnumerable<TreeViewNode> All(IEnumerable<TreeViewNode> l) { foreach (var n in l) { yield return n; foreach (var c in All(n.Children)) yield return c; } }
    /// <summary>Replaces an entry; assigning Content again is what refreshes the row.</summary>
    public static void Refresh(TreeViewNode n) { var c = n.Content; n.Content = null; n.Content = c; }
    public static Grid Frame(FrameworkElement bar, FrameworkElement body) { var g = new Grid(); g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); bar.Margin = new(6, 0, 6, 4); Grid.SetRow(body, 1); g.Children.Add(bar); g.Children.Add(body); return g; }
}

public sealed class WorkspacePanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "FileBrowser"; public override string Title => "Folder workspace"; public override string Glyph => "\uE8B7"; public override int CommandId => Caret.Core.CommandId.WorkspacePanel;
    readonly TreeView _t = Trees.Make(); readonly List<string> _roots = []; readonly Dictionary<string, FileSystemWatcher> _watch = new(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> _dirty = new(StringComparer.OrdinalIgnoreCase); DispatcherQueueTimer? _timer; readonly TextBlock _empty = Ui_.Text("Drop a folder here, or right-click to add one.", "Subtle");
    public IReadOnlyList<string> Roots => _roots;
    protected override FrameworkElement Build()
    {
        _empty.Margin = new(12); _empty.VerticalAlignment = VerticalAlignment.Top; _empty.Visibility = _roots.Count == 0 ? Visibility.Visible : Visibility.Collapsed; var body = new Grid { Background = Ui_.Brush(0, 0) }; body.Children.Add(_t); body.Children.Add(_empty);
        _t.Expanding += (_, a) => { if (a.Node.HasUnrealizedChildren) Fill(a.Node); }; _t.DoubleTapped += (_, e) => { if (Trees.NodeAt(_t, e.OriginalSource) is { } n) OpenNode(n); }; _t.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter && _t.SelectedNode is { } n && !IsDir(n)) { e.Handled = true; OpenNode(n); } };
        body.ContextRequested += (_, e) => { e.Handled = true; var n = Trees.NodeAt(_t, e.OriginalSource); if (n != null) _t.SelectedNode = n; var m = Menu(n); if (e.TryGetPosition(body, out var p)) m.ShowAt(body, p); else m.ShowAt(body); };
        var bar = Ui_.Row(2, Ui_.Icon("\uE710", "Add folder", () => _ = App.Run(AddDialogAsync)), Ui_.Icon("\uE8D7", "Locate current file", Locate), Ui_.Icon("\uE72C", "Refresh", () => { foreach (var n in _t.RootNodes.ToArray()) Rescan(n); }), Ui_.Icon("\uE70E", "Collapse all", () => { foreach (var n in Trees.All(_t.RootNodes).ToArray()) n.IsExpanded = false; })); return Trees.Frame(bar, body);
    }
    async Task AddDialogAsync() { if (await Main.PickFolderAsync() is { } f) Add(f); }
    static bool IsDir(TreeViewNode n) => Trees.Of(n).Tag is true; void OpenNode(TreeViewNode n) { if (IsDir(n)) return; _ = App.Run(async () => await Main.OpenAsync([Trees.Of(n).Path!])); }
    public void Add(string dir) { AddQuiet(dir); Main.Dock.Show(this); }
    public void AddQuiet(string dir)
    {
        dir = System.IO.Path.GetFullPath(dir); if (dir.Length > 3) dir = dir.TrimEnd('\\'); if (_roots.Contains(dir, StringComparer.OrdinalIgnoreCase)) return; _roots.Add(dir); _t.RootNodes.Add(Node(dir, true, dir)); _empty.Visibility = Visibility.Collapsed; Persist();
        try { var w = new FileSystemWatcher(dir) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName, InternalBufferSize = 64 << 10 }; void Hit(string p) => Main.DispatcherQueue.TryEnqueue(() => { _dirty.Add(System.IO.Path.GetDirectoryName(p) ?? p); Later(); }); w.Created += (_, e) => Hit(e.FullPath); w.Deleted += (_, e) => Hit(e.FullPath); w.Renamed += (_, e) => { Hit(e.FullPath); Hit(e.OldFullPath); }; w.Error += (_, _) => Hit(System.IO.Path.Combine(dir, "x")); w.EnableRaisingEvents = true; _watch[dir] = w; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { App.Log($"Watching {dir}: {e.Message}"); }   // some network drives can't be watched; Refresh still works
    }
    void Later() { if (_timer == null) { _timer = Main.DispatcherQueue.CreateTimer(); _timer.IsRepeating = false; _timer.Interval = TimeSpan.FromMilliseconds(300); _timer.Tick += (_, _) => { var d = _dirty.ToArray(); _dirty.Clear(); foreach (var n in Trees.All(_t.RootNodes).Where(n => IsDir(n) && d.Contains(Trees.Of(n).Path, StringComparer.OrdinalIgnoreCase)).ToArray()) Rescan(n); }; } _timer.Start(); }
    void Persist() { App.Settings.WorkspaceFolders = [.. _roots]; }
    static TreeViewNode Node(string path, bool dir, string? name = null) => new() { Content = new TreeEntry { Name = name == null ? System.IO.Path.GetFileName(path) : System.IO.Path.GetFileName(name) is { Length: > 0 } n ? n : name, Glyph = dir ? "\uE8B7" : "\uE8A5", Path = path, Tip = path, Tag = dir }, HasUnrealizedChildren = dir };
    static List<(string path, bool dir)> List(string dir) { try { var d = new DirectoryInfo(dir); return [.. d.EnumerateFileSystemInfos().Where(i => !i.Attributes.HasFlag(FileAttributes.Hidden | FileAttributes.System) && (App.Settings.WorkspaceSymlinks || i is not DirectoryInfo || i.LinkTarget == null)).OrderByDescending(i => i is DirectoryInfo).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => (i.FullName, i is DirectoryInfo))]; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; } }
    static void Fill(TreeViewNode n) { n.Children.Clear(); foreach (var (p, d) in List(Trees.Of(n).Path!)) n.Children.Add(Node(p, d)); n.HasUnrealizedChildren = false; }
    /// <summary>Applies additions and removals in place, so expanded folders stay expanded.</summary>
    void Rescan(TreeViewNode n)
    {
        if (n.HasUnrealizedChildren) return; var now = List(Trees.Of(n).Path!); var want = now.Select(x => x.path).ToHashSet(StringComparer.Ordinal); foreach (var c in n.Children.Where(c => !want.Contains(Trees.Of(c).Path!)).ToArray()) n.Children.Remove(c);
        for (int i = 0; i < now.Count; i++) if (i >= n.Children.Count || Trees.Of(n.Children[i]).Path != now[i].path) n.Children.Insert(i, Node(now[i].path, now[i].dir)); foreach (var c in n.Children.Where(IsDir).ToArray()) Rescan(c);
    }
    public void Locate()
    {
        if (Main.Doc.IsUntitled) { Main.Flash("Save the document first."); return; } var path = Main.Doc.Path; var node = _t.RootNodes.Where(r => path.StartsWith(Trees.Of(r).Path!.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).MaxBy(r => Trees.Of(r).Path!.Length); if (node == null) { Main.Flash("The current file is not in any workspace folder."); return; }
        while (true) { if (node.HasUnrealizedChildren) Fill(node); node.IsExpanded = true; var next = node.Children.FirstOrDefault(c => { var p = Trees.Of(c).Path!; return p.Equals(path, StringComparison.OrdinalIgnoreCase) || IsDir(c) && path.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase); }); if (next == null) return; if (!IsDir(next)) { _t.SelectedNode = next; Main.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => (_t.ContainerFromNode(next) as UIElement)?.StartBringIntoView()); return; } node = next; }
    }
    void RemoveRoot(TreeViewNode n) { var p = Trees.Of(n).Path!; _roots.Remove(p); if (_watch.Remove(p, out var w)) w.Dispose(); _t.RootNodes.Remove(n); if (_roots.Count == 0) _empty.Visibility = Visibility.Visible; Persist(); }
    MenuFlyout Menu(TreeViewNode? n)
    {
        var m = new MenuFlyout(); void A(string t, Action a) => m.Items.Add(Ui_.Item(t, a)); void Sep() => m.Items.Add(new MenuFlyoutSeparator());
        if (n == null) { A("Add folder…", () => _ = App.Run(AddDialogAsync)); A("Remove all", () => { foreach (var r in _t.RootNodes.ToArray()) RemoveRoot(r); }); return m; } var p = Trees.Of(n).Path!; bool dir = IsDir(n), root = n.Depth == 0; var folder = dir ? p : System.IO.Path.GetDirectoryName(p)!;
        if (!dir) { A("Open", () => OpenNode(n)); A("Run by system", () => _ = App.Run(() => Main.OpenBySystemAsync(p))); Sep(); } if (root) { A("Remove", () => RemoveRoot(n)); Sep(); }
        A("Copy path", () => Main.Clip(p)); A("Copy file name", () => Main.Clip(System.IO.Path.GetFileName(p))); Sep(); if (dir) A("Find in Files…", () => { Main.OpenFind(2); Main.FindDialog!.OpenInFolder(p); }); A("Explorer here", () => MainWindow.Launch("explorer.exe", dir ? $"\"{p}\"" : $"/select,\"{p}\"")); A("CMD here", () => MainWindow.LaunchIn("cmd.exe", folder)); A("PowerShell here", () => MainWindow.LaunchIn("powershell.exe", folder)); return m;
    }
}

/// <summary>Project panel: a hand-made tree of projects, folders and files, saved in Notepad++'s workspace format.</summary>
public sealed class ProjectPanel(MainWindow main, int n) : CaretPanel(main)
{
    public override string Id => "Project" + n; public override string Title => "Project Panel " + n; public override string Glyph => "\uE8F1"; public override int CommandId => Caret.Core.CommandId.Project1 + n - 1;
    readonly TreeView _t = Trees.Make(); List<ProjectNode> _model = []; string? _file; bool _dirty, _loaded; readonly TextBlock _name = Ui_.Styled("Workspace", "Subtle"); static AppSettings S => App.Settings;
    protected override FrameworkElement Build()
    {
        _t.CanDragItems = _t.AllowDrop = _t.CanReorderItems = true; _t.DragItemsCompleted += (_, _) => FromTree(); _t.DoubleTapped += (_, e) => { if (Trees.NodeAt(_t, e.OriginalSource) is { } x) OpenNode(x); }; _t.KeyDown += (_, e) => { if (_t.SelectedNode is not { } x) return; if (e.Key == Windows.System.VirtualKey.Enter && M(x).Type == ProjectNode.Kind.File) { e.Handled = true; OpenNode(x); } else if (e.Key == Windows.System.VirtualKey.Delete) { e.Handled = true; Remove(x); } else if (e.Key == Windows.System.VirtualKey.F2) { e.Handled = true; _ = App.Run(() => RenameAsync(x)); } };
        var body = new Grid { Background = Ui_.Brush(0, 0) }; body.Children.Add(_t); body.ContextRequested += (_, e) => { e.Handled = true; var x = Trees.NodeAt(_t, e.OriginalSource); if (x != null) _t.SelectedNode = x; var m = x == null ? WorkspaceMenu() : Menu(x); if (e.TryGetPosition(body, out var p)) m.ShowAt(body, p); else m.ShowAt(body); };
        var btn = new DropDownButton { Content = Ui_.L("Workspace"), Style = null, Padding = new(8, 3, 8, 4), Flyout = WorkspaceMenu() }; _name.VerticalAlignment = VerticalAlignment.Center; _name.TextTrimming = TextTrimming.CharacterEllipsis; _name.TextWrapping = TextWrapping.NoWrap; if (!_loaded) { _loaded = true; if (S.ProjectFiles.GetValueOrDefault(Id) is { } f && File.Exists(f)) TryLoad(f); else if (_model.Count == 0) { _model.Add(new() { Name = "Project" }); Show(); } } Label(); return Trees.Frame(Ui_.Cols("auto,*", 8, btn, _name), body);
    }
    static ProjectNode M(TreeViewNode x) => (ProjectNode)Trees.Of(x).Tag!;
    static TreeViewNode Make(ProjectNode p) { bool file = p.Type == ProjectNode.Kind.File, miss = file && !File.Exists(p.Name); var x = new TreeViewNode { Content = new TreeEntry { Name = file ? System.IO.Path.GetFileName(p.Name) : p.Name, Glyph = p.Type switch { ProjectNode.Kind.Project => "\uE8F1", ProjectNode.Kind.Folder => "\uE8B7", _ => miss ? "\uE783" : "\uE8A5" }, Tip = file ? p.Name + (miss ? " (missing)" : "") : p.Name, Opacity = miss ? .55 : 1, Tag = p }, IsExpanded = p.Type == ProjectNode.Kind.Project }; foreach (var c in p.Children) x.Children.Add(Make(c)); return x; }
    void Show() { _t.RootNodes.Clear(); foreach (var p in _model) _t.RootNodes.Add(Make(p)); Label(); } void Label() => _name.Text = (_file == null ? "Not saved" : System.IO.Path.GetFileName(_file)) + (_dirty ? " *" : ""); void Touch() { _dirty = true; Label(); }
    /// <summary>Rebuilds the model after a drag. Files can't hold children and only projects may sit at the top, so misplaced items move next to where they were dropped.</summary>
    void FromTree()
    {
        ProjectNode Read(TreeViewNode x) { var p = M(x); p.Children = []; foreach (var c in x.Children) { var q = Read(c); if (q.Type == ProjectNode.Kind.Project) q.Type = ProjectNode.Kind.Folder; p.Children.Add(q); if (q.Type == ProjectNode.Kind.File && q.Children.Count > 0) { p.Children.AddRange(q.Children); q.Children = []; } } return p; }
        var top = _t.RootNodes.Select(Read).ToList(); var ok = new List<ProjectNode>(); foreach (var p in top) if (p.Type == ProjectNode.Kind.Folder) { p.Type = ProjectNode.Kind.Project; ok.Add(p); } else if (p.Type == ProjectNode.Kind.File) { if (ok.Count == 0) ok.Add(new() { Name = "Project" }); ok[^1].Children.Add(p); ok[^1].Children.AddRange(p.Children); p.Children = []; } else ok.Add(p); _model = ok; Show(); Touch();
    }
    bool TryLoad(string f) { try { _model = ProjectNode.Load(f); _file = System.IO.Path.GetFullPath(f); _dirty = false; S.ProjectFiles[Id] = _file; Show(); return true; } catch (Exception e) when (e is IOException or System.Xml.XmlException or UnauthorizedAccessException) { _ = Main.InfoAsync(Title, $"\"{f}\" could not be read as a workspace.\n\n{e.Message}"); return false; } }
    public void Open(string f) { _loaded = true; TryLoad(f); }
    public IEnumerable<string> Files() { _ = View; IEnumerable<string> F(IEnumerable<ProjectNode> l) => l.SelectMany(p => p.Type == ProjectNode.Kind.File ? [p.Name] : F(p.Children)); return F(_model); }
    async Task<bool> KeepAsync() { if (!_dirty) return true; var r = await Main.DialogAsync(Title, "Save the changes to this workspace?", "Save", "Don't save"); if (r == ContentDialogResult.Primary) return await SaveAsync(false); return r == ContentDialogResult.Secondary; }
    /// <summary>Asked on exit; false keeps the program open.</summary>
    public Task<bool> CanCloseAsync() => KeepAsync();
    async Task<bool> SaveAsync(bool pick, bool copy = false) { var f = pick || _file == null ? await Main.PickSaveAsync(_file ?? "workspace" + (S.WorkspaceExtension != "" ? "." + S.WorkspaceExtension.TrimStart('.') : ".xml"), null) : _file; if (f == null) return false; try { ProjectNode.Save(f, _model); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { await Main.InfoAsync(Title, e.Message); return false; } if (!copy) { _file = f; _dirty = false; S.ProjectFiles[Id] = f; Label(); } return true; }
    MenuFlyout WorkspaceMenu()
    {
        var m = new MenuFlyout(); void A(string t, Func<Task> a) => m.Items.Add(Ui_.Item(t, () => _ = App.Run(a))); A("New workspace", async () => { if (!await KeepAsync()) return; _file = null; _model = [new() { Name = "Project" }]; _dirty = false; S.ProjectFiles.Remove(Id); Show(); }); A("Open workspace…", async () => { if (await KeepAsync() && await Main.PickOpenAsync(false, [".xml", "*"]) is [var f, ..]) TryLoad(f); }); A("Reload workspace", async () => { if (_file != null && (!_dirty || await Main.ConfirmAsync(Title, "Reload the workspace and lose the changes?", "Reload"))) TryLoad(_file); }); A("Save", () => SaveAsync(false)); A("Save as…", () => SaveAsync(true)); A("Save a copy as…", () => SaveAsync(true, true)); m.Items.Add(new MenuFlyoutSeparator());
        A("Add new project", async () => { if (await Main.PromptAsync("New project", "Name", "Project") is { Length: > 0 } s) { _model.Add(new() { Name = s }); Show(); Touch(); } }); m.Items.Add(Ui_.Item("Find in projects…", () => Main.OpenFind(3))); return m;
    }
    List<ProjectNode> Siblings(TreeViewNode x) => x.Depth == 0 ? _model : M(x.Parent).Children;
    void Remove(TreeViewNode x) { Siblings(x).Remove(M(x)); (x.Depth == 0 ? _t.RootNodes : x.Parent.Children).Remove(x); Touch(); }
    void Move(TreeViewNode x, int d) { var l = Siblings(x); var m = M(x); int i = l.IndexOf(m), j = i + d; if (j < 0 || j >= l.Count) return; l.RemoveAt(i); l.Insert(j, m); var c = x.Depth == 0 ? _t.RootNodes : x.Parent.Children; bool e = x.IsExpanded; c.RemoveAt(i); c.Insert(j, x); x.IsExpanded = e; _t.SelectedNode = x; Touch(); }
    async Task RenameAsync(TreeViewNode x) { var m = M(x); bool file = m.Type == ProjectNode.Kind.File; if (await Main.PromptAsync(file ? "Modify file path" : "Rename", file ? "Path" : "Name", m.Name, "OK", v => v == "" ? "Enter a name." : null) is not { } s) return; m.Name = s; var e = Trees.Of(Make(m)); x.Content = e; Touch(); }
    void OpenNode(TreeViewNode x) { if (M(x) is { Type: ProjectNode.Kind.File } m) _ = App.Run(async () => await Main.OpenAsync([m.Name])); }
    void AddTo(TreeViewNode x, IEnumerable<ProjectNode> l) { foreach (var p in l) { M(x).Children.Add(p); x.Children.Add(Make(p)); } x.IsExpanded = true; Touch(); }
    static ProjectNode FromDir(string d, int depth = 0) { var p = new ProjectNode { Type = ProjectNode.Kind.Folder, Name = System.IO.Path.GetFileName(d.TrimEnd('\\')) }; try { if (depth < 32) foreach (var s in Directory.GetDirectories(d).Order()) if (!File.GetAttributes(s).HasFlag(FileAttributes.ReparsePoint)) p.Children.Add(FromDir(s, depth + 1)); foreach (var f in Directory.GetFiles(d).Order()) p.Children.Add(new() { Type = ProjectNode.Kind.File, Name = f }); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e.Message); } return p; }
    MenuFlyout Menu(TreeViewNode x)
    {
        var m = new MenuFlyout(); void A(string t, Func<Task> a) => m.Items.Add(Ui_.Item(t, () => _ = App.Run(a))); void B(string t, Action a) => m.Items.Add(Ui_.Item(t, a)); var p = M(x);
        if (p.Type == ProjectNode.Kind.File) { B("Open", () => OpenNode(x)); A("Modify file path…", () => RenameAsync(x)); }
        else { A("Add folder…", async () => { if (await Main.PromptAsync("New folder", "Name", "Folder") is { Length: > 0 } s) AddTo(x, [new() { Type = ProjectNode.Kind.Folder, Name = s }]); }); A("Add files…", async () => AddTo(x, (await Main.PickOpenAsync(true)).Select(f => new ProjectNode { Type = ProjectNode.Kind.File, Name = f }))); A("Add files from directory…", async () => { if (await Main.PickFolderAsync() is { } d) { var t = await Task.Run(() => FromDir(d)); AddTo(x, [t]); } }); m.Items.Add(new MenuFlyoutSeparator()); A("Rename…", () => RenameAsync(x)); }
        B("Remove", () => Remove(x)); m.Items.Add(new MenuFlyoutSeparator()); B("Move up", () => Move(x, -1)); B("Move down", () => Move(x, 1)); return m;
    }
}

public sealed class FunctionPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "Functions"; public override string Title => "Function List"; public override string Glyph => "\uE943"; public override string DefaultSide => "Right"; public override int CommandId => Caret.Core.CommandId.FunctionList;
    readonly TreeView _t = Trees.Make(); readonly TextBox _filter = new() { PlaceholderText = Ui_.L("Filter") }; readonly TextBlock _empty = Ui_.Styled("", "Subtle"); DispatcherQueueTimer? _timer; List<FunctionNode> _nodes = []; int _gen; CancellationTokenSource? _parsing; bool _sort = App.Settings.FunctionListSort, _follow; (int id, long ver)? _for;
    protected override FrameworkElement Build()
    {
        _filter.TextChanged += (_, _) => Render(); _t.ItemInvoked += (_, e) => { if (e.InvokedItem is TreeViewNode n) Go(n); }; _empty.Margin = new(12); var body = new Grid(); body.Children.Add(_t); body.Children.Add(_empty); _empty.VerticalAlignment = VerticalAlignment.Top; var sort = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton { Content = new FontIcon { Glyph = "\uE8CB", FontSize = 12 }, IsChecked = _sort, Padding = new(7, 6, 7, 6), VerticalAlignment = VerticalAlignment.Center }; ToolTipService.SetToolTip(sort, "Sort by name"); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(sort, "Sort by name"); sort.Click += (_, _) => { _sort = App.Settings.FunctionListSort = sort.IsChecked == true; Render(); };
        return Trees.Frame(Ui_.Cols("*,auto,auto", 4, _filter, sort, Ui_.Icon("\uE72C", "Reload", () => { _for = null; Parse(); })), body);
    }
    void Go(TreeViewNode n) { if (Trees.Of(n).Tag is not FunctionNode f || f.Position < 0) return; var v = Main.Active; long p = v.ByteOf(Math.Min(f.Position, v.Text().Text.Length)); _follow = false; v.Ed.SelectAndShow(p, p); v.FocusEditor(); }
    public override void Shown() => Parse(); public override void DocActivated() { if (IsVisible) Parse(); }
    public override void TextChanged(DocBuffer d) { if (!IsVisible || d != Main.Active.Current) return; Wait(700); } void Wait(int ms) { if (_timer == null) { _timer = Main.DispatcherQueue.CreateTimer(); _timer.IsRepeating = false; _timer.Tick += (_, _) => { if (_follow) { _follow = false; Follow(); } else Parse(); }; } _timer.Stop(); _timer.Interval = TimeSpan.FromMilliseconds(ms); _timer.Start(); }
    public override void CaretMoved() { if (IsVisible && _for?.id == Main.Active.Current?.Id && _for?.ver == Main.Active.Current?.Version) { _follow = true; Wait(150); } }
    async void Parse()
    {
        if (Main.Active.Current is not { } d) return; if (_for == (d.Id, d.Version)) return; int g = ++_gen; _parsing?.Cancel(); var p = App.Functions.For(d.Lang, d.Udl?.Name); if (p == null || d.Large) { _nodes = []; _for = (d.Id, d.Version); _empty.Text = d.Large ? "The function list is off for large files." : "This language has no function list."; Render(); return; }
        var t = Main.Active.Text().Text; var ver = d.Version; using var stop = _parsing = new(TimeSpan.FromSeconds(5)); try { var r = await Task.Run(() => p.Parse(t, stop.Token)); if (g != _gen) return; _nodes = r; _for = (d.Id, ver); _empty.Text = r.Count == 0 ? "No functions found." : ""; Render(); Follow(); } catch (OperationCanceledException) { if (g == _gen) { _nodes = []; _for = (d.Id, ver); _empty.Text = "Finding the functions of this file takes too long."; Render(); } } catch (Exception e) { App.Log("Function list: " + e); if (g == _gen) { _nodes = []; _empty.Text = "The function list could not be read."; Render(); } } finally { if (_parsing == stop) _parsing = null; }
    }
    void Render()
    {
        var q = _filter.Text.Trim(); _t.RootNodes.Clear(); IEnumerable<FunctionNode> O(IEnumerable<FunctionNode> l) => _sort ? l.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase) : l;
        TreeViewNode? Make(FunctionNode f, bool keep) { bool hit = keep || q == "" || f.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase); var kids = O(f.Children).Select(c => Make(c, hit && q != "")).Where(c => c != null).ToList(); if (!hit && kids.Count == 0) return null; var n = new TreeViewNode { Content = new TreeEntry { Name = f.Name, Tip = f.Name, Glyph = f.IsClass ? "\uE8F1" : "\uE943", Tag = f }, IsExpanded = true }; foreach (var k in kids) n.Children.Add(k!); return n; }
        foreach (var f in O(_nodes)) if (Make(f, false) is { } n) _t.RootNodes.Add(n); _empty.Visibility = _t.RootNodes.Count == 0 ? Visibility.Visible : Visibility.Collapsed; if (_nodes.Count > 0 && _t.RootNodes.Count == 0) _empty.Text = "Nothing matches the filter.";
    }
    void Follow() { if (Main.Active.Current is not { } d || _for?.id != d.Id) return; int at = Main.Active.CharOf(Main.Ed.Pos); var n = Trees.All(_t.RootNodes).Where(x => Trees.Of(x).Tag is FunctionNode f && f.Position >= 0 && f.Position <= at + 1).MaxBy(x => ((FunctionNode)Trees.Of(x).Tag!).Position); if (n != null && n != _t.SelectedNode) { _t.SelectedNode = n; (_t.ContainerFromNode(n) as UIElement)?.StartBringIntoView(new() { AnimationDesired = false }); } }
}
