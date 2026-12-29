using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

/// <summary>Content with a button row pinned to the bottom.</summary>
public abstract class ToolWindow(string title, double w, double h, MainWindow m, bool resizable = true) : CaretWindow(title, w, h, m, resizable)
{
    protected MainWindow M => m; protected static AppSettings S => App.Settings;
    protected void Layout(FrameworkElement body, params UIElement[] buttons) => LayoutWith(body, null, buttons);
    protected void LayoutWith(FrameworkElement body, UIElement? left, params UIElement[] buttons)
    {
        var g = new Grid { Padding = new(20, 4, 20, 16), RowSpacing = 14 }; g.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.Children.Add(body); var r = Ui_.Row(8, buttons); r.HorizontalAlignment = HorizontalAlignment.Right; var foot = new Grid(); if (left != null) foot.Children.Add(left); foot.Children.Add(r); Grid.SetRow(foot, 1); g.Children.Add(foot); SetContent(g);
        Closed += (_, _) => { if (!M.IsClosed) M.Active.FocusEditor(); };
    }
    protected static ScrollViewer Scroll(UIElement e) => new() { Content = e, HorizontalScrollMode = ScrollMode.Disabled, Padding = new(0, 0, 12, 0) };
}

/// <summary>Column editor: inserts text or a number series into every row of a column.</summary>
public sealed partial class ColumnWindow : ToolWindow
{
    public ColumnWindow(MainWindow m) : base("Column Editor", 480, 560, m)
    {
        string text = ""; double first = 1, step = 1, rep = 1; int kind = 0, lead = 0, fmt = 0; bool upper = true; FrameworkElement num = null!, txt = null!; void Kind() { txt.Visibility = kind == 0 ? Visibility.Visible : Visibility.Collapsed; num.Visibility = kind == 1 ? Visibility.Visible : Visibility.Collapsed; }
        txt = Ui_.Box("Text to insert", "", v => text = v); num = Ui_.Stack(12, Ui_.Row(12, Ui_.Num("Initial number", 1, -1e15, 1e15, v => first = v, 130), Ui_.Num("Increase by", 1, -1e15, 1e15, v => step = v, 130), Ui_.Num("Repeat", 1, 1, 1e6, v => rep = v, 130)), Ui_.Combo("Leading", ["None", "Zeros", "Spaces"], 0, i => lead = i), Ui_.Combo("Format", ["Decimal", "Hexadecimal", "Octal", "Binary"], 0, i => fmt = i), Ui_.Check("Uppercase hexadecimal", true, v => upper = v)); Kind();
        var ok = Ui_.Btn("Insert", () => { m.InsertColumn(kind == 0 ? n => Enumerable.Repeat(text, n) : n => TextOps.NumberSeries((long)first, (long)step, (int)rep, new[] { 10, 16, 8, 2 }[fmt], upper, (TextOps.LeadKind)lead, n)); Close(); }, true);
        Layout(Scroll(Ui_.Stack(14, Ui_.Radio(null, ["Text", "Number"], 0, i => { kind = i; Kind(); }, 2), txt, num, Ui_.Styled("With a column selection, each selected row is filled. Otherwise the text goes at the caret's column, from this line to the end of the document.", "Subtle"))), ok, Ui_.Btn("Cancel", Close));
    }
}
public sealed partial class MainWindow
{
    public void InsertColumn(Func<int, IEnumerable<string>> make)
    {
        if (Doc.ReadOnly) return; var e = Ed; using (e.Group())
        {
            if (e.SelCount > 1 || e.IsRect) { var sel = Enumerable.Range(0, e.SelCount).Select(i => (a: e.Send(SCI_GETSELECTIONNSTART, i), b: e.Send(SCI_GETSELECTIONNEND, i), v: Math.Min(e.Send(SCI_GETSELECTIONNANCHORVIRTUALSPACE, i), e.Send(SCI_GETSELECTIONNCARETVIRTUALSPACE, i)))).OrderBy(x => x.a).ToList(); var t = make(sel.Count).ToList(); long at = sel[0].a; for (int i = sel.Count - 1; i >= 0; i--) e.ReplaceRange(sel[i].a, sel[i].b, new string(' ', (int)sel[i].v) + t[i]); e.GoTo(at); return; }
            int first = e.CurLine, n = e.LineCount - first; if (n > 1 && e.LineStart(e.LineCount - 1) == e.Length) n--; long col = e.Send(SCI_GETCOLUMN, e.SelStart), caret = e.SelStart; var rows = make(n).ToList(); for (int i = n - 1; i >= 0; i--) { long p = e.Send(SCI_FINDCOLUMN, first + i, col), c = e.Send(SCI_GETCOLUMN, p); e.Send(SCI_INSERTTEXT, p, new string(' ', (int)Math.Max(0, col - c)) + rows[i]); } e.GoTo(caret);
        }
    }
}

