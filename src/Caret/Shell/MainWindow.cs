using System.Text;
using System.Text.Json;
using Caret.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class MainWindow : CaretWindow
{
    static AppSettings S => App.Settings;
    readonly MenuBar _menu = new() { HorizontalAlignment = HorizontalAlignment.Left }; readonly StackPanel _tools = new() { Orientation = Orientation.Horizontal, Spacing = 2, Padding = new(6, 0, 6, 4) }; readonly ScrollViewer _toolHost; readonly Grid _status = new() { Height = 28, Padding = new(4, 0, 4, 0) }; readonly Grid _layout = new(), _split = new(); SplitterBar _splitBar = null!; readonly StackPanel _bars = new();
    public EditorView[] Views { get; } public EditorView Active { get; private set; } public DockHost Dock { get; } SciEditor _worker = null!;
    public SciEditor Ed => Active.Ed; public DocBuffer Doc => Active.Current!; public bool DistractionFree { get; private set; } bool _postIt, _fullScreen, _started, _closing;
    readonly Dictionary<int, Func<Task>> _cmd = []; readonly Dictionary<int, Func<bool>> _check = [], _enabled = []; readonly List<(int id, MenuFlyoutItem item)> _items = []; readonly Dictionary<int, List<Button>> _toolButtons = []; readonly Dictionary<KeyCombo, int> _keys = []; readonly Dictionary<int, Action> _dynamic = [];
    public IReadOnlyDictionary<int, Func<Task>> Commands => _cmd;

    public MainWindow() : base("Bracepad", S.WindowWidth, S.WindowHeight)
    {
        Views = [new(this, 0), new(this, 1)]; Active = Views[0]; BuildSplit(); Dock = new(_split); _toolHost = new ScrollViewer { Content = _tools, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) _layout.RowDefinitions.Add(new() { Height = h });
        void Add(FrameworkElement e, int row) { Grid.SetRow(e, row); _layout.Children.Add(e); }
        var dockPad = new Border { Child = Dock, Padding = new(6, 0, 6, 0) }; Add(_menu, 0); Add(_toolHost, 1); Add(dockPad, 2); Add(_bars, 3); Add(_status, 4);
        _worker = new(); _worker.Control.Width = _worker.Control.Height = 1; _worker.Control.Opacity = 0; _worker.Control.IsHitTestVisible = false; _worker.Control.IsTabStop = false; _worker.Control.HorizontalAlignment = HorizontalAlignment.Left; _worker.Control.VerticalAlignment = VerticalAlignment.Bottom; Add(_worker.Control, 4);
        SetContent(_layout); RegisterFile(); RegisterEdit(); RegisterSearch(); RegisterView(); RegisterTools(); RegisterPanels(); BuildStatus();
        Root.PreviewKeyDown += OnPreviewKey; Root.PreviewKeyUp += OnPreviewKeyUp; Root.AllowDrop = true; Root.DragOver += (_, e) => { if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy; }; Root.Drop += async (_, e) => { if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) await App.Run(() => OpenDroppedAsync(e.DataView)); };
        Root.ActualThemeChanged += (_, _) => AppearanceChanged(); new Windows.UI.ViewManagement.UISettings().ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(() => { if (S.Theme == ThemeMode.System) ApplyAppearanceToAll(); });
        AppWindow.Closing += async (_, e) => { e.Cancel = true; if (S.CloseToTray && !_closing) { MinimizeToTray(); return; } await App.Run(() => ExitAsync()); };
        AppWindow.Changed += (_, e) => { if (e.DidPresenterChange || e.DidSizeChange) { TrackBounds(); if (S.MinimizeToTray && Presenter?.State == OverlappedPresenterState.Minimized) MinimizeToTray(); } if (e.DidPositionChange) TrackBounds(); };
        Activated += (_, e) => { if (e.WindowActivationState != WindowActivationState.Deactivated) OnWindowActivated(); };
    }

    // ---- start-up --------------------------------------------------------------------------------
    public void Start()
    {
        var a = App.Args; RestoreBounds(a); RebuildMenu(); BuildToolbar(); ApplyLayout(); LoadPlugins(); RebuildMenu(); Activate(); if (S.Maximized && !a.SystemTray) Presenter?.Maximize();
        Root.Loaded += async (_, _) => await App.Run(async () =>
        {
            if (_started) return; _started = true; LayOutEditors(); AppearanceChanged(); await RestoreAsync(a); if (S.PanelsInOtherInstances || App.FirstInstance && !a.NoSession && !a.MultiInstance) foreach (var p in S.OpenPanels.ToArray()) if (_panels.TryGetValue(p, out var x)) Dock.Show(x);
            if (Views.All(v => v.Docs.Count == 0)) NewDoc(); else if (S.OpenNewOnStartup && a.Files.Count == 0) NewDoc();
            StartTimers(); _ = Program.ListenAsync(c => DispatcherQueue.TryEnqueue(() => _ = App.Run(async () => { Show(); await OpenArgsAsync(c); }))); Active.FocusEditor(); UpdateAll(); NotifyPlugins(p => p.Ready());
            if (a.SystemTray) MinimizeToTray(); if (a.AlwaysOnTop) Execute(CommandId.AlwaysOnTop); if (S.LoadError != null) await InfoAsync("Settings", S.LoadError); if (App.KeysError != null) await InfoAsync("Shortcuts", App.KeysError);
            if (a.Help) await InfoAsync("Command line arguments", CommandLine.HelpText); if (a.LoadingTime) await InfoAsync("Loading time", $"{Program.Clock.Elapsed.TotalSeconds:0.00} seconds"); if (a.QuickPrint) { await PrintAsync(false); await ExitAsync(); return; } GhostType(a); _ = Task.Run(DeleteOldUpdates); if (S.AutoUpdateCheck && Feed != "") _ = App.Run(() => CheckUpdateAsync(true));
        });
    }
    /// <summary>Gives every editor one layout pass while visible. The control only gets its scroll bars then, and scrolling it without them crashes the process (ChangeScrollPos in the control doesn't check).</summary>
    void LayOutEditors() { foreach (var v in Views) v.Visibility = Visibility.Visible; Root.UpdateLayout(); ArrangeViews(); }
    void RestoreBounds(CommandLine a)
    {
        if (a.X is { } x && a.Y is { } y) { AppWindow.Move(new(x, y)); return; } if (double.IsNaN(S.WindowX)) return;
        var r = new Windows.Graphics.RectInt32((int)S.WindowX, (int)S.WindowY, (int)(S.WindowWidth * Scale), (int)(S.WindowHeight * Scale)); var w = DisplayArea.GetFromRect(r, DisplayAreaFallback.Nearest).WorkArea;
        r.Width = Math.Min(r.Width, w.Width); r.Height = Math.Min(r.Height, w.Height); r.X = Math.Clamp(r.X, w.X, w.X + w.Width - r.Width); r.Y = Math.Clamp(r.Y, w.Y, w.Y + w.Height - r.Height); AppWindow.MoveAndResize(r);
    }
    void TrackBounds()
    {
        if (!_started || _fullScreen || _postIt || Presenter is not { } p) return; if (p.State == OverlappedPresenterState.Maximized) S.Maximized = true;
        else if (p.State == OverlappedPresenterState.Restored) { S.Maximized = false; S.WindowX = AppWindow.Position.X; S.WindowY = AppWindow.Position.Y; S.WindowWidth = AppWindow.Size.Width / Scale; S.WindowHeight = AppWindow.Size.Height / Scale; }
    }

    // ---- split -------------------------------------------------------------------------------------
    void BuildSplit()
    {
        void Make() { _split.Children.Clear(); _split.RowDefinitions.Clear(); _split.ColumnDefinitions.Clear(); foreach (var v in Views) { Grid.SetRow(v, 0); Grid.SetColumn(v, 0); }
            bool two = Views.All(v => v.Docs.Count > 0), h = S.SplitHorizontal; foreach (var v in Views) v.Visibility = v.Docs.Count > 0 || !two && v == Views[0] && Views[1].Docs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (two)
            {
                GridLength A = new(S.SplitRatio, GridUnitType.Star), B = new(1 - S.SplitRatio, GridUnitType.Star); if (h) { _split.RowDefinitions.Add(new() { Height = A }); _split.RowDefinitions.Add(new() { Height = GridLength.Auto }); _split.RowDefinitions.Add(new() { Height = B }); } else { _split.ColumnDefinitions.Add(new() { Width = A }); _split.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); _split.ColumnDefinitions.Add(new() { Width = B }); }
                _splitBar = new(!h); _splitBar.Dragged += d => { double t = h ? _split.ActualHeight : _split.ActualWidth; if (t < 100) return; S.SplitRatio = Math.Clamp(S.SplitRatio + d / t, .1, .9); if (h) { _split.RowDefinitions[0].Height = new(S.SplitRatio, GridUnitType.Star); _split.RowDefinitions[2].Height = new(1 - S.SplitRatio, GridUnitType.Star); } else { _split.ColumnDefinitions[0].Width = new(S.SplitRatio, GridUnitType.Star); _split.ColumnDefinitions[2].Width = new(1 - S.SplitRatio, GridUnitType.Star); } };
                _splitBar.ContextRequested += (_, e) => { var f = new MenuFlyout(); f.Items.Add(Ui_.Item(h ? "Side by side" : "One above the other", () => { S.SplitHorizontal = !S.SplitHorizontal; ArrangeViews(); })); f.Items.Add(Ui_.Item("Even split", () => { S.SplitRatio = .5; ArrangeViews(); })); f.ShowAt(_splitBar); };
                if (h) { Grid.SetRow(_splitBar, 1); Grid.SetRow(Views[1], 2); } else { Grid.SetColumn(_splitBar, 1); Grid.SetColumn(Views[1], 2); } _split.Children.Add(Views[0]); _split.Children.Add(_splitBar); _split.Children.Add(Views[1]);
            }
            else { foreach (var v in Views) _split.Children.Add(v); } }
        _arrange = Make; Make();
    }
    Action _arrange = null!; bool _two; void ArrangeViews() { _two = Views.All(v => v.Docs.Count > 0); _arrange(); }
    public EditorView Other(EditorView v) => Views[1 - v.Index]; public bool TwoViews => Views.All(v => v.Docs.Count > 0);

    // ---- commands ----------------------------------------------------------------------------------
    void On(int id, Action a, Func<bool>? check = null, Func<bool>? enabled = null) => On(id, () => { a(); return Task.CompletedTask; }, check, enabled);
    void On(int id, Func<Task> a, Func<bool>? check = null, Func<bool>? enabled = null) { _cmd[id] = a; if (check != null) _check[id] = check; if (enabled != null) _enabled[id] = enabled; }
    /// <summary>Which menu items are ticked right now, and the status text; the UI tests compare them.</summary>
    internal string CheckStates() => string.Join(',', _check.Where(c => c.Value()).Select(c => c.Key)); internal string FlashText { get => _flash.Text; set => _flash.Text = value; } internal bool IsEnabled(int id) => !_enabled.TryGetValue(id, out var e) || e(); internal bool IncrementalOpen => _inc != null;
    public void Execute(int id) => _ = ExecuteAsync(id);
    public async Task ExecuteAsync(int id)
    {
        if (_dynamic.TryGetValue(id, out var d)) { d(); UpdateMenuState(); return; } if (!_cmd.TryGetValue(id, out var f)) { Flash($"Command {id} is not available."); return; } if (_enabled.TryGetValue(id, out var en) && !en()) return;
        if (_recording && id is not (CommandId.StartRecording or CommandId.StopRecording)) { _macro.Add(new(2, 0, id, 0, "")); _suppressRecord++; try { await App.Run(f); } finally { _suppressRecord--; } } else await App.Run(f);
        if (!IsClosed) UpdateMenuState();
    }
    void OnPreviewKey(object s, KeyRoutedEventArgs e)
    {
        bool D(Windows.System.VirtualKey k) => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        var c = new KeyCombo(D(Windows.System.VirtualKey.Control), D(Windows.System.VirtualKey.Menu), D(Windows.System.VirtualKey.Shift), (int)e.Key);
        if (c is { Ctrl: true, Alt: false, Key: 9 } && S.DocSwitcher) { e.Handled = true; Switcher(c.Shift); return; }
        if (c is { Ctrl: false, Alt: false, Shift: false, Key: 27 }) { if (Escape()) { e.Handled = true; return; } }
        bool text = e.OriginalSource is TextBox or RichEditBox or AutoSuggestBox or PasswordBox || FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox; if (c.Ctrl && c.Alt && c.Key is >= 'A' and <= 'Z' or >= '0' and <= '9' && c.Ctrl && c.Alt && D(Windows.System.VirtualKey.RightMenu)) return;   // AltGr types characters
        if (!_keys.TryGetValue(c, out int id)) return; if (text && (!c.Ctrl && !c.Alt && c.Key < 0x70 || c is { Ctrl: true, Alt: false } && c.Key is 'C' or 'V' or 'X' or 'Z' or 'Y' or 'A' or 0x25 or 0x27 or 0x2D or 0x2E or 8 && c.Ctrl)) return;
        e.Handled = true; Execute(id);
    }
    public void RebuildKeys()
    {
        _keys.Clear(); foreach (var m in App.Keys.Menu.Values) foreach (var k in m.Keys) if (_cmd.ContainsKey(m.Id)) _keys.TryAdd(k, m.Id);
        foreach (var b in App.Keys.Editor) if (b.MenuId != 0 && _cmd.ContainsKey(b.MenuId)) foreach (var k in b.Keys) _keys.TryAdd(k, b.MenuId);   // e.g. Shift+Del is also Cut
        foreach (var (id, key) in _dynamicKeys) _keys.TryAdd(key, id);
    }
    readonly List<(int id, KeyCombo key)> _dynamicKeys = [];

    // ---- menu --------------------------------------------------------------------------------------
    sealed class MenuNode { public string? Text { get; set; } public string? Key { get; set; } public int Id; public List<MenuNode>? Items { get; set; } public bool Sep => Text == null; }
    static List<MenuNode>? _def; static List<MenuNode> Def => _def ??= [.. System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(System.IO.Path.Combine(AppPaths.Data, "menu.json")))!.AsArray().SelectMany(n => ReadMenu(n!))];
    /// <summary>One entry of menu.json: "-", a command, a submenu, or a place that is filled from the lists of languages or character sets.</summary>
    static IEnumerable<MenuNode> ReadMenu(System.Text.Json.Nodes.JsonNode n)
    {
        static MenuNode Sub(string text, IEnumerable<MenuNode> items) => new() { Text = text, Items = [.. items] };
        if (n is System.Text.Json.Nodes.JsonValue) return [new()];
        if ((string?)n["fill"] == "charsets") return CharacterSets.All.GroupBy(c => c.Group).OrderBy(g => g.Key).Select(g => Sub(g.Key, g.Select(c => new MenuNode { Text = c.Name, Id = c.CommandId })));
        if ((string?)n["fill"] == "languages") return [new() { Text = "", Key = "languages" }];
        var m = new MenuNode { Text = (string)n["text"]!, Key = (string?)n["key"] }; if (n["command"] is { } c) m.Id = CommandId.ByName[(string)c!]; else m.Items = [.. n["items"]!.AsArray().SelectMany(x => ReadMenu(x!))]; return [m];
    }
    /// <summary>The languages of the menu, plain text first; in submenus by first letter if the user prefers that.</summary>
    static IEnumerable<MenuNode> LanguageNodes(bool byLetter)
    {
        static MenuNode Of(LanguageInfo l) => new() { Text = l.Label.Replace("&", "&&"), Id = l.Command }; var all = App.Languages.All.Where(l => l.Command != 0 && l != App.Languages.Normal).OrderBy(l => l.Label, StringComparer.OrdinalIgnoreCase);
        return new[] { Of(App.Languages.Normal), new() }.Concat(byLetter ? all.GroupBy(l => char.ToUpperInvariant(l.Label[0])).Select(g => new MenuNode { Text = $"&{g.Key}", Items = [.. g.Select(Of)] }) : all.Select(Of));
    }
    static IEnumerable<MenuNode> Expand(IEnumerable<MenuNode> nodes, bool byLetter = false) => nodes.SelectMany(n => n.Key == "languages" ? LanguageNodes(byLetter) : [n]);
    static (string text, string? key) Label(string t) { var sb = new StringBuilder(); string? k = null; for (int i = 0; i < t.Length; i++) { if (t[i] == '&' && i + 1 < t.Length) { if (t[i + 1] == '&') { sb.Append('&'); i++; } else k ??= char.ToUpperInvariant(t[i + 1]).ToString(); } else sb.Append(t[i]); } return (sb.ToString().Split('\t')[0], k); }
    public static string CommandText(int id) { MenuNode? F(IEnumerable<MenuNode> l) { foreach (var n in Expand(l)) { if (n.Id == id && !n.Sep) return n; if (n.Items != null && F(n.Items) is { } x) return x; } return null; } return Label(App.Loc.Menu(F(Def)?.Text ?? OutsideMenu.GetValueOrDefault(id) ?? CommandId.ByName.FirstOrDefault(k => k.Value == id).Key ?? id.ToString())).text; }
    static readonly Dictionary<int, string> OutsideMenu = new() { [CommandId.ReopenClosed] = "Reopen the last closed file", [CommandId.OpenAllRecent] = "Open all recent files", [CommandId.ClearRecent] = "Clear the list of recent files", [CommandId.ManagePlugins] = "Manage plugins…", [CommandId.EditMacros] = "Edit macros…", [CommandId.EditRunCommands] = "Edit run commands…" };
    public static IEnumerable<(string Path, int Id)> AllMenuCommands() { IEnumerable<(string, int)> F(IEnumerable<MenuNode> l, string p) { foreach (var n in Expand(l)) if (n.Items != null) { foreach (var x in F(n.Items, p + Label(App.Loc.Menu(n.Text!)).text + " › ")) yield return x; } else if (n.Id != 0) yield return (p + Label(App.Loc.Menu(n.Text!)).text, n.Id); } return F(Def, ""); }
    string KeyText(int id) => App.Keys.Menu.TryGetValue(id, out var k) && k.Keys.Count > 0 ? k.Keys[0].ToString() : _dynamicKeys.FirstOrDefault(d => d.id == id) is { id: not 0 } dk ? dk.key.ToString() : "";
    MenuFlyoutItem Leaf(int id, string text)
    {
        var (t, a) = Label(text); MenuFlyoutItem m = _check.ContainsKey(id) ? new ToggleMenuFlyoutItem() : new MenuFlyoutItem(); m.Text = t; if (a != null) m.AccessKey = a; m.KeyboardAcceleratorTextOverride = KeyText(id); m.Click += (_, _) => { Execute(id); }; _items.Add((id, m)); return m;
    }
    void Fill(IList<MenuFlyoutItemBase> into, IEnumerable<MenuNode> nodes)
    {
        foreach (var n in Expand(nodes, S.CompactLanguageMenu))
        {
            if (n.Sep) { if (into.Count > 0 && into[^1] is not MenuFlyoutSeparator) into.Add(new MenuFlyoutSeparator()); }
            else if (n.Items != null) { var (t, a) = Label(App.Loc.Menu(n.Text!)); var sub = new MenuFlyoutSubItem { Text = t }; if (a != null) sub.AccessKey = a; Fill(sub.Items, n.Items); if (sub.Items.Count > 0) into.Add(sub); }
            else if (n.Id is >= 46000 and < 47000 && App.Languages.ByMenu(n.Id) is { } l && S.DisabledLanguages.Contains(l.Name)) { }
            else into.Add(Leaf(n.Id, App.Loc.Menu(n.Text!)));
        }
    }
    public void RebuildMenu()
    {
        _items.Clear(); _dynamic.Clear(); _dynamicKeys.Clear(); _menu.Items.Clear(); RegisterDynamic();
        foreach (var top in Def)
        {
            var (t, a) = Label(App.Loc.Menu(top.Text!)); var m = new MenuBarItem { Title = t }; if (a != null) m.AccessKey = a; Fill(m.Items, top.Items!); Extend(top.Key, m.Items); _menu.Items.Add(m);
        }
        RebuildKeys(); foreach (var (id, i) in _items) i.KeyboardAcceleratorTextOverride = KeyText(id); UpdateMenuState(); BuildToolbar();
    }
    MenuFlyoutItem Dyn(int id, string text, Action a, KeyCombo key = default, bool toggle = false) { _dynamic[id] = a; if (!key.IsEmpty) _dynamicKeys.Add((id, key)); MenuFlyoutItem m = toggle ? new ToggleMenuFlyoutItem() : new MenuFlyoutItem(); m.Text = text; m.KeyboardAcceleratorTextOverride = key.ToString(); m.Click += (_, _) => Execute(id); return m; }
    void Extend(string? menu, IList<MenuFlyoutItemBase> items)
    {
        void Sep() { if (items.Count > 0 && items[^1] is not MenuFlyoutSeparator) items.Add(new MenuFlyoutSeparator()); }
        switch (menu)
        {
            case "file":
                if (S.RecentFiles.Count == 0) break; int at = items.Count - 1; IList<MenuFlyoutItemBase> host = items; if (S.RecentInSubmenu) { var sub = new MenuFlyoutSubItem { Text = Ui_.L("Recent files") }; items.Insert(at++, sub); host = sub.Items; at = 0; }
                foreach (var (f, i) in S.RecentFiles.Take(S.MaxRecentFiles).Select((f, i) => (f, i))) { int id = 60000 + i; var name = S.RecentDisplay == 1 ? f : S.RecentDisplay == 2 ? System.IO.Path.GetFileName(f) : Shorten(f, Math.Max(10, S.RecentMaxLength)); host.Insert(at++, Dyn(id, $"{i + 1}: {name}", () => _ = App.Run(() => OpenAsync([f])))); }
                host.Insert(at++, new MenuFlyoutSeparator()); host.Insert(at++, Leaf(CommandId.ReopenClosed, CommandText(CommandId.ReopenClosed))); host.Insert(at++, Leaf(CommandId.OpenAllRecent, CommandText(CommandId.OpenAllRecent))); host.Insert(at++, Leaf(CommandId.ClearRecent, CommandText(CommandId.ClearRecent))); if (!S.RecentInSubmenu) host.Insert(at, new MenuFlyoutSeparator()); break;
            case "language":
                Sep(); foreach (var (n, i) in App.Udls.Select(u => u.Name).Distinct().Select((n, i) => (n, i))) { var m = Dyn(61000 + i, n, () => SetUdl(n), default, true); m.Tag = n; _udlItems.Add(m); items.Add(m); } break;
            case "macro": Sep(); Grouped(items, App.Keys.Macros.Select((m, i) => (m.Name, m.Folder, 62000 + i, (Action)(() => PlayMacro(m.Steps)), m.Key))); break;
            case "run": Sep(); Grouped(items, App.Keys.Commands.Select((m, i) => (m.Name, m.Folder, 63000 + i, (Action)(() => RunCommandLine(m.Command, true)), m.Key))); break;
            case "plugins": ExtendPlugins(items); break;
            case "window": { Sep(); int i = 0; foreach (var v in Views) foreach (var b in v.Docs.Take(12)) { var m = Dyn(65000 + i, $"{++i}: {b.Name}{(b.Dirty ? "*" : "")}", () => Activate(b, v), default, true); m.Tag = b; _winItems.Add((m, v)); items.Add(m); } break; }
        }
    }
    void Grouped(IList<MenuFlyoutItemBase> items, IEnumerable<(string name, string folder, int id, Action act, KeyCombo key)> l)
    {
        var subs = new Dictionary<string, MenuFlyoutSubItem>(); foreach (var (name, folder, id, act, key) in l) { var m = Dyn(id, Label(name).text, act, key); if (folder == "") items.Add(m); else { if (!subs.TryGetValue(folder, out var s)) { subs[folder] = s = new() { Text = folder }; items.Add(s); } s.Items.Add(m); } }
        if (l.Any()) { items.Add(new MenuFlyoutSeparator()); items.Add(Ui_.Item("Change or delete…", () => new ShortcutWindow(this, items == null ? 0 : l.First().id >= 63000 ? 2 : 1).Show())); }
    }
    readonly List<MenuFlyoutItem> _udlItems = []; readonly List<(MenuFlyoutItem, EditorView)> _winItems = [];
    static string Shorten(string f, int max) { if (f.Length <= max) return f; var n = System.IO.Path.GetFileName(f); int keep = max - n.Length - 4; return keep < 4 ? "…\\" + n : f[..keep] + "…\\" + n; }
    void RegisterDynamic() { _udlItems.Clear(); _winItems.Clear(); }
    bool _menuQueued; void MenuDirty() { if (_menuQueued || !_started) return; _menuQueued = true; DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { _menuQueued = false; if (!IsClosed) RebuildMenu(); }); }

    public void UpdateMenuState()
    {
        if (Active.Current == null) return;
        foreach (var (id, m) in _items) { if (m is ToggleMenuFlyoutItem t && _check.TryGetValue(id, out var c)) t.IsChecked = c(); m.IsEnabled = !_enabled.TryGetValue(id, out var e) || e(); }
        foreach (var m in _udlItems) ((ToggleMenuFlyoutItem)m).IsChecked = Doc.Udl?.Name == (string)m.Tag; foreach (var (m, v) in _winItems) ((ToggleMenuFlyoutItem)m).IsChecked = v == Active && v.Current == m.Tag;
        foreach (var (id, bs) in _toolButtons) foreach (var b in bs) { b.IsEnabled = !_enabled.TryGetValue(id, out var e) || e(); if (_check.TryGetValue(id, out var c)) { bool on = c(); b.Background = on ? (Microsoft.UI.Xaml.Media.Brush)Ui_.Brush(App.AccentRgb, 60) : (Microsoft.UI.Xaml.Media.Brush)Ui_.Brush(0, 0); Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b, on ? "On" : "Off"); } }
    }

    // ---- toolbar -----------------------------------------------------------------------------------
    public static readonly (int id, string glyph)[] ToolDefs = [(CommandId.NewFile, "\uE8A5"), (CommandId.OpenFile, "\uE838"), (CommandId.Save, "\uE74E"), (CommandId.SaveAll, "\uEA35"), (CommandId.CloseFile, "\uE8BB"), (CommandId.CloseAll, "\uE8E6"), (CommandId.Print, "\uE749"), (0, ""), (CommandId.Cut, "\uE8C6"), (CommandId.Copy, "\uE8C8"), (CommandId.Paste, "\uE77F"), (0, ""), (CommandId.Undo, "\uE7A7"), (CommandId.Redo, "\uE7A6"), (0, ""), (CommandId.Find, "\uE721"), (CommandId.Replace, "\uE8AB"), (0, ""), (CommandId.ZoomIn, "\uE8A3"), (CommandId.ZoomOut, "\uE71F"), (0, ""), (CommandId.SyncVertical, "\uE8CB"), (CommandId.SyncHorizontal, "\uE8AB"), (0, ""), (CommandId.WordWrap, "\uE751"), (CommandId.ShowEverything, "\uE8D2"), (CommandId.IndentGuides, "\uE8E4"), (0, ""), (CommandId.DefineLanguage, "\uE8F2"), (CommandId.DocumentMap, "\uE707"), (CommandId.DocumentList, "\uE8FD"), (CommandId.FunctionList, "\uE943"), (CommandId.WorkspacePanel, "\uE8B7"), (0, ""), (CommandId.FollowFile, "\uE7B3"), (0, ""), (CommandId.StartRecording, "\uE7C8"), (CommandId.StopRecording, "\uE71A"), (CommandId.PlayMacro, "\uE768"), (CommandId.RepeatMacro, "\uEB9D"), (CommandId.SaveMacro, "\uE78C")];
    public void BuildToolbar()
    {
        _tools.Children.Clear(); _toolButtons.Clear(); bool sep = true; double size = S.LargeToolbar ? 20 : 16;
        void Add(int id, string glyph, string tip, Action act) { var b = Ui_.Icon(glyph, tip, act, size); b.Padding = new(S.LargeToolbar ? 9 : 7); b.IsTabStop = false; b.AllowFocusOnInteraction = false; if (id == CommandId.StartRecording) ((FontIcon)b.Content).Foreground = Ui_.Brush(0xD13438); _tools.Children.Add(b); if (!_toolButtons.TryGetValue(id, out var l)) _toolButtons[id] = l = []; l.Add(b); sep = false; }
        foreach (var (id, g) in ToolDefs)
        {
            if (id == 0) { if (!sep) _tools.Children.Add(new Border { Width = 1, Height = 18, Margin = new(4, 0, 4, 0), Background = Ui_.Brush(0x808080, 90), VerticalAlignment = VerticalAlignment.Center }); sep = true; continue; }
            if (S.ToolbarHidden.Contains(id.ToString())) continue; var k = KeyText(id); Add(id, g, CommandText(id).TrimEnd('.') + (k != "" ? $" ({k})" : ""), () => Execute(id));
        }
        foreach (var (id, g, tip, act) in _pluginTools) Add(id, g, tip, act); UpdateMenuState();
    }

    // ---- status bar --------------------------------------------------------------------------------
    Button _sType = null!, _sSize = null!, _sPos = null!, _sEol = null!, _sEnc = null!, _sIns = null!; readonly TextBlock _flash = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, Visibility = Visibility.Collapsed }; Microsoft.UI.Dispatching.DispatcherQueueTimer? _flashTimer;
    void BuildStatus()
    {
        Button B(int col, string name, Action? click) { var b = new Button { Style = (Style)Application.Current.Resources["StatusButton"] }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b, name); if (click != null) b.Click += (_, _) => click(); Grid.SetColumn(b, col); _status.Children.Add(b); return b; }
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto }) _status.ColumnDefinitions.Add(new() { Width = w });
        _sType = B(0, "StatusType", null); _sType.HorizontalAlignment = HorizontalAlignment.Left; _sSize = B(1, "StatusSize", () => Execute(CommandId.Statistics)); _sPos = B(2, "StatusPosition", () => Execute(CommandId.GoToLine)); _sEol = B(3, "StatusEol", null); _sEnc = B(4, "StatusEncoding", null); _sIns = B(5, "StatusInsert", () => { Ed.Send(SCI_EDITTOGGLEOVERTYPE); UpdateStatus(); });
        _status.Children.Add(_flash); MenuFlyout F(string menu) { var f = new MenuFlyout(); f.Opening += (_, _) => { f.Items.Clear(); int n = _items.Count; Fill(f.Items, Def.Concat(Def.SelectMany(m => m.Items!)).First(m => m.Key == menu).Items!); UpdateMenuState(); _items.RemoveRange(n, _items.Count - n); }; return f; }
        _sEol.Flyout = F("lineEnds"); _sEnc.Flyout = F("encoding"); _sType.Flyout = F("language");
    }
    public void Flash(string m, bool error = false)
    {
        _flash.Text = m; _flash.Visibility = Visibility.Visible; _sType.Visibility = Visibility.Collapsed; _flash.Foreground = error ? Ui_.Brush(IsDark ? 0xFF99A4u : 0xC42B1Cu) : (Microsoft.UI.Xaml.Media.Brush)Ui_.Brush(IsDark ? 0xF0F0F0u : 0x202020u); ToolTipService.SetToolTip(_flash, m); if (error && !S.MuteSounds) Native.MessageBeep(0x30);
        _flashTimer ??= Make(); _flashTimer.Stop(); _flashTimer.Interval = TimeSpan.FromSeconds(error ? 8 : 4); _flashTimer.Start(); Microsoft.UI.Dispatching.DispatcherQueueTimer Make() { var t = DispatcherQueue.CreateTimer(); t.IsRepeating = false; t.Tick += (_, _) => { _flash.Visibility = Visibility.Collapsed; _sType.Visibility = Visibility.Visible; }; return t; }
    }
    static string EolName(EolMode m) => m switch { EolMode.CrLf => "Windows (CR LF)", EolMode.Lf => "Unix (LF)", _ => "Macintosh (CR)" };
    bool _statusQueued; public void QueueStatus() { if (_statusQueued) return; _statusQueued = true; DispatcherQueue.TryEnqueue(() => { _statusQueued = false; UpdateStatus(); }); }
    public void UpdateStatus()
    {
        if (Active.Current is not { } d) return; var e = Ed; long p = e.Pos; int l = e.LineOf(p); _sType.Content = d.Udl != null ? "User Defined language file - " + d.Udl.Name : d.Lang.Label; _sSize.Content = $"length : {e.Length:N0}    lines : {e.LineCount:N0}";
        string sel = ""; if (e.HasSelection || e.SelCount > 1)
        {
            if (e.SelCount > 1 && !e.IsRect) sel = $"    Sel : {e.SelCount} selections"; else if (e.IsRect) { int a = e.LineOf(e.SelStart), b = e.LineOf(e.SelEnd); long ch = Enumerable.Range(0, Math.Min(e.SelCount, 100000)).Sum(i => e.Send(SCI_COUNTCHARACTERS, e.Send(SCI_GETSELECTIONNSTART, i), e.Send(SCI_GETSELECTIONNEND, i))); sel = $"    Sel : {ch:N0} | {b - a + 1}"; }
            else { long a = e.SelStart, b = e.SelEnd; int la = e.LineOf(a), lb = e.LineOf(b); if (lb > la && b == e.LineStart(lb)) lb--; sel = $"    Sel : {e.Send(SCI_COUNTCHARACTERS, a, b):N0} | {lb - la + 1}"; }
        }
        _sPos.Content = $"Ln : {l + 1:N0}    Col : {e.Send(SCI_GETCOLUMN, p) + 1}    Pos : {e.Send(SCI_COUNTCHARACTERS, 0, p) + 1:N0}{sel}"; _sEol.Content = EolName(e.Eol); _sEnc.Content = d.Encoding.DisplayName; _sIns.Content = e.Send(SCI_GETOVERTYPE) != 0 ? "OVR" : "INS";
        foreach (var b in new[] { _sType, _sSize, _sPos, _sEol, _sEnc, _sIns }) Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, b.Content?.ToString() ?? "");
    }
    public void UpdateTitle()
    {
        if (Active.Current is not { } d) return; var n = (d.Dirty ? "*" : "") + (S.ShowOnlyFileNameInTitle ? d.Name : d.FullName) + (d.ReadOnly ? " [Read Only]" : "") + " - Bracepad" + (IsAdmin ? " [Administrator]" : "") + (App.Args.TitleAdd is { } t ? " - " + t : ""); if (Title != n) { Title = n; Bar.Title = n; }
    }
    static readonly bool IsAdmin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    /// <summary>Settings are files that every program of the user can write, so what they can start is limited while this is set.</summary>
    public static readonly bool Elevated = Native.IsElevated();
    public void UpdateAll() { UpdateTitle(); UpdateStatus(); UpdateMenuState(); foreach (var v in Views) v.Tabs.Refresh(); }

    // ---- appearance --------------------------------------------------------------------------------
    public void ApplyLayout()
    {
        bool plain = DistractionFree || _postIt; _menu.Visibility = S.HideMenuBar && !_menuPeek || plain || _fullScreen ? Visibility.Collapsed : Visibility.Visible; _toolHost.Visibility = S.ShowToolbar && !plain && !_fullScreen ? Visibility.Visible : Visibility.Collapsed; _status.Visibility = S.ShowStatusBar && !plain && !_fullScreen ? Visibility.Visible : Visibility.Collapsed; Bar.Visibility = _fullScreen || DistractionFree || _postIt ? Visibility.Collapsed : Visibility.Visible; Dock.SetVisible(!plain);
        foreach (var v in Views) { v.Tabs.Refresh(); v.ApplySettings(); }
    }
    bool _menuPeek;
    void OnPreviewKeyUp(object s, KeyRoutedEventArgs e) { if (e.Key == Windows.System.VirtualKey.Menu && S.HideMenuBar) { _menuPeek = !_menuPeek; ApplyLayout(); } }
    void AppearanceChanged()
    {
        foreach (var b in Views.SelectMany(v => v.Docs).Where(b => b.Udl != null).Distinct()) if (App.Udl(b.Udl!.Name) is { } u && u != b.Udl) { b.Udl = u; b.Prepared = false; }
        foreach (var v in Views) { if (v.Current is { Prepared: false }) v.Relex(); else v.Restyle(); v.ApplySettings(); v.Tabs.Refresh(); } BuildToolbar(); foreach (var p in _panels.Values) p.ThemeChanged(); UpdateAll();
    }
    /// <summary>Called after Preferences, themes or styles changed.</summary>
    public void SettingsApplied(bool menu = true) { ApplyAppearanceToAll(); foreach (var v in Views) { v.Tabs.Rebuild(); v.Layout_(); v.Restyle(); } ApplyLayout(); foreach (var p in _panels.Values) p.ThemeChanged(); if (menu) RebuildMenu(); UpdateAll(); App.SaveSettings(); }

    // ---- view callbacks ----------------------------------------------------------------------------
    public void Focused(EditorView v) { if (Active == v || v.Current == null) return; Active = v; UpdateAll(); ActiveChanged(); }
    public void SelectionChanged(EditorView v) { if (v == Active) { QueueStatus(); foreach (var p in _panels.Values) p.CaretMoved(); } }
    public void TextModified(DocBuffer d, EditorView v, bool lines) { if (v == Active) QueueStatus(); foreach (var p in _panels.Values) p.TextChanged(d); if (S.FirstLineAsTabName && d is { IsUntitled: true, Renamed: false } && v.Ed.CurLine == 0) NameFromFirstLine(d, v); }
    public void StateChanged(DocBuffer d) { foreach (var v in Views) if (v.Docs.Contains(d)) v.Tabs.Refresh(); if (Active.Current == d) { UpdateTitle(); UpdateMenuState(); } foreach (var p in _panels.Values) p.DocsChanged(); }
    public void DocsChanged() { foreach (var p in _panels.Values) p.DocsChanged(); MenuDirty(); }
    bool _syncing;
    public void Scrolled(EditorView v, bool vert, bool horz)
    {
        foreach (var p in _panels.Values) p.Scrolled(v); if (_syncing || !TwoViews || v != Active) return; var o = Other(v); _syncing = true;
        try { if (_syncV && vert) o.Ed.Send(SCI_LINESCROLL, 0, v.Ed.Send(SCI_GETFIRSTVISIBLELINE) + _syncDelta - o.Ed.Send(SCI_GETFIRSTVISIBLELINE)); if (_syncH && horz) o.Ed.Send(SCI_SETXOFFSET, Math.Max(0, v.Ed.Send(SCI_GETXOFFSET) + _syncDeltaX)); } finally { _syncing = false; }
    }
    bool _syncV, _syncH; long _syncDelta, _syncDeltaX;
    public void Zoomed(EditorView v) { int z = (int)v.Ed.Send(SCI_GETZOOM); if (v.Index == 0) S.Zoom = z; else S.Zoom2 = z; if (S.ZoomSync && Other(v).Ed.Send(SCI_GETZOOM) != z) Other(v).Ed.Send(SCI_SETZOOM, z); }

    // ---- activation --------------------------------------------------------------------------------
    public void Activate(DocBuffer b, EditorView v)
    {
        if (!v.Docs.Contains(b)) return; bool change = v.Current != b || Active != v; if (v.Current is { } old && old != b) old.LastActive = DateTime.UtcNow; Active = v; v.Attach(b); v.Tabs.Refresh(); if (!change) return; v.FocusEditor(); UpdateAll(); ActiveChanged(); if (S.CheckChangesAllFiles == false) _ = App.Run(CheckDiskAsync);
    }
    void ActiveChanged() { foreach (var p in _panels.Values) p.DocActivated(); if (Active.Current is { } d) NotifyPlugins(p => p.DocumentActivated(d.FullName)); }
    bool Escape() { if (Ed.Send(SCI_AUTOCACTIVE) != 0 || Ed.Send(SCI_CALLTIPACTIVE) != 0) return false; if (_bars.Children.Count > 0) { CloseIncremental(); return true; } if (DistractionFree) { Execute(CommandId.FocusMode); return true; } if (_postIt) { Execute(CommandId.NoteMode); return true; } if (_fullScreen) { Execute(CommandId.FullScreen); return true; } return false; }
    /// <summary>Runs an action on a document in whichever editor shows it, or in the hidden worker.</summary>
    public T With<T>(DocBuffer d, Func<SciEditor, T> f)
    {
        foreach (var v in Views) if (v.Current == d) return f(v.Ed); _worker.DocPointer = d.Doc; long ver = _worker.Send(SCI_GETMODIFY); _worker.ReadOnly = d.ReadOnly; try { return f(_worker); } finally { d.Eol = _worker.Eol; bool m = _worker.Send(SCI_GETMODIFY) != 0; if (m != (ver != 0) || m) { d.Dirty = m; d.Version++; if (d.UdlLexer != null) d.UdlStates = [UdlLexer.State.Root]; StateChanged(d); } _worker.DocPointer = 0; }
    }
    public void With(DocBuffer d, Action<SciEditor> f) => With(d, e => { f(e); return 0; });
    public IEnumerable<DocBuffer> AllDocs => Views[0].Docs.Concat(Views[1].Docs).Distinct();
}
