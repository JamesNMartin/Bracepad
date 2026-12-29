using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Caret;
using Caret.Core;
using Microsoft.Win32;
using static Caret.Core.Cmd;
using static Caret.Core.Sci;
namespace CaretUiTests;

/// <summary>Slower checks and the ones that involve Windows itself: large files, the notification icon, file types, the print dialog. Run with extras.ps1.</summary>
public sealed partial class Suite
{
    [StructLayout(LayoutKind.Sequential)] struct IconId { public int Size; public nint Hwnd; public uint Id; public Guid Guid; }
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref IconId id, out Rect4 r); struct Rect4 { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint f); [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Rect4 r); [DllImport("user32.dll")] static extern bool PostMessageW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, StringBuilder s, int n); [DllImport("user32.dll")] static extern bool IsWindow(nint h);
    void Note(string s) => _log.AppendLine("note " + s);

    async Task Extras()
    {
        var f = Environment.GetEnvironmentVariable("CARET_UIOUT")!; _dir = Path.GetDirectoryName(f)!; await Task.Delay(900); foreach (var (n, t) in new (string, Func<Task>)[] { ("windows", Windows_), ("memory", Memory), ("large", LargeFiles), ("tray", Tray), ("file types", FileTypes), ("map", MapPeek), ("import", Import), ("options", Options), ("print", PrintPreview) }) if (Environment.GetEnvironmentVariable("CARET_EXTRAS") is not { Length: > 0 } only || only.Split(',').Contains(n)) await Try(n, t);
        var log = Path.Combine(AppPaths.Config, "bracepad.log"); if (File.Exists(log)) { _bad++; _log.AppendLine("LOG\n" + File.ReadAllText(log)); } File.WriteAllText(f, _log + $"{_ok} passed, {_bad} failed (extras)\n"); foreach (var d in M.AllDocs) d.Dirty = d.ForceDirty = d.EncodingChanged = false; Environment.Exit(_bad == 0 ? 0 : 1);
    }

    /// <summary>Windows caps a program at 10,000 GDI objects, so a closed window has to give its own back.</summary>
    async Task Windows_()
    {
        static (int Gdi, int Handles, long Mb) Use() { using var p = Process.GetCurrentProcess(); return (GetGuiResources(p.Handle, 0), p.HandleCount, p.PrivateMemorySize64 >> 20); }
        async Task Settle() { for (int k = 0; k < 4; k++) { GC.Collect(); GC.WaitForPendingFinalizers(); await Idle(100); } }
        foreach (int id in new[] { IDM_SEARCH_FIND, IDM_SETTING_PREFERENCE, IDM_LANGSTYLE_CONFIG_DLG, IDM_EDIT_COLUMNMODE, IDM_SETTING_SHORTCUT_MAPPER, 46250, 48501, 48502, 43052 })
        {
            var gone = new List<WeakReference>(); async Task Once() { _ = M.ExecuteAsync(id); await Idle(350); foreach (var w in CaretWindow.All.Where(w => w != M).ToArray()) { gone.Add(new(w)); w.Close(); } await Idle(150); }
            for (int i = 0; i < 3; i++) await Once(); await Settle(); var a = Use(); gone.Clear(); const int N = 12; for (int i = 0; i < N; i++) await Once(); await Settle(); var b = Use();
            Note($"window {id}: {gone.Count} closed, {gone.Count(g => g.IsAlive)} still referenced; per window {(b.Gdi - a.Gdi) / (double)N:0.0} GDI, {(b.Handles - a.Handles) / (double)N:0.0} handles, {(b.Mb - a.Mb) / (double)N:0.0} MB");
            Eq($"window {id} opened each time", gone.Count, N); Eq($"window {id} is let go", gone.Count(g => g.IsAlive) <= 2, true); Eq($"window {id} gives its GDI objects back", (b.Gdi - a.Gdi) / (double)N < 5, true);
        }
    }

    async Task Memory()
    {
        var files = Enumerable.Range(0, 4).Select(i => { var p = Path.Combine(_dir, $"mem{i}.cpp"); File.WriteAllText(p, Sample); return p; }).ToArray(); long[] mb = new long[4];
        for (int round = 0; round < 4; round++) { for (int i = 0; i < 25; i++) { foreach (var p in files) await M.OpenAsync([p]); foreach (var d in M.AllDocs) d.Dirty = false; await Cmd(IDM_FILE_CLOSEALL); } await Idle(300); for (int k = 0; k < 3; k++) { GC.Collect(); GC.WaitForPendingFinalizers(); await Idle(50); } using var me = Process.GetCurrentProcess(); mb[round] = me.PrivateMemorySize64 >> 20; Note($"after {(round + 1) * 100} documents: {mb[round]} MB private, {GC.GetTotalMemory(true) >> 20} MB managed"); }
        Eq("memory settles", mb[3] - mb[1] < 60, true);
    }

    async Task LargeFiles()
    {
        foreach (int mb in new[] { 50, 300, 1100 })
        {
            var p = Path.Combine(_dir, $"large{mb}.log"); long lines = 0; using (var w = new StreamWriter(p, false, new UTF8Encoding(false), 1 << 20)) { var pad = new string('x', 80); long size = 0; while (size < (long)mb << 20) { var l = $"{lines:D9} é {pad}"; w.Write(l); w.Write('\n'); size += l.Length + 2; lines++; } }
            try
            {
                long len = new FileInfo(p).Length; var sw = Stopwatch.StartNew(); var open = M.OpenAsync([p]); while (!open.IsCompleted) { foreach (var d in Dialogs()) { Note($"{mb} MB asks first: {d.Title}"); Press(d); } await Idle(30); } await open; long tOpen = sw.ElapsedMilliseconds; Eq($"{mb} MB opened", M.Doc.Path, p); if (M.Doc.Path != p) continue;
                Eq($"{mb} MB length", (long)E.Length, len); Eq($"{mb} MB lines", (long)E.LineCount, lines + 1); Eq($"{mb} MB restricted", M.Doc.Large, mb > 200); sw.Restart(); E.GoTo(E.Length); await Idle(60); E.GoTo(0); await Idle(60); long tEnds = sw.ElapsedMilliseconds;
                sw.Restart(); E.ReplaceSel("first "); await Idle(30); long tType = sw.ElapsedMilliseconds; sw.Restart(); bool saved = await M.SaveAsync(M.Doc); long tSave = sw.ElapsedMilliseconds; Eq($"{mb} MB saved", saved && new FileInfo(p).Length == len + 6, true); using (var r = File.OpenRead(p)) { var b = new byte[8]; r.ReadExactly(b); Eq($"{mb} MB content", Encoding.ASCII.GetString(b), "first 00"); r.Seek(-4, SeekOrigin.End); var z = new byte[4]; r.ReadExactly(z); Eq($"{mb} MB end", Encoding.ASCII.GetString(z), "xxx\n"); }
                sw.Restart(); M.LastFind = new() { Find = $"{lines - 1:D9}" }; await Cmd(IDM_SEARCH_FINDNEXT); await Idle(30); long tFind = sw.ElapsedMilliseconds; Eq($"{mb} MB find reaches the last line", E.CurLine, (int)lines - 1); Note($"{mb} MB: open {tOpen} ms, to end and back {tEnds} ms, type {tType} ms, save {tSave} ms, find across {tFind} ms ({M.FlashText})");
            }
            finally { foreach (var d in M.AllDocs) d.Dirty = false; await Cmd(IDM_FILE_CLOSEALL); await Idle(200); GC.Collect(); File.Delete(p); }
        }
    }
    static List<Microsoft.UI.Xaml.Controls.ContentDialog> Dialogs() => M.Root.XamlRoot == null ? [] : [.. Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(M.Root.XamlRoot).Select(p => p.Child).OfType<Microsoft.UI.Xaml.Controls.ContentDialog>()];
    /// <summary>Clicks a dialog's main button.</summary>
    static void Press(Microsoft.UI.Xaml.DependencyObject d)
    {
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(d); i++) { var c = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(d, i); if (c is Microsoft.UI.Xaml.Controls.Button { Name: "PrimaryButton" } b) { ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(b)).Invoke(); return; } Press(c); }
    }

    static bool TrayIcon() { var id = new IconId { Size = Marshal.SizeOf<IconId>(), Hwnd = M.Hwnd, Id = 1 }; return Shell_NotifyIconGetRect(ref id, out _) == 0; }
    async Task Tray()
    {
        var s = App.Settings; Eq("no icon at first", TrayIcon(), false); s.MinimizeToTray = true; var p = (Microsoft.UI.Windowing.OverlappedPresenter)M.AppWindow.Presenter; p.Minimize(); await Idle(600); Eq("minimize hides the window", M.AppWindow.IsVisible, false); Eq("minimize adds the icon", TrayIcon(), true);
        PostMessageW(M.Hwnd, 0x8001, 1, 0x202); await Idle(600); Eq("a click brings the window back", M.AppWindow.IsVisible, true); Eq("restored", p.State != Microsoft.UI.Windowing.OverlappedPresenterState.Minimized, true); Eq("icon is gone", TrayIcon(), false); s.MinimizeToTray = false;
        s.CloseToTray = true; PostMessageW(M.Hwnd, 0x10, 0, 0); await Idle(600); Eq("close hides the window", M.AppWindow.IsVisible, false); Eq("close adds the icon", TrayIcon(), true); PostMessageW(M.Hwnd, 0x8001, 1, 0x202); await Idle(600); Eq("back after close", M.AppWindow.IsVisible && !M.IsClosed, true); s.CloseToTray = false;
    }

    Task FileTypes()
    {
        const string ext = ".carettest", at = @"Software\Classes\" + ext + @"\OpenWithProgids"; bool menu = FileAssociation.InContextMenu;
        try
        {
            FileAssociation.Add([ext]); using (var k = Registry.CurrentUser.OpenSubKey(at)) Eq("type offers Bracepad", k?.GetValueNames().Contains("Bracepad.Document"), true); using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Bracepad.Document\shell\open\command")) Eq("command", (string?)k?.GetValue(""), $"\"{Environment.ProcessPath}\" \"%1\"");
            FileAssociation.Remove([ext]); using (var k = Registry.CurrentUser.OpenSubKey(at)) Eq("type no longer offers Bracepad", k?.GetValueNames().Contains("Bracepad.Document") ?? false, false);
            FileAssociation.InContextMenu = true; Eq("Explorer entry on", FileAssociation.InContextMenu, true); using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\*\shell\Bracepad\command")) Eq("Explorer command", ((string?)k?.GetValue(""))?.Contains("Bracepad.exe"), true); FileAssociation.InContextMenu = false; Eq("Explorer entry off", FileAssociation.InContextMenu, false);
        }
        finally { FileAssociation.InContextMenu = menu; Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ext, false); Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Bracepad.Document", false); }
        return Task.CompletedTask;
    }

    async Task MapPeek()
    {
        New(string.Concat(Enumerable.Range(1, 200).Select(i => $"line {i}\n")), "cpp"); await Cmd(IDM_VIEW_DOC_MAP); await Idle(600); var map = (MapPanel)M.Panel("Map"); var view = map.Surface; map.Peek(view, 60); await Idle(200); var t = map.PeekText; Eq("map preview shows lines", t.Contains("line "), true); int n = t.Split('\n').Length; Eq("map preview size", n is >= 7 and <= 13, true); Capture(M.Hwnd, "map-peek"); await Cmd(IDM_VIEW_DOC_MAP); Eq("hiding the map closes the preview", map.PeekText, "");
    }

    async Task Import()
    {
        var d = Directory.CreateDirectory(Path.Combine(_dir, "npp")).FullName; File.WriteAllText(Path.Combine(d, "config.xml"), "<NotepadPlus><GUIConfigs><GUIConfig name=\"StatusBar\">hide</GUIConfig><GUIConfig name=\"TabSetting\" replaceBySpace=\"yes\" size=\"3\" /></GUIConfigs></NotepadPlus>");
        File.WriteAllText(Path.Combine(d, "shortcuts.xml"), "<NotepadPlus><InternalCommands /><Macros><Macro name=\"Imported macro\" Ctrl=\"no\" Alt=\"no\" Shift=\"no\" Key=\"0\"><Action type=\"1\" message=\"2170\" wParam=\"0\" lParam=\"0\" sParam=\"Z\" /></Macro></Macros><UserDefinedCommands /><PluginCommands /><ScintillaKeys /></NotepadPlus>");
        File.WriteAllText(Path.Combine(d, "userDefineLang.xml"), "<NotepadPlus><UserLang name=\"Imported lang\" ext=\"imp\" udlVersion=\"2.1\"><Settings><Global caseIgnored=\"no\" /><Prefix /></Settings><KeywordLists><Keywords name=\"Keywords1\">foo</Keywords></KeywordLists><Styles /></UserLang></NotepadPlus>");
        var r = M.ImportNpp(d); Note(r); Eq("import result", r.StartsWith("3 preferences and 2 files"), true); Eq("setting", (App.Settings.ShowStatusBar, App.Settings.TabsToSpaces, App.Settings.TabWidth), (false, true, 3)); Eq("macro", App.Keys.Macros.Any(m => m.Name == "Imported macro"), true); Eq("user language", App.Udls.Any(u => u.Name == "Imported lang"), true); New(""); Eq("applied to the editor", (E.Send(SCI_GETTABWIDTH), E.Send(SCI_GETUSETABS)), (3L, 0L)); Eq("bad folder", M.ImportNpp(_dir), "That folder has no config.xml."); App.Settings.ShowStatusBar = true; M.SettingsApplied(false);
    }

    async Task Options()
    {
        var s = App.Settings; New("void f()\n{\n\tif (a)\n\t{\n\t\tb();\n\t}\n}\n", "cpp"); E.Send(SCI_COLOURISE, 0, -1); s.FoldToggle = true; E.GoTo(E.LineStart(1)); await Cmd(IDM_VIEW_FOLD_CURRENT); Eq("fold toggles shut", E.Send(SCI_GETFOLDEXPANDED, 1), 0L); await Cmd(IDM_VIEW_FOLD_CURRENT); Eq("fold toggles open", E.Send(SCI_GETFOLDEXPANDED, 1), 1L); s.FoldToggle = false;
        s.PrintFormFeedBreak = true; using (var lay = new PrintLayout()) { New("one\n\ftwo\n"); lay.Build(M.StyledRuns(false), 595, 842, s, 4, 0, "x"); Eq("form feed breaks the page", lay.Pages.Count, 2); s.PrintFormFeedBreak = false; lay.Build(M.StyledRuns(false), 595, 842, s, 4, 0, "x"); Eq("form feed ignored", lay.Pages.Count, 1); }
        New("word here\n"); var f = Path.Combine(_dir, "unsaved.txt"); File.WriteAllText(f, "before"); await M.OpenAsync([f]); E.Select(0, 6); E.ReplaceSel("after"); Eq("unsaved text is offered to the search", M.UnsavedTexts().GetValueOrDefault(f), "after"); M.Doc.Dirty = false;
        s.TabOnlyPinnedButton = s.ShowTabPinButton = true; M.SettingsApplied(false); await Idle(100); Eq("buttons only on pinned tabs", M.Active.Tabs.CloseButtons, 0); s.TabOnlyPinnedButton = s.ShowTabPinButton = false; M.SettingsApplied(false); await Idle(100); Eq("buttons are back", M.Active.Tabs.CloseButtons > 0, true);
    }

    delegate bool EnumProc(nint h, nint l); [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, nint l); [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    static List<(nint, string)> Tops() { var r = new List<(nint, string)>(); EnumWindows((h, _) => { if (IsWindowVisible(h)) { var s = new StringBuilder(200); GetWindowTextW(h, s, 200); r.Add((h, s.ToString())); } return true; }, 0); return r; }
    /// <summary>Saves a picture of one window only, never of the desktop around it.</summary>
    void Capture(nint h, string name) { GetWindowRect(h, out var r); if (r.R <= r.L || r.B <= r.T) return; using var b = new System.Drawing.Bitmap(r.R - r.L, r.B - r.T); using (var g = System.Drawing.Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(Path.Combine(_dir, name + ".png")); }
    async Task PrintPreview()
    {
        New("#include <stdio.h>\n\nint main()\n{\n\tprintf(\"Printed by Bracepad\"); // comment\n\treturn 0;\n}\n" + string.Concat(Enumerable.Range(1, 90).Select(i => $"int value{i} = {i};\n")), "cpp"); var before = Tops(); int pages = M.PreviewedPages; var t = M.ExecuteAsync(IDM_FILE_PRINT); for (int i = 0; i < 60 && M.PreviewedPages == pages; i++) await Idle(150); await Idle(2500);
        Eq("Windows asked for preview pages", M.PreviewedPages > pages, true); int shot = 0; foreach (var (w, title) in Tops().Except(before)) if (title.Contains("Print") || title.Contains("Bracepad")) { Note($"print window: \"{title}\""); Capture(w, $"print-{++shot}"); PostMessageW(w, 0x10, 0, 0); } Eq("print window found", shot > 0, true); for (int i = 0; i < 40 && !t.IsCompleted; i++) await Idle(150); Note("print command finished: " + t.IsCompleted);
    }
}