public sealed partial class CharRangeWindow : ToolWindow
{
    public CharRangeWindow(MainWindow m) : base("Find Characters in Range", 460, 430, m)
    {
        int kind = 0; double lo = 0, hi = 255; bool up = false, wrap = true; var status = Ui_.Styled("", "Subtle"); var range = Ui_.Row(12, Ui_.Num("From", 0, 0, 0x10FFFF, v => lo = v, 150), Ui_.Num("To", 255, 0, 0x10FFFF, v => hi = v, 150)); range.Visibility = Visibility.Collapsed;
        void Find()
        {
            var (a, b) = kind switch { 0 => (128, 0x10FFFF), 1 => (0, 127), _ => ((int)Math.Min(lo, hi), (int)Math.Max(lo, hi)) }; var v = m.Active; var t = v.Text().Text; int from = v.CharOf(up ? v.Ed.SelStart : v.Ed.SelEnd); int Scan(int s, int e) { if (!up) { for (int i = s; i < e;) { int c = CodeAt(t, i, out int n); if (c >= a && c <= b) return i; i += n; } } else for (int i = e - 1; i >= s; i--) { if (char.IsLowSurrogate(t[i]) && i > s && char.IsHighSurrogate(t[i - 1])) i--; int c = CodeAt(t, i, out _); if (c >= a && c <= b) return i; } return -1; }
            int hit = up ? Scan(0, from) : Scan(from, t.Length); bool w = false; if (hit < 0 && wrap) { hit = Scan(0, t.Length); w = hit >= 0; } if (hit < 0) { status.Text = "No character in that range."; return; } int code = CodeAt(t, hit, out int len); v.Ed.SelectAndShow(v.ByteOf(hit), v.ByteOf(hit + len)); status.Text = $"U+{code:X4}" + (w ? ", continued from the other end" : "");
        }
        Layout(Scroll(Ui_.Stack(12, Ui_.Radio("Characters", ["Non-ASCII (128 and up)", "ASCII (0 to 127)", "Custom range"], 0, i => { kind = i; range.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed; }), range, Ui_.Radio("Direction", ["Down", "Up"], 0, i => up = i == 1, 2), Ui_.Check("Wrap around", true, x => wrap = x), status)), Ui_.Btn("Find", Find, true), Ui_.Btn("Close", Close));
    }
    static int CodeAt(string t, int i, out int n) { if (char.IsHighSurrogate(t[i]) && i + 1 < t.Length && char.IsLowSurrogate(t[i + 1])) { n = 2; return char.ConvertToUtf32(t[i], t[i + 1]); } n = 1; return t[i]; }
}

