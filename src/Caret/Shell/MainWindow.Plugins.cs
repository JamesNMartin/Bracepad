using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Caret.Core;
using Caret.PluginApi;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

public sealed record LoadedPlugin(ICaretPlugin Plugin, string Module, string Version, bool BuiltIn);
public sealed class PluginMenuItem { public string Plugin = "", Module = "", Name = ""; public Action? Run; public int Index; public KeyCombo Key, Default; }
public sealed partial class MainWindow
{
    readonly List<LoadedPlugin> _plugins = []; readonly List<PluginMenuItem> _pluginCommands = []; readonly List<(int id, string glyph, string tip, Action act)> _pluginTools = []; public IReadOnlyList<LoadedPlugin> Plugins => _plugins; public IReadOnlyList<PluginMenuItem> PluginCommands => _pluginCommands; public List<string> PluginErrors { get; } = [];
    sealed class PluginContext(string path) : AssemblyLoadContext(System.IO.Path.GetFileNameWithoutExtension(path))
    {
        readonly AssemblyDependencyResolver _r = new(path); protected override Assembly? Load(AssemblyName n) => File.Exists(System.IO.Path.Combine(AppPaths.Exe, n.Name + ".dll")) ? null : _r.ResolveAssemblyToPath(n) is { } p ? LoadFromAssemblyPath(p) : null;   // the API and WinUI have to be the program's own copies, or the types wouldn't match
        protected override nint LoadUnmanagedDll(string n) => _r.ResolveUnmanagedDllToPath(n) is { } p ? LoadUnmanagedDllFromPath(p) : 0;
    }
    public static IEnumerable<string> PluginFiles() => Directory.Exists(AppPaths.Plugins) ? Directory.GetDirectories(AppPaths.Plugins).Select(d => System.IO.Path.Combine(d, System.IO.Path.GetFileName(d) + ".dll")).Where(File.Exists) : [];
    void LoadPlugins()
    {
        void Start(ICaretPlugin p, string module, string ver, bool own)
        {
            try
            {
                p.Initialize(new PluginHost(this, module)); var l = p.Commands; int i = 0; foreach (var c in l) { var def = ParseKey(c.Shortcut); int idx = i++; var saved = App.Keys.Plugins.FirstOrDefault(k => k.Module.Equals(module, StringComparison.OrdinalIgnoreCase) && k.InternalId == idx); _pluginCommands.Add(new() { Plugin = p.Name, Module = module, Name = c.Name, Run = c.Run == null ? null : () => { try { c.Run(); } catch (Exception e) { App.Log($"{p.Name}: {e}"); Flash($"{p.Name}: {e.Message}", true); } }, Index = idx, Default = def, Key = saved?.Key ?? def }); } _plugins.Add(new(p, module, ver, own));
            }
            catch (Exception e) { App.Log($"Plugin {module}: {e}"); PluginErrors.Add($"{module}: {e.Message}"); }
        }
        foreach (var p in new ICaretPlugin[] { new Caret.Plugins.ExportPlugin(), new Caret.Plugins.MimePlugin(), new Caret.Plugins.ConverterPlugin() }) if (!S.DisabledPlugins.Contains(p.Name)) Start(p, p.GetType().Name, Version, true);
        if (App.Args.NoPlugins) return; foreach (var f in PluginFiles())
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(f); if (S.DisabledPlugins.Contains(name)) continue; if (Elevated) { PluginErrors.Add($"{name}: only Bracepad's own plugins are loaded when it runs as administrator."); continue; }
            try { var a = new PluginContext(f).LoadFromAssemblyPath(f); var t = a.GetExportedTypes().Where(t => typeof(ICaretPlugin).IsAssignableFrom(t) && !t.IsAbstract).ToList(); if (t.Count == 0) throw new InvalidDataException("It has no public class that implements ICaretPlugin."); foreach (var x in t) Start((ICaretPlugin)Activator.CreateInstance(x)!, name, a.GetName().Version?.ToString(3) ?? "", false); }
            catch (BadImageFormatException) { PluginErrors.Add($"{name}: this is not a .NET plugin. Notepad++ plugins are native DLLs and don't work in Bracepad."); }
            catch (Exception e) { App.Log($"Plugin {name}: {e}"); PluginErrors.Add($"{name}: {(e.InnerException ?? e).Message}"); }
        }
        if (PluginErrors.Count > 0) DispatcherQueue.TryEnqueue(() => Flash($"{PluginErrors.Count} plugin{(PluginErrors.Count == 1 ? "" : "s")} could not be loaded. See Plugins › Manage plugins.", true));
    }
    public static KeyCombo ParseKey(string s) { if (s == "") return default; var p = s.Split('+', StringSplitOptions.TrimEntries); bool H(string m) => p.Any(x => x.Equals(m, StringComparison.OrdinalIgnoreCase)); var k = KeyNames.All.FirstOrDefault(x => x.Value.Equals(p[^1], StringComparison.OrdinalIgnoreCase)); return k.Value == null ? default : new(H("Ctrl"), H("Alt"), H("Shift"), k.Key); }
    public void SetPluginKey(PluginMenuItem c, KeyCombo k) { c.Key = k; App.Keys.Plugins.RemoveAll(x => x.Module.Equals(c.Module, StringComparison.OrdinalIgnoreCase) && x.InternalId == c.Index); if (k != c.Default) App.Keys.Plugins.Add(new() { Module = c.Module, InternalId = c.Index, Key = k }); }
    void NotifyPlugins(Action<ICaretPlugin> a) { foreach (var p in _plugins) try { a(p.Plugin); } catch (Exception e) { App.Log($"{p.Plugin.Name}: {e}"); } }
    void ExtendPlugins(IList<MenuFlyoutItemBase> items)
    {
        int id = 64000, at = 0; foreach (var g in _pluginCommands.GroupBy(c => c.Plugin)) { var sub = new MenuFlyoutSubItem { Text = g.Key }; foreach (var c in g) if (c.Run == null) sub.Items.Add(new MenuFlyoutSeparator()); else sub.Items.Add(Dyn(id++, c.Name, c.Run, c.Key)); items.Insert(at++, sub); } if (at > 0) items.Insert(at++, new MenuFlyoutSeparator()); items.Insert(at, Leaf(CommandId.ManagePlugins, "Manage plugins…"));
    }
    async Task ImportPluginAsync()
    {
        int n = 0; foreach (var f in await PickOpenAsync(true, [".dll"])) { var name = System.IO.Path.GetFileNameWithoutExtension(f); if (!await ConfirmAsync("Import plugin", $"A plugin runs with the same rights as Bracepad. Only import \"{name}\" if you trust where it came from.\n\nEvery file in its folder is copied.", "Import")) continue; var to = System.IO.Path.Combine(AppPaths.Plugins, name); if (Directory.Exists(to)) { await InfoAsync("Import plugin", $"\"{name}\" is already installed. Remove it under Manage plugins first."); continue; } try { await Task.Run(() => CopyDir(System.IO.Path.GetDirectoryName(f)!, to, 0)); n++; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Import plugin", e.Message); } } if (n > 0) await InfoAsync("Import plugin", "Restart Bracepad to load the new plugin.");
        static void CopyDir(string a, string b, int depth) { if (depth > 6) return; Directory.CreateDirectory(b); foreach (var x in Directory.GetFiles(a)) File.Copy(x, System.IO.Path.Combine(b, System.IO.Path.GetFileName(x)), true); foreach (var d in Directory.GetDirectories(a)) if (!System.IO.Path.GetFullPath(d).Equals(System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase)) CopyDir(d, System.IO.Path.Combine(b, System.IO.Path.GetFileName(d)), depth + 1); }
    }
    /// <summary>Colours, fonts and text of a range as the active editor shows them.</summary>
    public List<StyledRun> StyledRuns(bool selection)
    {
        var e = Ed; long a = selection ? e.SelStart : 0, b = selection ? e.SelEnd : e.Length; var r = new List<StyledRun>(); if (b <= a) return r; e.Send(SCI_COLOURISE, 0, b); var bytes = e.RangeBytes(a, b).ToArray(); uint pageBg = App.Themes.Current.Default.Bg ?? 0xFFFFFF; var cache = new Dictionary<int, StyledRun>(); int s = 0, cur = (int)e.Send(SCI_GETSTYLEINDEXAT, a);
        StyledRun Look(int st) { if (cache.TryGetValue(st, out var x)) return x; static uint Rgb(long c) => (uint)((c & 0xFF) << 16 | c & 0xFF00 | c >> 16 & 0xFF); long back = e.Send(SCI_STYLEGETBACK, st), defBack = e.Send(SCI_STYLEGETBACK, STYLE_DEFAULT); return cache[st] = new("", Rgb(e.Send(SCI_STYLEGETFORE, st)), back == defBack ? pageBg : Rgb(back), e.Send(SCI_STYLEGETBOLD, st) != 0, e.Send(SCI_STYLEGETITALIC, st) != 0, e.Send(SCI_STYLEGETUNDERLINE, st) != 0, FontOf(e, st), e.Send(SCI_STYLEGETSIZEFRACTIONAL, st) / 100.0); }
        for (int i = 1; i <= bytes.Length; i++) { int st = i == bytes.Length ? -1 : (bytes[i] & 0xC0) == 0x80 ? cur : (int)e.Send(SCI_GETSTYLEINDEXAT, a + i); if (st == cur) continue; r.Add(Look(cur) with { Text = Encoding.UTF8.GetString(bytes, s, i - s) }); s = i; cur = st; } return r;
    }
    static unsafe string FontOf(SciEditor e, int st) { int n = (int)e.Send(SCI_STYLEGETFONT, st, 0); var b = new byte[n + 1]; fixed (byte* p = b) e.Send(SCI_STYLEGETFONT, st, (long)p); return Encoding.UTF8.GetString(b, 0, n); }

    sealed class PluginHost(MainWindow m, string module) : ICaretHost
    {
        public string CurrentFile => m.Doc.FullName; public IReadOnlyList<string> OpenFiles => [.. m.AllDocs.Select(d => d.FullName)]; public string Text { get => m.Ed.GetText(); set { using (m.Ed.Group()) m.Ed.ReplaceRangeMinimal(0, m.Ed.Length, value); } } public string Selection { get => m.Ed.Selected; set => m.Ed.ReplaceSel(value); } public bool HasSelection => m.Ed.HasSelection;
        public byte[] SelectionBytes { get => m.Ed.RangeBytes(m.Ed.SelStart, m.Ed.SelEnd).ToArray(); set { long a = m.Ed.SelStart; using (m.Ed.Group()) { m.Ed.Send(SCI_SETTARGETRANGE, a, m.Ed.SelEnd); m.Ed.SendBytes(SCI_REPLACETARGET, value.Length, value); } m.Ed.Select(a, a + value.Length); } }
        public bool ReadOnly => m.Doc.ReadOnly; public string LineEnding => m.Ed.EolText; public int TabWidth => (int)m.Ed.Send(SCI_GETTABWIDTH); public IReadOnlyList<StyledRun> StyledText(bool sel) => m.StyledRuns(sel); public long SendMessage(int msg, long w, long l) => m.Ed.Send(msg, w, l); public void NewDocument(string t) => m.NewDoc(t); public void Open(string p) => _ = App.Run(async () => await m.OpenAsync([p])); public void RunMenuCommand(int id) => m.Execute(id);
        public void AddToolbarButton(string g, string tip, Action run) { m._pluginTools.Add((64500 + m._pluginTools.Count, g, tip, run)); if (m._started) m.BuildToolbar(); }
        public void SetClipboard(string text, string? html, string? rtf) { var x = new List<(uint, byte[])>(); if (html != null) x.Add((Native.Html, HtmlFormat(html))); if (rtf != null) x.Add((Native.Rtf, Encoding.Latin1.GetBytes(rtf + "\0"))); Native.SetClipboard(m.Hwnd, text, Native.Shape.Stream, [.. x]); }
        static byte[] HtmlFormat(string frag) { const string H = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n", Pre = "<html><body><!--StartFragment-->", Post = "<!--EndFragment--></body></html>"; int h = string.Format(H, 0, 0, 0, 0).Length, f = Encoding.UTF8.GetByteCount(frag), s = h + Pre.Length; return Encoding.UTF8.GetBytes(string.Format(H, h, s + f + Post.Length, s, s + f) + Pre + frag + Post + "\0"); }
        public void Status(string t, bool error) => m.Flash(t, error); public Task MessageAsync(string t, string x) => m.InfoAsync(t, x); public Task<string?> PromptAsync(string t, string l, string v) => m.PromptAsync(t, l, v); public Task<string?> PickSaveFileAsync(string n) => m.PickSaveAsync(n, null); public void Post(Action a) => m.DispatcherQueue.TryEnqueue(() => { try { a(); } catch (Exception e) { App.Report(e); } });
        public string DataFolder { get { var d = System.IO.Path.Combine(AppPaths.Config, "pluginData", module); Directory.CreateDirectory(d); return d; } } public nint Window => m.Hwnd; public bool IsDark => CaretWindow.IsDark;
    }
}
