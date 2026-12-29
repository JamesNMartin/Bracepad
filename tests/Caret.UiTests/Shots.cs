using System.Runtime.InteropServices;
using Caret;
using Caret.Core;
using Caret.PluginApi;
namespace CaretUiTests;

/// <summary>Takes pictures of Bracepad's own windows when CARET_SHOTS names a folder.</summary>
public sealed partial class Shots : ICaretPlugin
{
    public string Name => "Screenshots"; public IReadOnlyList<PluginCommand> Commands => []; public void Initialize(ICaretHost host) { }
    [LibraryImport("user32")] private static partial int PrintWindow(nint h, nint dc, uint f); [LibraryImport("user32")] private static partial int GetWindowRect(nint h, out Rect r); struct Rect { public int L, T, R, B; }
    static MainWindow M => App.Main; string _dir = "";
    public void Ready() { if (Environment.GetEnvironmentVariable("CARET_SHOTS") is { Length: > 0 } d) M.DispatcherQueue.TryEnqueue(async () => { _dir = d; try { await Run(); } catch (Exception e) { File.WriteAllText(Path.Combine(d, "error.txt"), e.ToString()); } foreach (var b in M.AllDocs) b.Dirty = b.ForceDirty = b.EncodingChanged = false; Environment.Exit(0); }); }
    [LibraryImport("user32")] private static partial int SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint f);
    Microsoft.UI.Xaml.Window? _back; nint _backH;
    /// <summary>Real screen pixels, so the window material is in the picture. A coloured window of our own goes right behind, so nothing else on the desktop can be.</summary>
    async Task Shoot(string name, CaretWindow w)
    {
        GetWindowRect(w.Hwnd, out var r); if (_back == null) { var g = new Microsoft.UI.Xaml.Media.LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) }; g.GradientStops.Add(new() { Color = Microsoft.UI.Colors.OrangeRed, Offset = 0 }); g.GradientStops.Add(new() { Color = Microsoft.UI.Colors.RoyalBlue, Offset = .5 }); g.GradientStops.Add(new() { Color = Microsoft.UI.Colors.SeaGreen, Offset = 1 }); _back = new() { Content = new Microsoft.UI.Xaml.Controls.Grid { Background = g }, ExtendsContentIntoTitleBar = true }; _back.AppWindow.IsShownInSwitchers = false; _backH = WinRT.Interop.WindowNative.GetWindowHandle(_back); _back.AppWindow.Show(false); }
        const uint Quiet = 0x10; SetWindowPos(w.Hwnd, -1, 0, 0, 0, 0, Quiet | 3); SetWindowPos(_backH, w.Hwnd, r.L - 60, r.T - 60, r.R - r.L + 120, r.B - r.T + 120, Quiet); w.Activate(); await Task.Delay(500);
        using var b = new System.Drawing.Bitmap(r.R - r.L, r.B - r.T); using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.L, r.T, 0, 0, b.Size); b.Save(Path.Combine(_dir, name + ".png")); SetWindowPos(w.Hwnd, -2, 0, 0, 0, 0, Quiet | 3);
    }
    async Task Look(Backdrop b, ThemeMode t) { App.Settings.Backdrop = b; App.Settings.Theme = t; App.Themes.Reload(); M.SettingsApplied(false); await Task.Delay(500); }
    async Task Dialog(string name, int id) { await M.ExecuteAsync(id); await Task.Delay(900); var w = CaretWindow.All.Last(); if (w != M) { await Shoot(name, w); w.Close(); } await Task.Delay(150); }
    async Task Run()
    {
        await Task.Delay(800); foreach (var b in Enum.GetValues<Backdrop>()) foreach (var t in new[] { ThemeMode.Light, ThemeMode.Dark }) { await Look(b, t); await Shoot($"main-{b}-{t}", M); }
        foreach (var t in new[] { ThemeMode.Light, ThemeMode.Dark })
        {
            await Look(Backdrop.Mica, t); foreach (int id in new[] { CommandId.FunctionList, CommandId.DocumentMap, CommandId.DocumentList }) await M.ExecuteAsync(id); M.FindAll(new() { Find = "tabs" }, [M.Doc], false); await Task.Delay(1200); await Shoot($"panels-{t}", M); foreach (int id in new[] { CommandId.FunctionList, CommandId.DocumentMap, CommandId.DocumentList }) await M.ExecuteAsync(id);
            foreach (var (n, id) in new[] { ("find", CommandId.Find), ("replace", CommandId.Replace), ("infiles", CommandId.FindInFiles), ("mark", CommandId.MarkMatches), ("prefs", CommandId.Preferences), ("style", CommandId.StyleSettings), ("keys", CommandId.Shortcuts), ("udl", CommandId.DefineLanguage), ("run", CommandId.Run), ("hash", CommandId.Md5Text), ("column", CommandId.ColumnEditor), ("windows", CommandId.WindowList), ("plugins", CommandId.ManagePlugins) }) await Dialog($"{n}-{t}", id);
        }
        await Look(Backdrop.Mica, ThemeMode.Dark); var menu = Find<Microsoft.UI.Xaml.Controls.MenuBarItem>(M.Root).ElementAt(2); ((Microsoft.UI.Xaml.Automation.Provider.IExpandCollapseProvider)Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(menu).GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.ExpandCollapse)).Expand(); await Task.Delay(400); await Shoot("menu", M); foreach (var p in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(M.Root.XamlRoot)) p.IsOpen = false;
        foreach (var p in PreferencesWindow.PageNames) { var w = new PreferencesWindow(M, p); w.Show(); await Task.Delay(500); await Shoot("pref-" + string.Concat(p.Where(char.IsLetterOrDigit)), w); w.Close(); }
        await M.ExecuteAsync(CommandId.CloneToOtherView); await Task.Delay(400); await Shoot("split", M); M.Execute(CommandId.Print); await Task.Delay(6000); await Shoot("print", M); File.WriteAllText(Path.Combine(_dir, "print.txt"), $"preview pages requested: {M.PreviewedPages}\n");
    }
    static IEnumerable<T> Find<T>(Microsoft.UI.Xaml.DependencyObject o) where T : class { for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(o); i++) { var c = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in Find<T>(c)) yield return x; } }
}
