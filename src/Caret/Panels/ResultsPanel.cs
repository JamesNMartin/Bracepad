using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

/// <summary>Search results, shown in an editor like Notepad++ does: searches fold, files fold, matches are highlighted.</summary>
public sealed class ResultsPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "Results"; public override string Title => "Search results"; public override string Glyph => "\uE721"; public override string DefaultSide => "Bottom";
    SciEditor _ed = null!; readonly List<Row> _rows = []; nint _blank; bool _ready; (FindOptions, List<FileHits>, int)? _pending;
    sealed record Row(int Kind, string Path, DocBuffer? Doc, LineHit? Hit, int Nth = 0);   // 0 search, 1 file, 2 line
    const int StSearch = 1, StFile = 2, StNum = 3, Ind = 9; public bool HasFocus { get; private set; }
    protected override FrameworkElement Build()
    {
        _ed = new(); var e = _ed; e.Send(SCI_USEPOPUP, 0); NoNumbers(); e.Send(SCI_SETUNDOCOLLECTION, 0); e.Send(SCI_SETSCROLLWIDTH, 1); e.Send(SCI_SETSCROLLWIDTHTRACKING, 1); e.Send(SCI_SETCARETLINEVISIBLEALWAYS, 1);
        e.Notify += OnNotify; e.Control.Loaded += (_, _) => { e.Control.DispatcherQueue.TryEnqueue(NoNumbers); if (_ready) return; _ready = true; Style(); if (_pending is { } p) { _pending = null; Add(p.Item1, p.Item2, p.Item3); } };
        e.Control.PreviewKeyDown += (_, k) => { if (k.Key == Windows.System.VirtualKey.Enter) { k.Handled = true; Open(e.CurLine); } else if (k.Key == Windows.System.VirtualKey.Delete) { k.Handled = true; Remove(e.CurLine); } else if (k.Key == Windows.System.VirtualKey.Escape) { k.Handled = true; Main.Dock.Hide(this); Main.Active.FocusEditor(); } };
        e.Control.ContextRequested += (_, a) =>
        {
            a.Handled = true; var m = new MenuFlyout(); m.Items.Add(Ui_.Item("Find in these search results…", () => Main.OpenFind(0))); m.Items.Add(new MenuFlyoutSeparator()); m.Items.Add(Ui_.Item("Fold all", () => FoldAll(0))); m.Items.Add(Ui_.Item("Unfold all", () => FoldAll(1))); m.Items.Add(new MenuFlyoutSeparator());
            m.Items.Add(Ui_.Item("Copy selected lines", () => CopyLines(false))); m.Items.Add(Ui_.Item("Copy selected pathnames", () => CopyLines(true))); m.Items.Add(Ui_.Item("Select all", () => e.Send(SCI_SELECTALL))); m.Items.Add(Ui_.Item("Open selected pathnames", async () => await App.Run(async () => await Main.OpenAsync([.. Paths()])))); m.Items.Add(Ui_.Item("Clear all", Clear)); m.Items.Add(new MenuFlyoutSeparator());
            var w = new ToggleMenuFlyoutItem { Text = Ui_.L("Word wrap long lines"), IsChecked = App.Settings.SearchResultsWrap }; w.Click += (_, _) => { App.Settings.SearchResultsWrap = w.IsChecked; e.Send(SCI_SETWRAPMODE, w.IsChecked ? 1 : 0); }; m.Items.Add(w); var pg = new ToggleMenuFlyoutItem { Text = Ui_.L("Purge for every search"), IsChecked = App.Settings.SearchResultsPurge }; pg.Click += (_, _) => App.Settings.SearchResultsPurge = pg.IsChecked; m.Items.Add(pg);
            if (a.TryGetPosition(e.Control, out var p)) m.ShowAt(e.Control, p); else m.ShowAt(e.Control);
        };
        return e.Control;
    }
    /// <summary>The control puts its own margins back when it loads, zooms or changes theme, so this also runs after painting (not during it: that redraw would be lost).</summary>
    internal long NumberWidth => _ed.Send(SCI_GETMARGINWIDTHN, 0);
    void NoNumbers() { for (int i = 0; i < 2; i++) if (_ed.Send(SCI_GETMARGINWIDTHN, i) != 0) _ed.Send(SCI_SETMARGINWIDTHN, i, 0); }
    void OnNotify(SciEditor s, in SciNotification n) { if (n.Code is SCN_ZOOM or SCN_PAINTED && (NumberWidth != 0 || _ed.Send(SCI_GETMARGINWIDTHN, 1) != 0)) _ed.Control.DispatcherQueue.TryEnqueue(NoNumbers); if (n.Code == SCN_DOUBLECLICK) Open(_ed.LineOf(n.Position)); else if (n.Code == SCN_FOCUSIN) HasFocus = true; else if (n.Code == SCN_FOCUSOUT) HasFocus = false; }
    public override void ThemeChanged() { if (_ready) Style(); }
    void Style()
    {
        var t = App.Themes.Current; var plain = new DocBuffer { Lang = App.Languages.Normal }; Styler.ApplyStyles(_ed, plain, ref _blank); var ls = t.Lexer("searchResult") ?? App.Themes.Model.Lexer("searchResult"); uint C(string n, bool back, uint d) => (ls?.Styles.FirstOrDefault(s => s.Name.Contains(n, StringComparison.OrdinalIgnoreCase)) is { } s ? back ? s.Bg : s.Fg : null) ?? d;
        bool dk = CaretWindow.IsDark; void St(int id, uint fg, bool bold) { _ed.Send(SCI_STYLESETFORE, id, SciEditor.Bgr(Styler.Readable(fg, dk ? 0x202020u : 0xFFFFFFu))); _ed.Send(SCI_STYLESETBOLD, id, bold ? 1 : 0); }
        St(StSearch, C("Search Header", false, 0x000080), true); St(StFile, C("File Header", false, 0x008000), false); St(StNum, C("Line Number", false, 0x808080), false); _ed.Indicator(Ind, INDIC_ROUNDBOX, dk ? 0xFFB347u : 0xFFA500u, 90, 160); _ed.Send(SCI_SETMARGINWIDTHN, 0, 0); _ed.Send(SCI_SETMARGINWIDTHN, 1, 0); _ed.Send(SCI_SETMARGINTYPEN, 2, 0); _ed.Send(SCI_SETMARGINMASKN, 2, SC_MASK_FOLDERS); _ed.Send(SCI_SETMARGINSENSITIVEN, 2, 1); _ed.Send(SCI_SETWRAPMODE, App.Settings.SearchResultsWrap ? 1 : 0); _ed.ReadOnly = true;
    }
    public void Add(FindOptions o, List<FileHits> hits, int searched)
    {
        _ = View; if (!_ready) { _pending = (o, hits, searched); return; } if (App.Settings.SearchResultsPurge) Clear(); int total = hits.Sum(h => h.Count); var sb = new StringBuilder(); var rows = new List<Row>(); var styles = new List<(int len, int st)>(); var marks = new List<(int, int)>(); int bytes = 0;
        void Put(string s, int st) { int n = Encoding.UTF8.GetByteCount(s); sb.Append(s); bytes += n; styles.Add((n, st)); }
        var mode = o.Mode switch { SearchMode.Regex => "RegEx", SearchMode.Extended => "Extended", _ => "Normal" } + (o.MatchCase ? "/Case" : "") + (o.WholeWord ? "/Word" : ""); Put($"Search \"{o.Find.WithEol("⏎")}\" ({total:N0} hit{(total == 1 ? "" : "s")} in {hits.Count:N0} file{(hits.Count == 1 ? "" : "s")} of {searched:N0} searched) [{mode}]\n", StSearch); rows.Add(new(0, "", null, null));
        foreach (var f in hits)
        {
            Put($"  {f.Path} ({f.Count:N0} hit{(f.Count == 1 ? "" : "s")})\n", StFile); rows.Add(new(1, f.Path, f.Tag as DocBuffer, null)); foreach (var h in f.Lines)
            {
                for (int k = 0; k < (App.Settings.OneEntryPerLine ? 1 : h.Ranges.Count); k++)
                {
                    Put($"\tLine {h.Line + 1}: ", StNum); int off = 0; var text = h.Text; if (text.Length > 2000) { off = Math.Max(0, h.Ranges[k].Start - 200); text = text.Substring(off, Math.Min(2000, text.Length - off)); } foreach (var (s, n) in App.Settings.OneEntryPerLine ? h.Ranges : [h.Ranges[k]]) { int a = Math.Clamp(s - off, 0, text.Length), b = Math.Clamp(s + n - off, a, text.Length); if (b > a) marks.Add((bytes + Encoding.UTF8.GetByteCount(text.AsSpan(0, a)), Encoding.UTF8.GetByteCount(text.AsSpan(a, b - a)))); }
                    Put(text.Replace('\0', ' ') + "\n", 0); rows.Add(new(2, f.Path, f.Tag as DocBuffer, h, k));
                }
            }
        }
        // New searches go on top.
        _ed.ReadOnly = false; for (int l = 0; l < Math.Min(_rows.Count, 200000); l++) if (_rows[l].Kind == 0 && (_ed.Send(SCI_GETFOLDEXPANDED, l) != 0)) _ed.Send(SCI_FOLDLINE, l, SC_FOLDACTION_CONTRACT);
        var data = Encoding.UTF8.GetBytes(sb.ToString()); _ed.SendBytes(SCI_INSERTTEXT, 0, [.. data, 0]); _ed.Send(SCI_STARTSTYLING, 0); foreach (var (n, st) in styles) _ed.Send(SCI_SETSTYLING, n, st); foreach (var (a, n) in marks) _ed.FillIndicator(Ind, a, n);
        for (int l = 0; l < rows.Count; l++) _ed.Send(SCI_SETFOLDLEVEL, l, SC_FOLDLEVELBASE + rows[l].Kind | (rows[l].Kind < 2 ? SC_FOLDLEVELHEADERFLAG : 0)); _rows.InsertRange(0, rows); _ed.ReadOnly = true; _ed.GoTo(0); _ed.Send(SCI_SETFIRSTVISIBLELINE, 0); if (total == 0) return;
    }
    public void Clear() { if (!_ready) return; _ed.ReadOnly = false; _ed.Send(SCI_CLEARALL); _ed.ReadOnly = true; _rows.Clear(); }
    void Remove(int l) { if (l >= _rows.Count) return; int e = l + 1; while (e < _rows.Count && _rows[e].Kind > _rows[l].Kind) e++; long a = _ed.LineStart(l), b = _ed.LineStart(e); _ed.ReadOnly = false; _ed.Send(SCI_DELETERANGE, a, b - a); _ed.ReadOnly = true; _rows.RemoveRange(l, e - l); }
    void FoldAll(int act) { for (int l = 0; l < _rows.Count; l++) if (_rows[l].Kind == 1) _ed.Send(SCI_FOLDLINE, l, act); }
    IEnumerable<Row> SelRows() { int a = _ed.LineOf(_ed.SelStart), b = _ed.LineOf(_ed.SelEnd); if (b > a && _ed.LineStart(b) == _ed.SelEnd) b--; return a >= _rows.Count ? [] : _rows.Skip(a).Take(b - a + 1); }
    IEnumerable<string> Paths() => (SelRows().Any(r => r.Path != "") ? SelRows() : _rows).Select(r => r.Path).Where(p => p != "").Distinct(); void CopyLines(bool paths) => Main.Clip(string.Join("\r\n", paths ? Paths() : SelRows().Where(r => r.Hit != null).Select(r => r.Hit!.Text)));
    void Open(int l) { if (l < 0 || l >= _rows.Count) return; var r = _rows[l]; if (r.Hit == null) { _ed.Send(SCI_TOGGLEFOLD, l); return; } _ed.Select(_ed.LineStart(l), _ed.LineEnd(l)); _ = App.Run(() => GoAsync(r)); }
    async Task GoAsync(Row r)
    {
        var d = r.Doc != null && Main.AllDocs.Contains(r.Doc) ? r.Doc : System.IO.Path.IsPathRooted(r.Path) ? (await Main.OpenAsync([r.Path])).FirstOrDefault() : null; if (d == null) { if (!System.IO.Path.IsPathRooted(r.Path)) Main.Flash("That document is no longer open."); return; } Main.Activate(d, Main.Active.Docs.Contains(d) ? Main.Active : Main.Views.First(v => v.Docs.Contains(d)));
        var e = Main.Ed; if (r.Hit!.Line >= e.LineCount) { Main.Flash("The document changed since the search."); return; } var t = e.LineText(r.Hit.Line); var (s, n) = r.Hit.Ranges[Math.Min(r.Nth, r.Hit.Ranges.Count - 1)]; s = Math.Min(s, t.Length); n = Math.Min(n, t.Length - s); long a = e.LineStart(r.Hit.Line) + Encoding.UTF8.GetByteCount(t.AsSpan(0, s)); e.SelectAndShow(a, a + Encoding.UTF8.GetByteCount(t.AsSpan(s, n)));
    }
    public void Step(int dir) { if (!_ready || _rows.Count == 0) { Main.Flash("There are no search results."); return; } int l = _ed.CurLine; for (int i = 0; i < _rows.Count; i++) { l = (l + dir + _rows.Count) % _rows.Count; if (_rows[l].Hit != null) { _ed.Send(SCI_ENSUREVISIBLE, l); _ed.GoTo(_ed.LineStart(l)); Open(l); return; } } }
    public override void FocusContent() => _ed.Control.Focus(FocusState.Programmatic);
}