public sealed partial class RunWindow : ToolWindow
{
    public RunWindow(MainWindow m) : base("Run", 560, 330, m)
    {
        var box = new ComboBox { Header = Ui_.L("The program to run"), IsEditable = true, HorizontalAlignment = HorizontalAlignment.Stretch }; foreach (var h in S.RunHistory) box.Items.Add(h); if (S.RunHistory.Count > 0) box.SelectedIndex = 0; box.Loaded += (_, _) => box.Focus(FocusState.Programmatic);
        void Run() { var t = box.Text; if (string.IsNullOrWhiteSpace(t)) return; MainWindow.Remember(S.RunHistory, t); Close(); m.RunCommandLine(t); } box.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Run(); } };
        var vars = new DropDownButton { Content = Ui_.L("Insert variable") }; var f = new MenuFlyout(); foreach (var v in new[] { "FULL_CURRENT_PATH", "CURRENT_DIRECTORY", "FILE_NAME", "NAME_PART", "EXT_PART", "CURRENT_WORD", "CURRENT_LINE", "CURRENT_COLUMN", "CURRENT_LINESTR", "NPP_DIRECTORY", "NPP_FULL_FILE_PATH" }) f.Items.Add(Ui_.Item($"$({v})", () => box.Text += $"$({v})")); vars.Flyout = f;
        Layout(Ui_.Stack(12, box, Ui_.Row(8, Ui_.Btn("Browse…", async () => { if (await m.PickOpenAsync(false, [".exe", ".com", ".cmd", ".bat", "*"]) is [var p, ..]) box.Text = $"\"{p}\""; }), vars), Ui_.Styled("Put quotes around paths that contain spaces, for example \"$(FULL_CURRENT_PATH)\".", "Subtle")), Ui_.Btn("Run", Run, true), Ui_.Btn("Save…", async () => { if (string.IsNullOrWhiteSpace(box.Text)) return; if (await ShortcutWindow.AskAsync(this, "Save command", "", default) is { } r) { App.Keys.Commands.Add(new() { Name = r.name, Key = r.key, Command = box.Text }); App.SaveKeys(); m.RebuildMenu(); } }), Ui_.Btn("Cancel", Close));
    }
}

