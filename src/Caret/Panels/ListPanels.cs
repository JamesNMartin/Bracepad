using System.Globalization;
using System.Text;
using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

public sealed class DocListPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "DocList"; public override string Title => "Document List"; public override string Glyph => "\uE8FD"; public override int CommandId => Caret.Core.CommandId.DocumentList;
    readonly ListView _l = new() { SelectionMode = ListViewSelectionMode.Extended }; readonly StackPanel _head = new() { Orientation = Orientation.Horizontal, Spacing = 4 }; int _sort; bool _desc, _queued;
    protected override FrameworkElement Build()
    {
        _l.ContextRequested += (_, e) => { var sel = Picked(); var row = Row(e.OriginalSource); if (row is not { } r) return; e.Handled = true; if (!sel.Contains(r)) { _l.SelectedItems.Clear(); sel = [r]; } var m = sel.Count > 1 ? Many(sel) : Main.TabMenu(r.d, r.v); if (sel.Count == 1) Main.Activate(r.d, r.v); if (e.TryGetPosition(_l, out var p)) m.ShowAt(_l, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = p }); else m.ShowAt(_l); };
        _l.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter && Picked() is [var r, ..]) { e.Handled = true; Main.Activate(r.d, r.v); } else if (e.Key == Windows.System.VirtualKey.Delete && Picked() is { Count: > 0 } s) { e.Handled = true; _ = App.Run(async () => { foreach (var x in s) if (!await Main.CloseAsync(x.d, x.v)) break; }); } };
        void H(string t, int k) { var b = new Button { Style = (Style)Application.Current.Resources["SubtleButton"], Content = Ui_.Styled(t, "Subtle") }; b.Click += (_, _) => { if (_sort == k) { if (_desc) { _sort = 0; _desc = false; } else _desc = true; } else { _sort = k; _desc = false; } Render(); }; _head.Children.Add(b); } H("Name", 1); H("Ext.", 2); H("Path", 3); return Trees.Frame(_head, _l);
    }
    List<(DocBuffer d, EditorView v)> Picked() => [.. _l.SelectedItems.OfType<FrameworkElement>().Select(x => ((DocBuffer, EditorView))x.Tag)]; static (DocBuffer d, EditorView v)? Row(object s) { for (var o = s as DependencyObject; o != null; o = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(o)) { if (o is FrameworkElement { Tag: ValueTuple<DocBuffer, EditorView> t }) return t; if (o is ListViewItem { Content: FrameworkElement { Tag: ValueTuple<DocBuffer, EditorView> u } }) return u; } return null; }
    MenuFlyout Many(List<(DocBuffer d, EditorView v)> s) { var m = new MenuFlyout(); m.Items.Add(Ui_.Item("Close selected files", () => _ = App.Run(async () => { foreach (var x in s) if (!await Main.CloseAsync(x.d, x.v)) break; }))); m.Items.Add(Ui_.Item("Close other files", () => _ = App.Run(async () => { foreach (var v in Main.Views) foreach (var d in v.Docs.ToArray()) if (!s.Contains((d, v)) && !await Main.CloseAsync(d, v)) return; }))); m.Items.Add(Ui_.Item("Copy selected names", () => Main.Clip(string.Join("\r\n", s.Select(x => x.d.Name))))); m.Items.Add(Ui_.Item("Copy selected pathnames", () => Main.Clip(string.Join("\r\n", s.Select(x => x.d.FullName))))); return m; }
    public override void Shown() => Render(); public override void DocsChanged() => Queue(); public override void DocActivated() => Queue();
    void Queue() { if (_queued || !IsVisible) return; _queued = true; Main.DispatcherQueue.TryEnqueue(() => { _queued = false; Render(); }); }
    void Render()
    {
        _l.Items.Clear(); FrameworkElement? cur = null;
        foreach (var v in Main.Views)
        {
            if (v.Docs.Count == 0) continue; if (Main.TwoViews) _l.Items.Add(new ListViewHeaderItem { Content = v.Index == 0 ? "View 1" : "View 2", IsHitTestVisible = false, MinHeight = 28, FontSize = 12 }); IEnumerable<DocBuffer> l = v.Docs; Func<DocBuffer, string> key = _sort switch { 1 => d => d.Name, 2 => d => System.IO.Path.GetExtension(d.Name), _ => d => d.FullName }; if (_sort != 0) l = _desc ? l.OrderByDescending(key, StringComparer.CurrentCultureIgnoreCase) : l.OrderBy(key, StringComparer.CurrentCultureIgnoreCase);
            foreach (var d in l)
            {
                var icon = new FontIcon { FontSize = 13, Glyph = d.Monitoring ? "\uE7B3" : d.ReadOnly ? "\uE72E" : d.Dirty ? "\uE74E" : "\uE8A5" }; if (d.Dirty) icon.Style = (Style)Application.Current.Resources["AccentGlyph"]; var name = new TextBlock { Text = System.IO.Path.GetFileNameWithoutExtension(d.Name) is { Length: > 0 } s && !d.IsUntitled ? s : d.Name, TextTrimming = TextTrimming.CharacterEllipsis }; if (DocTabs.TintRgb(d) is { } tint) icon.Foreground = Ui_.Brush(tint); var ext = Ui_.Styled(d.IsUntitled ? "" : System.IO.Path.GetExtension(d.Name), "Subtle"); ext.VerticalAlignment = VerticalAlignment.Center;
                var r = Ui_.Cols("auto,*,auto", 8, icon, name, ext); r.Tag = (d, v); r.Background = Ui_.Brush(0, 0); r.Padding = new(0, 5, 0, 5); ToolTipService.SetToolTip(r, d.FullName); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(r, d.Name + (d.Dirty ? ", modified" : "")); r.Tapped += (_, _) => { if (_l.SelectedItems.Count <= 1) Main.Activate(d, v); }; _l.Items.Add(r); if (d == Main.Active.Current && v == Main.Active) cur = r;
            }
        }
        if (cur != null) { _l.SelectedItem = cur; _l.ScrollIntoView(cur); }
    }
}

