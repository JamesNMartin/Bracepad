using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Ui_;
namespace Caret;

/// <summary>User Defined Language editor. Changes show in open documents while you type.</summary>
public sealed partial class UdlWindow : ToolWindow
{
    readonly ComboBox _pick = new() { MinWidth = 220, Header = Ui_.L("User language") }; readonly TextBox _ext; readonly CheckBox _case, _dark; readonly SelectorBar _tabs = new(); readonly ContentControl _page = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; readonly DispatcherQueueTimer _save; UdlDefinition? _u; bool _busy; readonly HashSet<UdlDefinition> _dirty = [];
    static readonly string[] Pages = ["Folder & Default", "Keywords Lists", "Comment & Number", "Operators & Delimiters"];
    public UdlWindow(MainWindow m) : base("User Defined Language", 980, 760, m)
    {
        _save = Timer(400, Flush); _ext = Box("Extensions", "", v => { if (_busy || _u == null) return; _u.Extensions = v; Touch(); }, 200, "abc def"); _case = Check("Ignore case", false, v => { if (_busy || _u == null) return; _u.CaseIgnored = v; Touch(); }); _dark = Check("Made for dark mode", false, v => { if (_busy || _u == null) return; _u.DarkModeTheme = v; Touch(); });
        _pick.SelectionChanged += (_, _) => { if (!_busy) Load((_pick.SelectedItem as ComboBoxItem)?.Tag as UdlDefinition); }; foreach (var p in Pages) _tabs.Items.Add(new SelectorBarItem { Text = Ui_.L(p) }); _tabs.SelectionChanged += (_, _) => Page();
        foreach (var c in new FrameworkElement[] { _case, _dark }) c.VerticalAlignment = VerticalAlignment.Bottom; var top = Stack(10, Row(12, _pick, _ext, _case, _dark), Row(8, Btn("Create new…", () => NewAsync(null)), Btn("Save as…", () => _u == null ? Task.CompletedTask : NewAsync(_u)), Btn("Rename…", RenameAsync), Btn("Remove", RemoveAsync), Btn("Import…", ImportAsync), Btn("Export…", ExportAsync)), _tabs);
        var g = new Grid { RowSpacing = 8 }; g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); Grid.SetRow(_page, 1); g.Children.Add(top); g.Children.Add(_page); Layout(g, Btn("Close", Close)); Closed += (_, _) => { if (_dirty.Count > 0) Flush(); }; _tabs.SelectedItem = _tabs.Items[0]; Fill(m.Doc.Udl);
    }
    void Fill(UdlDefinition? sel) { _busy = true; _pick.Items.Clear(); foreach (var u in App.Udls.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)) { var i = new ComboBoxItem { Content = u.Name + (App.Udls.Count(x => x.Name == u.Name) > 1 && u.DarkModeTheme ? " (dark)" : ""), Tag = u }; _pick.Items.Add(i); if (u == sel) _pick.SelectedItem = i; } if (_pick.SelectedItem == null && _pick.Items.Count > 0) _pick.SelectedIndex = 0; _busy = false; Load((_pick.SelectedItem as ComboBoxItem)?.Tag as UdlDefinition); }
    void Load(UdlDefinition? u) { _u = u; _busy = true; _ext.Text = u?.Extensions ?? ""; _case.IsChecked = u?.CaseIgnored == true; _dark.IsChecked = u?.DarkModeTheme == true; foreach (Control c in new Control[] { _ext, _case, _dark }) c.IsEnabled = u != null; _busy = false; Page(); }
    void Touch() { if (_u == null) return; _dirty.Add(_u); _save.Stop(); _save.Start(); }
    static string FileFor(UdlDefinition u) => System.IO.Path.Combine(AppPaths.Udls, string.Concat(u.Name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + (u.DarkModeTheme ? ".dark" : "") + ".udl.xml");
    /// <summary>Built-in definitions and several-in-one files are never written to; the edited copy goes to the user folder, which wins when loading.</summary>
    static string Target(UdlDefinition u) => u.FilePath is { } f && f.StartsWith(AppPaths.Udls + "\\", StringComparison.OrdinalIgnoreCase) && App.Udls.Count(x => x.FilePath == f) == 1 ? f : FileFor(u);
    void Flush() { foreach (var u in _dirty) { try { u.Save(Target(u)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Report(e); } foreach (var v in M.Views) if (v.Current?.Udl == u) v.Relex(); foreach (var d in M.AllDocs) if (d.Udl == u && M.Views.All(v => v.Current != d)) d.Prepared = false; } _dirty.Clear(); }
    string? Valid(string v, UdlDefinition? self) => v.Trim() == "" ? "Enter a name." : App.Udls.Any(x => x != self && x.Name.Equals(v.Trim(), StringComparison.OrdinalIgnoreCase)) ? "That name is already used." : null;
    async Task NewAsync(UdlDefinition? from) { if (await PromptAsync(from == null ? "Create new language" : "Save as", "Name", from == null ? "" : from.Name + " copy", "Create", v => Valid(v, null)) is not { } n) return; var u = from?.Clone() ?? Blank(); u.Name = n.Trim(); u.FilePath = null; App.Udls.Add(u); u.Save(FileFor(u)); M.RebuildMenu(); Fill(u); }
    static UdlDefinition Blank() { var u = new UdlDefinition { DarkModeTheme = App.Themes.Current.IsDark }; var d = App.Themes.Current.Default; foreach (var s in u.Styles) { s.Fg = d.Fg ?? 0; s.Bg = d.Bg ?? 0xFFFFFF; } return u; }
    async Task RenameAsync() { if (_u is not { } u || await PromptAsync("Rename", "Name", u.Name, "Rename", v => Valid(v, u)) is not { } n) return; Flush(); var old = u.FilePath; bool own = old != null && old == Target(u) && File.Exists(old); u.Name = n.Trim(); u.FilePath = null; u.Save(FileFor(u)); if (own && !old!.Equals(u.FilePath, StringComparison.OrdinalIgnoreCase)) File.Delete(old); M.RebuildMenu(); M.UpdateAll(); Fill(u); }
    async Task RemoveAsync()
    {
        if (_u is not { } u) return; bool own = u.FilePath != null && u.FilePath.StartsWith(AppPaths.Config + "\\", StringComparison.OrdinalIgnoreCase); if (!own) { await InfoAsync("Remove", $"\"{u.Name}\" comes with Bracepad and can't be removed."); return; } if (App.Udls.Count(x => x.FilePath == u.FilePath) > 1) { await InfoAsync("Remove", $"\"{u.Name}\" shares its file with other languages. Edit {u.FilePath} to remove it."); return; }
        if (!await ConfirmAsync("Remove", $"Move \"{u.Name}\" to the recycle bin?", "Remove")) return; if (File.Exists(u.FilePath) && !Native.Recycle(Hwnd, u.FilePath!)) { await InfoAsync("Remove", "Windows could not move the file to the recycle bin."); return; } _dirty.Remove(u); App.LoadUdls(); foreach (var d in M.AllDocs.Where(d => d.Udl == u).ToList()) { if (App.Udl(u.Name) is { } b) { d.Udl = b; d.Prepared = false; } else M.SetLanguage(d, App.Languages.Normal); } foreach (var v in M.Views) v.Relex(); M.RebuildMenu(); Fill(null);
    }
    async Task ImportAsync() { int n = 0; UdlDefinition? last = null; foreach (var f in await M.PickOpenAsync(true, [".xml"])) try { foreach (var u in UdlDefinition.Load(f)) { if (App.Udls.Any(x => x.Name == u.Name && x.DarkModeTheme == u.DarkModeTheme)) { if (!await ConfirmAsync("Import", $"\"{u.Name}\" already exists. Import it as a copy?", "Import copy")) continue; int i = 2; var b = u.Name; while (App.Udls.Any(x => x.Name == u.Name)) u.Name = $"{b} {i++}"; } u.FilePath = null; u.Save(FileFor(u)); App.Udls.Add(u); last = u; n++; } } catch (Exception e) when (e is System.Xml.XmlException or IOException) { await InfoAsync("Import", $"{f}\n\n{e.Message}"); } if (n > 0) { M.RebuildMenu(); Fill(last); } Show(); }
    async Task ExportAsync() { if (_u is not { } u || await M.PickSaveAsync(u.Name + ".xml", null) is not { } f) return; var c = u.Clone(); c.Save(f); Show(); }

    void Page()
    {
        if (_u is not { } u) { _page.Content = Text("Create a language to begin.", "Subtle"); return; }
        _page.Content = Scroll(_tabs.Items.IndexOf(_tabs.SelectedItem) switch
        {
            1 => Two([.. Enumerable.Range(0, 8).Select(i => Card($"{Ord(i + 1)} group", StyleBtn(4 + i), Check("Prefix mode", u.Prefix[i], v => { u.Prefix[i] = v; Touch(); }), Area(null, $"Keywords{i + 1}", 120)))]),
            2 => Comments(), 3 => Operators(),
            _ => Stack(12, Card("Default style", StyleBtn(0)), Two(Folder("Folding in code 1 style", 13, "Folders in code1", null), Folder("Folding in code 2 style (separators needed)", 14, "Folders in code2", null), Folder("Folding in comment style", 15, "Folders in comment", null), Card("Options", Check("Fold compact (fold empty lines too)", u.FoldCompact, v => { u.FoldCompact = v; Touch(); }))))
        });
    }
    static string Ord(int i) => i switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => i + "th" };
    static Grid Two(params UIElement[] c) { var g = Cols("*,*", 12); g.RowSpacing = 12; for (int i = 0; i < c.Length; i++) { if (i % 2 == 0) g.RowDefinitions.Add(new() { Height = GridLength.Auto }); Grid.SetRow((FrameworkElement)c[i], i / 2); Grid.SetColumn((FrameworkElement)c[i], i % 2); g.Children.Add(c[i]); } return g; }
    TextBox Area(string? h, string list, double height = 0) { var u = _u!; var b = new TextBox { Header = h, Text = u.Lists[list], AcceptsReturn = height > 0, TextWrapping = height > 0 ? TextWrapping.Wrap : TextWrapping.NoWrap, IsSpellCheckEnabled = false }; if (height > 0) b.Height = height; b.TextChanged += (_, _) => { u.Lists[list] = b.Text.Replace("\r", "\r\n"); Touch(); }; return b; }
    Border Folder(string t, int style, string list, UIElement? extra) => Card(t, StyleBtn(style), Area("Open", list + ", open"), Area("Middle", list + ", middle"), Area("Close", list + ", close"), extra);
    /// <summary>A box for one numbered slot of a combined list such as "00// 01 02((EOL))".</summary>
    TextBox Slot(string h, string list, int count, int i) { var u = _u!; var b = new TextBox { Header = h, Text = string.Join(' ', UdlDefinition.Slots(u.Lists[list], count)[i]), IsSpellCheckEnabled = false }; b.TextChanged += (_, _) => { var s = UdlDefinition.Slots(u.Lists[list], count); s[i] = [.. UdlDefinition.Tokens(b.Text, false)]; u.Lists[list] = string.Join(' ', s.Select((l, k) => l.Count == 0 ? $"{k:00}" : string.Join(' ', l.Select(x => $"{k:00}{x}")))); Touch(); }; return b; }
    UIElement Comments()
    {
        var u = _u!; return Stack(12, Two(Card("Line comment", StyleBtn(2), Slot("Open", "Comments", 5, 0), Slot("Continue character", "Comments", 5, 1), Slot("Close", "Comments", 5, 2), Radio("Position", ["Anywhere", "Only at the start of a line", "Allow leading blanks"], u.LineCommentPosition, i => { u.LineCommentPosition = i; Touch(); })), Card("Block comment", StyleBtn(1), Slot("Open", "Comments", 5, 3), Slot("Close", "Comments", 5, 4), Check("Fold comments", u.FoldComments, v => { u.FoldComments = v; Touch(); }))),
            Card("Number", StyleBtn(3), Two(Area("Prefix 1", "Numbers, prefix1"), Area("Prefix 2", "Numbers, prefix2"), Area("Extras 1", "Numbers, extras1"), Area("Extras 2", "Numbers, extras2"), Area("Suffix 1", "Numbers, suffix1"), Area("Suffix 2", "Numbers, suffix2"), Area("Range", "Numbers, range")), Radio("Decimal separator", ["Dot", "Comma", "Both"], u.DecimalSeparator, i => { u.DecimalSeparator = i; Touch(); }, 3)));
    }
    UIElement Operators() => Stack(12, Card("Operators", StyleBtn(12), Area("Operators 1 (no separators needed)", "Operators1"), Area("Operators 2 (separators needed)", "Operators2")), Two([.. Enumerable.Range(0, 8).Select(i => Card($"Delimiter {i + 1}", StyleBtn(16 + i), Slot("Open", "Delimiters", 24, i * 3), Slot("Escape", "Delimiters", 24, i * 3 + 1), Slot("Close", "Delimiters", 24, i * 3 + 2)))]));

    static readonly (string, int)[] Nest = [.. Enumerable.Range(0, 8).Select(i => ($"Delimiter {i + 1}", 1 << i)), ("Comment", 0x100), ("Comment line", 0x200), .. Enumerable.Range(0, 8).Select(i => ($"Keyword {i + 1}", 0x400 << i)), ("Folder in code 2 open", 0x40000), ("Folder in code 2 middle", 0x80000), ("Folder in code 2 close", 0x100000), ("Folder in comment open", 0x200000), ("Folder in comment middle", 0x400000), ("Folder in comment close", 0x800000), ("Operators 1", 0x1000000), ("Operators 2", 0x2000000), ("Numbers", 0x4000000)];
    Button StyleBtn(int i)
    {
        var u = _u!; var s = u.Styles[i]; return Btn("Style…", async () =>
        {
            var p = Stack(12); ColorButton C(string n, uint v, Action<uint> set) { var c = new ColorButton(n, v); c.Picked += x => { set(x); Touch(); }; return c; } void Bit(int b, bool v) { s.ColorStyle = s.ColorStyle & ~b | (v ? b : 0); Touch(); }
            p.Children.Add(Row(12, C("Foreground", s.Fg, v => s.Fg = v), Check("Use it", s.UseFg, v => Bit(1, v)))); p.Children.Add(Row(12, C("Background", s.Bg, v => s.Bg = v), Check("Use it", s.UseBg, v => Bit(2, v)))); var fonts = new[] { "(default)" }.Concat(Fonts.Names).ToList(); if (s.FontName != "" && !fonts.Contains(s.FontName)) fonts.Add(s.FontName); p.Children.Add(Combo("Font", fonts, s.FontName == "" ? 0 : fonts.IndexOf(s.FontName), k => { s.FontName = k == 0 ? "" : fonts[k]; Touch(); })); p.Children.Add(Num("Size (0 for the default)", s.FontSize ?? 0, 0, 72, v => { s.FontSize = v <= 0 ? null : (int)v; Touch(); }));
            CheckBox F(string t, int b) => Check(t, (s.FontStyle & b) != 0, v => { s.FontStyle = s.FontStyle & ~b | (v ? b : 0); Touch(); }); p.Children.Add(Row(8, F("Bold", 1), F("Italic", 2), F("Underline", 4))); if (i is 1 or 2 or >= 16) p.Children.Add(Stack(4, Head("Allow inside this"), Two([.. Nest.Select(n => Check(n.Item1, (s.Nesting & n.Item2) != 0, v => { s.Nesting = s.Nesting & ~n.Item2 | (v ? n.Item2 : 0); Touch(); }))])));
            await DialogAsync("Style: " + s.Name.ToLowerInvariant(), new ScrollViewer { Content = p, MaxHeight = 480, Padding = new(0, 0, 14, 0) }, null, null, "Close", ContentDialogButton.Close);
        });
    }
}