public sealed partial class HashWindow : ToolWindow
{
    public HashWindow(MainWindow m, string algo, bool files) : base($"Generate {algo} digest{(files ? " from files" : "")}", 640, 520, m)
    {
        static TextBox Area(string h, bool ro) => new() { Header = h, AcceptsReturn = true, IsReadOnly = ro, TextWrapping = TextWrapping.NoWrap, FontFamily = new("Cascadia Mono"), VerticalAlignment = VerticalAlignment.Stretch, IsSpellCheckEnabled = false }; var src = Area(files ? "Files" : "Text", files); var res = Area(algo, true); var g = new Grid { RowSpacing = 12 }; foreach (var h in new[] { GridLength.Auto, new(1, GridUnitType.Star), new(1, GridUnitType.Star) }) g.RowDefinitions.Add(new() { Height = h }); Grid.SetRow(src, 1); Grid.SetRow(res, 2); g.Children.Add(src); g.Children.Add(res); bool each = false; string H(string t) => TextOps.Hash(algo, Encoding.UTF8.GetBytes(t));
        void Text() { var t = src.Text.Replace("\r\n", "\r").Replace('\r', '\n'); res.Text = t == "" ? "" : each ? string.Join("\r\n", t.Split('\n').Select(l => l == "" ? "" : H(l))) : H(t); }
        if (files) g.Children.Add(Ui_.Btn("Choose files…", async () => { var l = await m.PickOpenAsync(true); if (l.Length == 0) return; src.Text = string.Join("\r\n", l); res.Text = "Working…"; var o = new List<string>(); foreach (var f in l) try { o.Add($"{await TextOps.HashFileAsync(algo, f)}  {System.IO.Path.GetFileName(f)}"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { o.Add($"{System.IO.Path.GetFileName(f)}: {e.Message}"); } res.Text = string.Join("\r\n", o); }, true)); else { src.TextChanged += (_, _) => Text(); g.Children.Add(Ui_.Check("Treat each line as a separate string", false, v => { each = v; Text(); })); }
        Layout(g, Ui_.Btn("Copy to clipboard", () => { if (res.Text != "") m.Clip(res.Text); }), Ui_.Btn("Close", Close));
    }
}

/// <summary>Window › Windows…: every open document in one sortable list.</summary>
public sealed partial class WindowsWindow : ToolWindow
{
    readonly ListView _l = new() { SelectionMode = ListViewSelectionMode.Extended }; int _sort; bool _desc; readonly TextBlock _n = Ui_.Styled("", "Subtle");
    public WindowsWindow(MainWindow m) : base("Windows", 820, 520, m)
    {
        Button Head(string t, int k) { var b = new Button { Style = (Style)Application.Current.Resources["SubtleButton"], Content = Ui_.Styled(t, "Subtle"), HorizontalAlignment = HorizontalAlignment.Left }; b.Click += (_, _) => { _desc = _sort == k && !_desc; _sort = k; Fill(); }; return b; } var h = Cells(Head("Name", 1), Head("Path", 2), Head("Type", 3), Head("Size", 4)); h.Padding = new(10, 0, 12, 0); _l.DoubleTapped += (_, _) => Go(); _l.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Go(); } };
        LayoutWith(Trees.Frame(h, _l), _n, Ui_.Btn("Activate", Go, true), Ui_.Btn("Save", async () => { foreach (var x in Sel()) if (!await m.SaveAsync(x.d)) break; Fill(); }), Ui_.Btn("Close windows", async () => { foreach (var x in Sel()) if (!await m.CloseAsync(x.d, x.v)) break; Fill(); }), Ui_.Btn("Sort tabs", () => { var order = _l.Items.OfType<FrameworkElement>().Select(x => ((DocBuffer, EditorView))x.Tag).ToList(); foreach (var v in m.Views) { v.Docs.Clear(); v.Docs.AddRange(order.Where(x => x.Item2 == v).Select(x => x.Item1).OrderByDescending(d => d.Pinned)); v.Tabs.Refresh(true); } m.DocsChanged(); }), Ui_.Btn("OK", Close)); Fill();
    }
    static Grid Cells(params FrameworkElement[] c) => Ui_.Cols("*,2*,130,90", 10, c); List<(DocBuffer d, EditorView v)> Sel() => [.. _l.SelectedItems.OfType<FrameworkElement>().Select(x => ((DocBuffer, EditorView))x.Tag)]; void Go() { if (Sel() is [var x, ..]) { M.Activate(x.d, x.v); Close(); } }
    void Fill()
    {
        if (IsClosed) return; _l.Items.Clear(); var all = M.Views.SelectMany(v => v.Docs.Select(d => (d, v, n: M.With(d, e => e.Length)))); all = _sort switch { 1 => all.OrderBy(x => x.d.Name, StringComparer.CurrentCultureIgnoreCase), 2 => all.OrderBy(x => x.d.FullName, StringComparer.CurrentCultureIgnoreCase), 3 => all.OrderBy(x => x.d.Udl?.Name ?? x.d.Lang.Label), 4 => all.OrderBy(x => x.n), _ => all }; if (_desc) all = all.Reverse();
        static TextBlock T(string s) => new() { Text = s, TextTrimming = TextTrimming.CharacterEllipsis }; foreach (var (d, v, n) in all.ToList()) { var g = Cells(T((d.Dirty ? "*" : "") + d.Name), T(d.Directory ?? ""), T(d.Udl?.Name ?? d.Lang.Label), T(n.ToString("N0"))); g.Tag = (d, v); ToolTipService.SetToolTip(g, d.FullName); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(g, d.Name); _l.Items.Add(g); if (d == M.Active.Current && v == M.Active) _l.SelectedItem = g; } _n.Text = $"{_l.Items.Count} open"; _n.VerticalAlignment = VerticalAlignment.Center;
    }
}