public sealed class ClipboardPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "Clipboard"; public override string Title => "Clipboard History"; public override string Glyph => "\uE77F"; public override string DefaultSide => "Right"; public override int CommandId => Caret.Core.CommandId.ClipboardPanel;
    readonly ListView _l = new() { SelectionMode = ListViewSelectionMode.Single }; readonly List<string> _items = []; readonly TextBlock _empty = Ui_.Styled("Text you copy while this panel is open appears here. Double-click an entry to paste it.", "Subtle");
    protected override FrameworkElement Build()
    {
        _l.DoubleTapped += (_, _) => Paste(); _l.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Paste(); } else if (e.Key == Windows.System.VirtualKey.Delete && _l.SelectedIndex is >= 0 and var i) { _items.RemoveAt(i); Render(); } };
        _empty.Margin = new(12); _empty.VerticalAlignment = VerticalAlignment.Top; var g = new Grid(); g.Children.Add(_l); g.Children.Add(_empty); return Trees.Frame(Ui_.Row(2, Ui_.Icon("\uE77F", "Paste", Paste), Ui_.Icon("\uE74D", "Clear history", () => { _items.Clear(); Render(); })), g);
    }
    void Paste() { if (_l.SelectedIndex is >= 0 and var i && !Main.Doc.ReadOnly) { Main.Paste(_items[i]); Main.Active.FocusEditor(); } }
    public override void Shown() { Main.WatchClipboard(Read); Read(); } public override void Hidden() { Main.WatchClipboard(null); }
    void Read() { if (Native.GetClipboardText(Main.Hwnd) is not { text.Length: > 0 } c || c.text.Length > 10_000_000) return; _items.Remove(c.text); _items.Insert(0, c.text); if (_items.Count > 100) _items.RemoveAt(100); Render(); }
    void Render() { _l.Items.Clear(); foreach (var t in _items) { var one = string.Join(" ⏎ ", t[..Math.Min(400, t.Length)].Split('\n').Select(x => x.Trim('\r'))); var b = new TextBlock { Text = one, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 3, TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono"), FontSize = 12, Margin = new(0, 6, 0, 6) }; ToolTipService.SetToolTip(b, t[..Math.Min(2000, t.Length)]); _l.Items.Add(b); } _empty.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }
}

public sealed class CharPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "Characters"; public override string Title => "Character Panel"; public override string Glyph => "\uE8D2"; public override string DefaultSide => "Right"; public override int CommandId => Caret.Core.CommandId.CharacterPanel;
    readonly ListView _l = new() { SelectionMode = ListViewSelectionMode.Single }; int _page = -1; static readonly string[] Ctl = ["NULL", "SOH", "STX", "ETX", "EOT", "ENQ", "ACK", "BEL", "BS", "TAB", "LF", "VT", "FF", "CR", "SO", "SI", "DLE", "DC1", "DC2", "DC3", "DC4", "NAK", "SYN", "ETB", "CAN", "EM", "SUB", "ESC", "FS", "GS", "RS", "US"]; static Dictionary<int, string>? _names;
    static Dictionary<int, string> Names { get { if (_names != null) return _names; _names = []; foreach (var n in "quot amp lt gt nbsp iexcl cent pound curren yen brvbar sect uml copy ordf laquo not shy reg macr deg plusmn sup2 sup3 acute micro para middot cedil sup1 ordm raquo frac14 frac12 frac34 iquest Agrave Aacute Acirc Atilde Auml Aring AElig Ccedil Egrave Eacute Ecirc Euml Igrave Iacute Icirc Iuml ETH Ntilde Ograve Oacute Ocirc Otilde Ouml times Oslash Ugrave Uacute Ucirc Uuml Yacute THORN szlig agrave aacute acirc atilde auml aring aelig ccedil egrave eacute ecirc euml igrave iacute icirc iuml eth ntilde ograve oacute ocirc otilde ouml divide oslash ugrave uacute ucirc uuml yacute thorn yuml euro sbquo fnof bdquo hellip dagger Dagger circ permil Scaron lsaquo OElig lsquo rsquo ldquo rdquo bull ndash mdash tilde trade scaron rsaquo oelig Yuml Alpha Beta Gamma Delta Epsilon Zeta Eta Theta Iota Kappa Lambda Mu Nu Xi Omicron Pi Rho Sigma Tau Upsilon Phi Chi Psi Omega alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho sigmaf sigma tau upsilon phi chi psi omega".Split(' ')) { var d = System.Net.WebUtility.HtmlDecode($"&{n};"); if (d.Length == 1) _names.TryAdd(d[0], $"&{n};"); } return _names; } }
    protected override FrameworkElement Build() { var h = Cells("Value", "Hex", "Char", "HTML Name", "HTML Dec", "HTML Hex", null); h.Padding = new(14, 0, 0, 0); return Trees.Frame(h, _l); }
    Grid Cells(string v, string hex, string c, string name, string dec, string hx, Action<string>? ins)
    {
        var cells = new[] { v, hex, c, name, dec, hx }.Select((t, i) => { var b = ins == null ? Ui_.Styled(t, "Subtle") : new TextBlock { Text = t, FontSize = 12 }; b.TextWrapping = TextWrapping.NoWrap; if (ins != null) b.DoubleTapped += (_, e) => { e.Handled = true; ins(i == 2 ? "" : t); }; return (FrameworkElement)b; }).ToArray(); return Ui_.Cols("44,34,48,*,*,*", 4, cells);
    }
    public override void Shown() => Render(); public override void DocActivated() { if (IsVisible) Render(); }
    void Render()
    {
        var enc = Main.Active.Current?.Encoding is { Kind: Uni.CodePage } e ? Encoding.GetEncoding(e.CodePage) : Encodings.SystemAnsi; if (_page == enc.CodePage) return; _page = enc.CodePage; _l.Items.Clear(); if (!enc.IsSingleByte) enc = Encoding.GetEncoding(1252);
        for (int i = 0; i < 256; i++)
        {
            var ch = enc.GetString([(byte)i]); int cp = ch.Length > 0 ? ch[0] : i; bool ctl = i < 32 || i == 127; void Ins(string t) { if (Main.Doc.ReadOnly) return; if (t == "") { var b = Encoding.UTF8.GetBytes(ch); using (Main.Ed.Group()) { Main.Ed.Send(SCI_CLEARSELECTIONS); if (Main.Ed.HasSelection) Main.Ed.Send(SCI_CLEAR); Main.Ed.SendBytes(SCI_ADDTEXT, b.Length, b); } } else Main.Ed.ReplaceSel(t); }
            var r = Cells(i.ToString(), i.ToString("X2"), i < 32 ? Ctl[i] : i == 32 ? "Space" : i == 127 ? "DEL" : ch, Names.GetValueOrDefault(cp, ""), ctl && i is not (9 or 10 or 13) ? "" : $"&#{cp};", ctl && i is not (9 or 10 or 13) ? "" : $"&#x{cp:x};", Ins); r.Background = Ui_.Brush(0, 0); r.Tag = (Action<string>)Ins; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(r, $"{i} {(i < 32 ? Ctl[i] : ch)}"); _l.Items.Add(r);
        }
        _l.KeyDown -= Enter; _l.KeyDown += Enter;
    }
    void Enter(object s, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e) { if (e.Key == Windows.System.VirtualKey.Enter && (_l.SelectedItem as FrameworkElement)?.Tag is Action<string> a) { e.Handled = true; a(""); } }
}

/// <summary>A second, tiny view of the current document with the visible part marked.</summary>
public sealed class MapPanel(MainWindow main) : CaretPanel(main)
{
    public override string Id => "Map"; public override string Title => "Document Map"; public override string Glyph => "\uE707"; public override string DefaultSide => "Right"; public override int CommandId => Caret.Core.CommandId.DocumentMap;
    SciEditor _ed = null!; readonly Border _zone = new() { CornerRadius = new(3), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch, BorderThickness = new(1) }; nint _blank; bool _ready, _drag, _queued; string _folds = ""; string _style = ""; DocBuffer? _doc;
    protected override FrameworkElement Build()
    {
        _ed = new(); var e = _ed; e.Control.IsHitTestVisible = false; e.Control.IsTabStop = false; e.Send(SCI_USEPOPUP, 0); e.Send(SCI_SETVSCROLLBAR, 0); e.Send(SCI_SETHSCROLLBAR, 0); e.Send(SCI_SETCARETSTYLE, 0); var cover = new Grid { Background = Ui_.Brush(0, 0) };
        cover.Children.Add(_zone); cover.PointerExited += (_, _) => ClosePeek(); cover.PointerMoved += (_, a) => { if (!_drag && App.Settings.DocPeekOnMap) Peek(cover, a.GetCurrentPoint(cover).Position.Y); }; cover.PointerPressed += (_, a) => { ClosePeek(); _drag = cover.CapturePointer(a.Pointer); Go(a.GetCurrentPoint(cover).Position.Y); }; cover.PointerMoved += (_, a) => { if (_drag) Go(a.GetCurrentPoint(cover).Position.Y); }; cover.PointerReleased += (_, a) => { _drag = false; cover.ReleasePointerCapture(a.Pointer); Main.Active.FocusEditor(); }; cover.PointerWheelChanged += (_, a) => { Main.Ed.Send(SCI_LINESCROLL, 0, -a.GetCurrentPoint(cover).Properties.MouseWheelDelta / 40); a.Handled = true; };
        var g = new Grid(); g.Children.Add(e.Control); g.Children.Add(cover); g.SizeChanged += (_, _) => Queue(); e.Control.Loaded += (_, _) => { _ready = true; Attach(); }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(cover, "Document map"); return g;
    }
    void Attach()
    {
        if (!_ready || Main.Active.Current is not { } d) return; _doc = d; _ed.DocPointer = d.Doc; var key = d.LangKey + d.Large + App.Themes.CurrentName + CaretWindow.IsDark; if (_style != key) { _style = key; Styler.ApplyStyles(_ed, d, ref _blank); } for (int i = 0; i < 5; i++) _ed.Send(SCI_SETMARGINWIDTHN, i, 0);
        _ed.Send(SCI_SETZOOM, -10); _ed.Send(SCI_SETCARETLINEVISIBLE, 0); _ed.Send(SCI_SETCARETWIDTH, 0); _ed.Send(SCI_SETVIEWWS, 0); _ed.Send(SCI_SETINDENTATIONGUIDES, 0); _ed.Send(SCI_SETEDGEMODE, 0); _ed.Send(SCI_SETWRAPMODE, 0); _ed.Send(SCI_SETSELECTION, 0, 0); _folds = "?"; _zone.Background = Ui_.Brush(App.AccentRgb, 50); _zone.BorderBrush = Ui_.Brush(App.AccentRgb, 140); Queue();
    }
    /// <summary>Lets go of the document, so a closed one is freed.</summary>
    void Detach() { if (!_ready) return; if (_blank == 0) _blank = _ed.CreateEmptyDocument(); _ed.DocPointer = _blank; _doc = null; }
    public override void Shown() => Attach(); public override void Hidden() { ClosePeek(); Detach(); } public override void DocActivated() { if (IsVisible) Attach(); else Detach(); } public override void ThemeChanged() { _style = ""; if (IsVisible) Attach(); }
    public override void Scrolled(EditorView v) { if (v == Main.Active) Queue(); } public override void TextChanged(DocBuffer d) => Queue(); void Queue() { if (_queued || !IsVisible || !_ready) return; _queued = true; Main.DispatcherQueue.TryEnqueue(() => { _queued = false; Update(); }); }
    void Update()
    {
        if (_doc != Main.Active.Current || _doc == null) return; var m = Main.Ed; var folds = new List<long>(); for (long l = m.Send(SCI_CONTRACTEDFOLDNEXT, 0); l >= 0 && folds.Count < 5000; l = m.Send(SCI_CONTRACTEDFOLDNEXT, l + 1)) folds.Add(l); var key = string.Join(',', folds); if (key != _folds) { _folds = key; _ed.Send(SCI_FOLDALL, SC_FOLDACTION_EXPAND); foreach (var l in folds) _ed.Send(SCI_FOLDLINE, l, SC_FOLDACTION_CONTRACT); }
        long first = m.Send(SCI_GETFIRSTVISIBLELINE), on = m.Send(SCI_LINESONSCREEN), a = m.Send(SCI_DOCLINEFROMVISIBLE, first), b = m.Send(SCI_DOCLINEFROMVISIBLE, first + on - 1), va = _ed.Send(SCI_VISIBLEFROMDOCLINE, a), vb = _ed.Send(SCI_VISIBLEFROMDOCLINE, b) + 1, all = _ed.Send(SCI_VISIBLEFROMDOCLINE, m.LineCount - 1) + 1, mine = Math.Max(1, _ed.Send(SCI_LINESONSCREEN));
        if (all > mine) { long range = Math.Max(1, all - (vb - va)); double f = Math.Clamp((double)va / range, 0, 1); _ed.Send(SCI_SETFIRSTVISIBLELINE, (long)(f * (all - mine))); } else _ed.Send(SCI_SETFIRSTVISIBLELINE, 0); double k = _ed.Control.XamlRoot?.RasterizationScale ?? 1, h = _ed.Send(SCI_TEXTHEIGHT, 0) / k; long top = _ed.Send(SCI_GETFIRSTVISIBLELINE); _zone.Margin = new(0, Math.Max(0, (va - top) * h), 0, 0); _zone.Height = Math.Max(6, (vb - va) * h);
    }
    Microsoft.UI.Xaml.Controls.Primitives.Popup? _peek; StackPanel? _peekLines; long _peekLine = -1; internal FrameworkElement Surface => (FrameworkElement)_zone.Parent; internal string PeekText => _peek?.IsOpen == true ? string.Join("\n", _peekLines!.Children.OfType<TextBlock>().Select(t => t.Text)) : "";
    void ClosePeek() { if (_peek != null) _peek.IsOpen = false; _peekLine = -1; }
    /// <summary>Shows the lines around a point of the map at a readable size.</summary>
    internal void Peek(FrameworkElement over, double y)
    {
        double k = over.XamlRoot.RasterizationScale, h = _ed.Send(SCI_TEXTHEIGHT, 0) / k; long line = Math.Min(_ed.LineCount - 1, _ed.Send(SCI_DOCLINEFROMVISIBLE, _ed.Send(SCI_GETFIRSTVISIBLELINE) + (long)(y / Math.Max(.5, h)))); if (_peek == null) { _peekLines = new() { Width = 460 }; _peek = new() { Child = new Border { Child = _peekLines, Padding = new(12, 8, 12, 8), CornerRadius = new(8), BorderThickness = new(1), IsHitTestVisible = false } }; }
        if (line != _peekLine)
        {
            _peekLine = line; _peekLines!.Children.Clear(); for (long l = Math.Max(0, line - 6), n = Math.Min(_ed.LineCount - 1, l + 12); l <= n; l++) { long a = _ed.Send(SCI_POSITIONFROMLINE, l), b = Math.Min(_ed.Send(SCI_GETLINEENDPOSITION, l), a + 400); _peekLines.Children.Add(new TextBlock { Text = $"{l + 1,5}  " + _ed.GetRange(a, b).Replace("\t", "    "), FontFamily = new("Cascadia Mono"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Opacity = l == line ? 1 : .7, FontWeight = l == line ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal }); }
        }
        var frame = (Border)_peek.Child; frame.RequestedTheme = over.ActualTheme; frame.Background = Ui_.Brush(CaretWindow.IsDark ? 0x2C2C2Cu : 0xFCFCFCu); frame.BorderBrush = Ui_.Brush(CaretWindow.IsDark ? 0x454545u : 0xD0D0D0u); _peek.XamlRoot = over.XamlRoot; var p = over.TransformToVisual(null).TransformPoint(new(0, 0)); double left = p.X - 496; _peek.HorizontalOffset = left >= 0 ? left : p.X + over.ActualWidth + 8; _peek.VerticalOffset = Math.Clamp(p.Y + y - 110, 4, Math.Max(4, over.XamlRoot.Size.Height - 240)); _peek.IsOpen = true;
    }
    void Go(double y) { double k = _ed.Control.XamlRoot?.RasterizationScale ?? 1, h = _ed.Send(SCI_TEXTHEIGHT, 0) / k; long line = _ed.Send(SCI_DOCLINEFROMVISIBLE, _ed.Send(SCI_GETFIRSTVISIBLELINE) + (long)(y / Math.Max(.5, h))); var m = Main.Ed; m.Send(SCI_SETFIRSTVISIBLELINE, Math.Max(0, m.Send(SCI_VISIBLEFROMDOCLINE, line) - m.Send(SCI_LINESONSCREEN) / 2)); }
}
