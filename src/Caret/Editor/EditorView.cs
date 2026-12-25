using System.Text;
using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Sci;
namespace Caret;

/// <summary>One of the two editing areas: a tab strip and an editor that shows one document at a time.</summary>
public sealed partial class EditorView : Grid
{
    public MainWindow Main { get; } public int Index { get; } public List<DocBuffer> Docs { get; } = []; public DocBuffer? Current { get; private set; }
    public SciEditor Ed { get; } public DocTabs Tabs { get; } readonly Border _border; nint _blank; string _styledFor = ""; bool _attaching; readonly DispatcherQueueTimer _idle; long _pairPos = -1;
    static AppSettings S => App.Settings;
    const int MNum = 0, MSym = 1, MHist = 2, MFold = 3;

    public EditorView(MainWindow m, int index)
    {
        Main = m; Index = index; Ed = new(); _border = new Border { Style = (Style)Application.Current.Resources["EditorBorder"], Child = Ed.Control }; Tabs = new(this);
        RowDefinitions.Add(new() { Height = GridLength.Auto }); RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); ColumnDefinitions.Add(new() { Width = GridLength.Auto }); ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        Children.Add(Tabs); Children.Add(_border); Layout_();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Ed.Control, index == 0 ? "Editor" : "Second editor");
        _idle = DispatcherQueue.CreateTimer(); _idle.Interval = TimeSpan.FromMilliseconds(120); _idle.IsRepeating = false; _idle.Tick += (_, _) => { try { Decorate(); } catch (Exception e) { App.Report(e); } };
        InitEditor(); Ed.Notify += OnNotify;
        Ed.Control.SyntaxHighlightingApplied += (_, _) => { if (!_attaching && !_styling) { _styledFor = ""; DispatcherQueue.TryEnqueue(() => { if (_styledFor == "") Restyle(); }); } };
        Ed.Control.ContextRequested += (_, e) => { e.Handled = true; Main.Focused(this); if (!e.TryGetPosition(Ed.Control, out var p)) { long q = Ed.Pos; p = new(Ed.Send(SCI_POINTXFROMPOSITION, 0, q) / XamlRoot.RasterizationScale, Ed.Send(SCI_POINTYFROMPOSITION, 0, q) / XamlRoot.RasterizationScale + 18); } else RightClick(p); Main.ShowEditorMenu(this, p); };
        Ed.Control.AddHandler(DropEvent, new DragEventHandler(async (_, e) => { if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) { e.Handled = true; Main.Focused(this); await Main.OpenDroppedAsync(e.DataView); } }), true);
        Ed.Control.AddHandler(DragOverEvent, new DragEventHandler((_, e) => { if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) { e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy; e.Handled = true; } }), true);
    }
    public void Layout_()
    {
        bool v = Tabs.Vertical; SetRow(Tabs, 0); SetRowSpan(Tabs, v ? 2 : 1); SetColumn(Tabs, 0); SetColumnSpan(Tabs, v ? 1 : 2); SetRow(_border, v ? 0 : 1); SetRowSpan(_border, v ? 2 : 1); SetColumn(_border, v ? 1 : 0); SetColumnSpan(_border, v ? 1 : 2);
    }
    void RightClick(Windows.Foundation.Point p)
    {
        double k = XamlRoot.RasterizationScale; long pos = Ed.Send(SCI_POSITIONFROMPOINT, (long)(p.X * k), (long)(p.Y * k));
        for (int i = 0; i < Ed.SelCount; i++) if (pos >= Ed.Send(SCI_GETSELECTIONNSTART, i) && pos <= Ed.Send(SCI_GETSELECTIONNEND, i) && Ed.HasSelection) return;
        if (!S.KeepSelectionOnRightClick || !Ed.HasSelection) Ed.GoTo(pos);
    }

    // ---- set-up -------------------------------------------------------------------------------
    void InitEditor()
    {
        var e = Ed; e.Send(SCI_USEPOPUP, 0); e.Send(SCI_SETMARGINS, 5); e.Send(SCI_SETMARGINTYPEN, MNum, SC_MARGIN_NUMBER); foreach (int m in new[] { MSym, MHist, MFold }) e.Send(SCI_SETMARGINTYPEN, m, SC_MARGIN_SYMBOL);
        e.Send(SCI_SETMARGINMASKN, MNum, 0); e.Send(SCI_SETMARGINMASKN, MSym, 1 << Styler.MarkBookmark | 1 << Styler.MarkHideBegin | 1 << Styler.MarkHideEnd); e.Send(SCI_SETMARGINMASKN, MHist, 0xF << 21); e.Send(SCI_SETMARGINMASKN, MFold, SC_MASK_FOLDERS);
        e.Send(SCI_SETMARGINSENSITIVEN, MSym, 1); e.Send(SCI_SETMARGINSENSITIVEN, MFold, 1); e.Send(SCI_SETMARGINSENSITIVEN, 2, 0);
        e.Send(SCI_SETFOLDFLAGS, SC_FOLDFLAG_LINEAFTER_CONTRACTED); e.Send(SCI_SETSCROLLWIDTH, 1); e.Send(SCI_SETIDLESTYLING, SC_IDLESTYLING_AFTERVISIBLE); e.Send(SCI_SETMOUSEDWELLTIME, 200);
        e.Send(SCI_AUTOCSETSEPARATOR, '\n'); e.Send(SCI_AUTOCSETTYPESEPARATOR, 0); e.Send(SCI_AUTOCSETMAXHEIGHT, 12); e.Send(SCI_AUTOCSETORDER, 1); e.Send(SCI_AUTOCSETDROPRESTOFWORD, 0);
        e.Send(SCI_SETSCROLLWIDTHTRACKING, 1); ApplyKeys(); ApplySettings();
    }
    /// <summary>Editor key bindings come from the shortcut map only; the built-in ones are cleared first.</summary>
    public void ApplyKeys()
    {
        Ed.Send(SCI_CLEARALLCMDKEYS); static int K(int vk) => vk switch { 0x28 => 300, 0x26 => 301, 0x25 => 302, 0x27 => 303, 0x24 => 304, 0x23 => 305, 0x21 => 306, 0x22 => 307, 0x2E => 308, 0x2D => 309, 0x1B => 7, 0x08 => 8, 0x09 => 9, 0x0D => 13, 0x6B => 310, 0x6D => 311, 0x6F => 312, 0xDB => '[', 0xDD => ']', 0xDC => '\\', 0xBF => '/', _ => vk };
        foreach (var b in App.Keys.Editor) foreach (var k in b.Keys) if (!k.IsEmpty) Ed.Send(SCI_ASSIGNCMDKEY, K(k.Key) | ((k.Ctrl ? SCMOD_CTRL : 0) | (k.Alt ? SCMOD_ALT : 0) | (k.Shift ? SCMOD_SHIFT : 0)) << 16, b.Msg);
        // Combinations with no binding must not type control characters.
        for (int c = 'A'; c <= 'Z'; c++) foreach (int m in new[] { SCMOD_CTRL, SCMOD_CTRL | SCMOD_SHIFT }) if (!App.Keys.Editor.Any(b => b.Keys.Any(k => k.Key == c && k.Ctrl && k.Shift == (m != SCMOD_CTRL) && !k.Alt))) Ed.Send(SCI_ASSIGNCMDKEY, c | m << 16, SCI_NULL);
    }

    public void ApplySettings()
    {
        var e = Ed; var s = S; int cw = s.CaretWidth;   // 0 none, 1-3 line widths, 4 block, 5 block after
        e.Send(SCI_SETCARETSTYLE, cw == 0 ? CARETSTYLE_INVISIBLE : cw == 4 ? CARETSTYLE_BLOCK : cw == 5 ? CARETSTYLE_BLOCK | CARETSTYLE_BLOCK_AFTER : CARETSTYLE_LINE); e.Send(SCI_SETCARETPERIOD, s.CaretBlinkRate); Styler.ApplyCaretLine(e);
        e.Send(SCI_SETFONTQUALITY, s.SmoothFont ? SC_EFF_QUALITY_LCD_OPTIMIZED : SC_EFF_QUALITY_DEFAULT); e.Send(SCI_SETVIRTUALSPACEOPTIONS, SCVS_RECTANGULARSELECTION | (s.VirtualSpace ? SCVS_USERACCESSIBLE | SCVS_NOWRAPLINESTART : 0));
        e.Send(SCI_SETENDATLASTLINE, s.ScrollBeyondLastLine ? 0 : 1); e.Send(SCI_SETDRAGDROPENABLED, s.DisableTextDragDrop ? 0 : 1); e.Send(SCI_SETMULTIPLESELECTION, s.MultiEditing ? 1 : 0); e.Send(SCI_SETADDITIONALSELECTIONTYPING, s.MultiEditing ? 1 : 0); e.Send(SCI_SETMULTIPASTE, SC_MULTIPASTE_EACH);
        e.Send(SCI_SETVIEWWS, s.ShowSpaces ? SCWS_VISIBLEALWAYS : 0); e.Send(SCI_SETVIEWEOL, s.ShowEol ? 1 : 0); e.Send(SCI_SETINDENTATIONGUIDES, s.ShowIndentGuides ? SC_IV_LOOKBOTH : 0); e.Send(SCI_SETWHITESPACESIZE, 2);
        e.Send(SCI_SETWRAPINDENTMODE, s.LineWrapMode switch { 0 => SC_WRAPINDENT_FIXED, 2 => SC_WRAPINDENT_INDENT, _ => SC_WRAPINDENT_SAME }); e.Send(SCI_SETWRAPVISUALFLAGS, s.ShowWrapSymbol ? SC_WRAPVISUALFLAG_END : 0); ApplyWrap();
        var cols = (s.EdgeColumns ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out int v) ? v : 0).Where(v => v > 0).ToArray(); e.Send(SCI_MULTIEDGECLEARALL); e.Send(SCI_SETEDGEMODE, cols.Length == 0 ? EDGE_NONE : s.EdgeAsBackground ? EDGE_BACKGROUND : EDGE_MULTILINE);
        if (cols.Length > 0) { if (s.EdgeAsBackground) e.Send(SCI_SETEDGECOLUMN, cols[0]); else foreach (int c in cols) e.Send(SCI_MULTIEDGEADDLINE, c, SciEditor.Bgr(App.Themes.Current.Global("Edge colour")?.Fg ?? 0x80FFFF)); }
        int[] mk = s.FoldStyle switch { 0 => [SC_MARK_MINUS, SC_MARK_PLUS, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY], 1 => [SC_MARK_ARROWDOWN, SC_MARK_ARROW, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY, SC_MARK_EMPTY], 3 => [SC_MARK_CIRCLEMINUS, SC_MARK_CIRCLEPLUS, SC_MARK_VLINE, SC_MARK_LCORNERCURVE, SC_MARK_CIRCLEPLUSCONNECTED, SC_MARK_CIRCLEMINUSCONNECTED, SC_MARK_TCORNERCURVE], _ => [SC_MARK_BOXMINUS, SC_MARK_BOXPLUS, SC_MARK_VLINE, SC_MARK_LCORNER, SC_MARK_BOXPLUSCONNECTED, SC_MARK_BOXMINUSCONNECTED, SC_MARK_TCORNER] };
        int[] mn = [31, 30, 29, 28, 25, 26, 27]; if (s.FoldStyle != 5) for (int i = 0; i < 7; i++) e.Send(SCI_MARKERDEFINE, mn[i], mk[i]); e.Send(SCI_MARKERENABLEHIGHLIGHT, s.FoldStyle is 2 or 3 ? 1 : 0);
        e.Send(SCI_AUTOCSETIGNORECASE, 1); e.Send(SCI_AUTOCSETCHOOSESINGLE, 0); if (Current != null) { Styler.ApplyIndent(e, Current); WordChars(Current); }
        Representations(); Margins(); Background_();
    }
    public void ApplyWrap() => Ed.Send(SCI_SETWRAPMODE, Current?.Large == true && S.LargeFileNoWrap && S.LargeFileRestriction ? 0 : Current?.Wrap ?? S.WordWrap ? SC_WRAP_WORD : 0);
    void WordChars(DocBuffer d)
    {
        var w = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_"; if (d.Lang.Props?.GetValueOrDefault("@wordchars") is { } x) w = x; if (!S.UseDefaultWordChars) w += S.ExtraWordChars;
        Ed.Send(SCI_SETCHARSDEFAULT); Ed.Send(SCI_SETWORDCHARS, 0, w);
    }
    void Margins()
    {
        double k = XamlRoot?.RasterizationScale ?? Main.Scale; long z = Ed.Send(SCI_GETZOOM); double f = Math.Max(.4, (10 + z) / 10.0); int W(double d) => (int)Math.Round(d * k); bool df = Main.DistractionFree;
        int digits = S.DynamicLineNumberWidth ? Math.Max(2, Ed.LineCount.ToString().Length) : Math.Max(4, Ed.LineCount.ToString().Length); int num = S.LineNumbers && !df ? (int)Ed.Send(SCI_TEXTWIDTH, 33, new string('8', digits)) + W(12) : 0;
        void M(int i, int w) { if (Ed.Send(SCI_GETMARGINWIDTHN, i) != w) Ed.Send(SCI_SETMARGINWIDTHN, i, w); }
        M(MNum, num); M(MSym, S.BookmarkMargin && !df ? W(16 * Math.Min(f, 1.6)) : 0); M(MHist, S.ChangeHistoryMargin && !df ? W(4) : 0); M(MFold, S.FoldStyle != 5 && !df && Current?.Large != true ? W(16 * Math.Min(f, 1.6)) : 0);
        int pad = df ? (int)(ActualWidth * k * Math.Clamp(S.DistractionFreePadding, 0, 9) / 20) : 0; Ed.Send(SCI_SETMARGINLEFT, 0, W(2 + S.PaddingLeft) + pad); Ed.Send(SCI_SETMARGINRIGHT, 0, W(2 + S.PaddingRight) + pad);
        int cw = S.CaretWidth is >= 1 and <= 3 ? S.CaretWidth : 1; Ed.Send(SCI_SETCARETWIDTH, Math.Max(1, W(cw))); Ed.Send(SCI_SETCARETLINEFRAME, S.HighlightCurrentLine ? S.CurrentLineFrame : 0);
    }
    void Representations()
    {
        var e = Ed; e.Send(SCI_CLEARALLREPRESENTATIONS); bool npc = S.ShowNpc, cc = S.ShowControlChars;
        if (S.EolDisplay > 0 || S.ShowEol) foreach (var (c, n) in new[] { ("\r\n", "CR LF"), ("\r", "CR"), ("\n", "LF") }) { e.Send(SCI_SETREPRESENTATION, c, c == "\r\n" ? "CRLF" : n); int look = S.EolDisplay == 1 ? SC_REPRESENTATION_PLAIN : SC_REPRESENTATION_BLOB; e.Send(SCI_SETREPRESENTATIONAPPEARANCE, c, ""); Appear(c, look | (S.EolCustomColor ? SC_REPRESENTATION_COLOUR : 0), App.Themes.Current.Global("EOL custom color")?.Fg ?? 0xDADADA); }
        if (npc) foreach (var (cp, name) in Npcs) { var c = char.ConvertFromUtf32(cp); e.Send(SCI_SETREPRESENTATION, c, S.NpcDisplay == 1 ? $"U+{cp:X4}" : name); Appear(c, SC_REPRESENTATION_BLOB | (S.NpcCustomColor ? SC_REPRESENTATION_COLOUR : 0), App.Themes.Current.Global("Non-printing characters custom color")?.Fg ?? 0xFFB56A); }
        if (!cc) { for (int i = 1; i < 32; i++) if (i is not (9 or 10 or 13)) { var c = ((char)i).ToString(); e.Send(SCI_SETREPRESENTATION, c, "\u200B"); Appear(c, SC_REPRESENTATION_PLAIN, 0); } }
        else foreach (var (cp, n) in new[] { (0x85, "NEL"), (0x2028, "LS"), (0x2029, "PS") }) { var c = char.ConvertFromUtf32(cp); e.Send(SCI_SETREPRESENTATION, c, n); }
    }
    unsafe void Appear(string ch, int look, uint rgb) { var b = Encoding.UTF8.GetBytes(ch + "\0"); fixed (byte* p = b) { Ed.Send(SCI_SETREPRESENTATIONAPPEARANCE, (long)p, look); if ((look & SC_REPRESENTATION_COLOUR) != 0) Ed.Send(SCI_SETREPRESENTATIONCOLOUR, (long)p, (uint)SciEditor.Abgr(rgb)); } }
    static readonly (int, string)[] Npcs = [(0xA0, "NBSP"), (0x61C, "ALM"), (0x70F, "SAM"), (0x1680, "OSPM"), (0x180E, "MVS"), (0x2000, "NQSP"), (0x2001, "MQSP"), (0x2002, "ENSP"), (0x2003, "EMSP"), (0x2004, "3/MSP"), (0x2005, "4/MSP"), (0x2006, "6/MSP"), (0x2007, "FSP"), (0x2008, "PSP"), (0x2009, "THSP"), (0x200A, "HSP"), (0x200B, "ZWSP"), (0x200C, "ZWNJ"), (0x200D, "ZWJ"), (0x200E, "LRM"), (0x200F, "RLM"), (0x202A, "LRE"), (0x202B, "RLE"), (0x202C, "PDF"), (0x202D, "LRO"), (0x202E, "RLO"), (0x202F, "NNBSP"), (0x205F, "MMSP"), (0x2060, "WJ"), (0x2061, "(FA)"), (0x2062, "(IT)"), (0x2063, "(IS)"), (0x2064, "(IP)"), (0x2066, "LRI"), (0x2067, "RLI"), (0x2068, "FSI"), (0x2069, "PDI"), (0x206A, "ISS"), (0x206B, "ASS"), (0x206C, "IAFS"), (0x206D, "AAFS"), (0x206E, "NADS"), (0x206F, "NODS"), (0x3000, "IDSP"), (0xFEFF, "ZWNBSP")];

    /// <summary>The page colour sits behind the transparent editor so Mica and acrylic can show through.</summary>
    void Background_()
    {
        var t = App.Themes.Current; bool native = t.Name is "Default" or "DarkModeDefault"; double o = S.Backdrop == Backdrop.None || t.IsDark != CaretWindow.IsDark ? 1 : native ? S.EditorOpacity : Math.Max(.85, S.EditorOpacity);
        uint bg = t.Default.Bg ?? 0xFFFFFF; if (native && S.Backdrop != Backdrop.None && o < .3) { _border.Background = (Microsoft.UI.Xaml.Media.Brush)Ui_.Brush(CaretWindow.IsDark ? 0x3A3A3Au : 0xFFFFFFu, CaretWindow.IsDark ? (byte)76 : (byte)128); return; }
        _border.Background = Ui_.Brush(bg, (byte)(Math.Clamp(o, 0, 1) * 255));
    }

    bool _styling;
    /// <summary>Reapplies theme and settings; the style reset swaps documents, so position and folds are put back after it.</summary>
    public void Restyle() { if (Current == null) return; SaveState(); StyleNow(); RestoreState(); }
    void StyleNow() { _styling = true; try { Styler.ApplyStyles(Ed, Current!, ref _blank); _styledFor = Current!.LangKey + Current.Large; } finally { _styling = false; } WordChars(Current); Representations(); Margins(); Background_(); Ed.ReadOnly = Current.ReadOnly; ApplyWrap(); ReapplyHidden(); }
    void RestoreState()
    {
        var st = Current!.States[Index]; if (!st.Restore) return;
        foreach (int l in st.Folds) if ((Ed.Send(SCI_GETFOLDLEVEL, l) & SC_FOLDLEVELHEADERFLAG) != 0) Ed.Send(SCI_FOLDLINE, l, SC_FOLDACTION_CONTRACT);
        if (st.Mode == 1) { Ed.Send(SCI_SETRECTANGULARSELECTIONANCHOR, st.Anchor); Ed.Send(SCI_SETRECTANGULARSELECTIONCARET, st.Caret); } else Ed.Send(SCI_SETSELECTION, st.Caret, st.Anchor);
        Ed.Send(SCI_SETFIRSTVISIBLELINE, Ed.Send(SCI_VISIBLEFROMDOCLINE, st.FirstDocLine)); Ed.Send(SCI_SETXOFFSET, st.XOffset);
    }

    // ---- documents -----------------------------------------------------------------------------
    public void SaveState()
    {
        if (Current is not { } d) return; var st = d.States[Index]; st.FirstDocLine = Ed.Send(SCI_DOCLINEFROMVISIBLE, Ed.Send(SCI_GETFIRSTVISIBLELINE)); st.XOffset = Ed.Send(SCI_GETXOFFSET); st.Anchor = Ed.Anchor; st.Caret = Ed.Pos; st.Mode = Ed.IsRect ? 1 : 0; st.Restore = true;
        st.Folds.Clear(); for (long l = Ed.Send(SCI_CONTRACTEDFOLDNEXT, 0); l >= 0 && st.Folds.Count < 20000; l = Ed.Send(SCI_CONTRACTEDFOLDNEXT, l + 1)) st.Folds.Add((int)l);
    }
    public void Attach(DocBuffer? d)
    {
        if (d == Current && d != null) return; SaveState(); _attaching = true;
        try
        {
            Ed.Send(SCI_AUTOCCANCEL); Ed.Send(SCI_CALLTIPCANCEL); Ed.Send(SCI_CANCEL); if (d == null) { Current = null; if (_blank == 0) _blank = Ed.CreateEmptyDocument(); Ed.DocPointer = _blank; return; }
            Current = d; d.LastActive = DateTime.UtcNow; Ed.DocPointer = d.Doc;
            if (!d.Prepared) { long hist = S.ChangeHistoryMargin || S.ChangeHistoryInText ? SC_CHANGE_HISTORY_ENABLED | SC_CHANGE_HISTORY_MARKERS | (S.ChangeHistoryInText ? SC_CHANGE_HISTORY_INDICATORS : 0) : 0; if (Ed.Send(SCI_CANUNDO) == 0 && !d.Large && Ed.Send(SCI_GETMODIFY) == 0) { Ed.Send(SCI_EMPTYUNDOBUFFER); Ed.Send(SCI_SETCHANGEHISTORY, hist); } Styler.PrepareDocument(Ed, d); }
            if (_styledFor != d.LangKey + d.Large) StyleNow(); else { WordChars(d); Margins(); }
            Styler.ApplyIndent(Ed, d); Ed.ReadOnly = d.ReadOnly; ApplyWrap(); Ed.Send(SCI_SETBIDIRECTIONAL, d.Rtl ? 2 : 0); ReapplyHidden(); RestoreState();
            Ed.Send(SCI_SETSCROLLWIDTH, 1); Ed.Send(SCI_CHOOSECARETX); _idle.Start();
        }
        finally { _attaching = false; }
    }
    /// <summary>Re-attaches the lexer after a language, tab or definition change.</summary>
    public void Relex() { if (Current is { } d) { Styler.PrepareDocument(Ed, d); Restyle(); Ed.Send(SCI_COLOURISE, 0, Math.Min(Ed.Length, 500_000)); } }
    public void ReapplyHidden()
    {
        Ed.Send(SCI_SHOWLINES, 0, Math.Max(0, Ed.LineCount - 1)); int mask = 1 << Styler.MarkHideBegin;
        for (long l = Ed.Send(SCI_MARKERNEXT, 0, mask); l >= 0; l = Ed.Send(SCI_MARKERNEXT, l + 1, mask)) { long end = Ed.Send(SCI_MARKERNEXT, l + 1, 1 << Styler.MarkHideEnd); if (end > l + 1) Ed.Send(SCI_HIDELINES, l + 1, end - 1); }
    }
    public void FocusEditor() => DispatcherQueue.TryEnqueue(() => { if (Main.Active == this) Ed.Control.Focus(FocusState.Programmatic); });   // by then the other view may have been chosen

    /// <summary>The most bytes that are sure to fit in one .NET string.</summary>
    public const long MaxText = 1_000_000_000;
    /// <summary>Text of the current document as UTF-16, cached until the next edit.</summary>
    public (string Text, bool Ascii) Text()
    {
        var d = Current!; if (d.TextCache is { } c && c.version == d.Version) return (c.text, c.ascii); if (Ed.Length > MaxText) throw new InvalidOperationException("This document is too large for that command; the limit is 1 GB."); var t = Ed.GetText(); bool a = t.Length == Ed.Length; d.TextCache = (d.Version, t, a); return (t, a);
    }
    public int CharOf(long bytePos) { var (t, a) = Text(); return a ? (int)bytePos : Encoding.UTF8.GetCharCount(Ed.RangeBytes(0, bytePos)); }
    public long ByteOf(int ch) { var (t, a) = Text(); return a ? ch : Encoding.UTF8.GetByteCount(t.AsSpan(0, Math.Min(ch, t.Length))); }

    // ---- notifications -------------------------------------------------------------------------
    void OnNotify(SciEditor _, in SciNotification n)
    {
        if (_attaching || _styling || Current is not { } d) return;
        switch ((int)n.Code)
        {
            case SCN_MODIFIED:
                if ((n.ModificationType & (SC_MOD_INSERTTEXT | SC_MOD_DELETETEXT)) != 0)
                {
                    d.Version++; if (d.UdlLexer != null && n.LinesAdded != 0) { int l = Ed.LineOf(n.Position) + 1; if (d.UdlStates.Count > l) d.UdlStates.RemoveRange(l, d.UdlStates.Count - l); }
                    if (n.LinesAdded != 0) Margins(); Main.TextModified(d, this, n.LinesAdded != 0); _idle.Start();
                }
                break;
            case SCN_SAVEPOINTREACHED: d.Dirty = false; Main.StateChanged(d); break;
            case SCN_SAVEPOINTLEFT: d.Dirty = true; Main.StateChanged(d); break;
            case SCN_MODIFYATTEMPTRO: if (d.FileReadOnly || d.UserReadOnly) Main.Flash("This document is read-only."); break;
            case SCN_STYLENEEDED: StyleUdl(d, n.Position); break;
            case SCN_UPDATEUI:
                if ((n.Updated & (SC_UPDATE_SELECTION | SC_UPDATE_CONTENT)) != 0) { Main.SelectionChanged(this); if (d.Large && S.LargeFileRestriction && !S.LargeFileAllowBrace) Ed.Send(SCI_BRACEHIGHLIGHT, -1, -1); CallTipFollow(); if ((n.Updated & SC_UPDATE_SELECTION) != 0) Styler.ApplyCaretLine(Ed); }
                if ((n.Updated & (SC_UPDATE_V_SCROLL | SC_UPDATE_H_SCROLL)) != 0) Main.Scrolled(this, (n.Updated & SC_UPDATE_V_SCROLL) != 0, (n.Updated & SC_UPDATE_H_SCROLL) != 0);
                _idle.Start(); break;
            case SCN_ZOOM: Margins(); Main.Zoomed(this); break;
            case SCN_FOCUSIN: Main.Focused(this); break;
            case SCN_CHARADDED: if (S.NoInputC0 && n.Ch is > 0 and < 32 and not (9 or 10 or 13)) { Ed.Send(SCI_DELETEBACK); break; } CharAdded(d, n.Ch); break;
            case SCN_MARGINCLICK: MarginClick(n.Margin, n.Position, n.Modifiers); break;
            case SCN_DOUBLECLICK: DoubleClick(n.Position, n.Modifiers); break;
            case SCN_MACRORECORD: Main.RecordMacro(n.Message, (long)n.WParam, n.LParam); break;
            case SCN_AUTOCSELECTION: AutoCSelected(n); break;
            case SCN_CALLTIPCLICK: if (n.Position is 1 or 2) CallTipStep(n.Position == 2 ? 1 : -1); break;
            case SCN_DWELLSTART: break;
        }
    }
    void MarginClick(int margin, long pos, int mods)
    {
        int line = Ed.LineOf(pos); if (margin != MSym) return; long m = Ed.Send(SCI_MARKERGET, line);
        if ((m & (1 << Styler.MarkHideBegin | 1 << Styler.MarkHideEnd)) != 0) Main.Unhide(this, line); else Ed.Send((m & 1 << Styler.MarkBookmark) != 0 ? SCI_MARKERDELETE : SCI_MARKERADD, line, Styler.MarkBookmark);
    }
    void DoubleClick(long pos, int mods)
    {
        if (Ed.Send(SCI_INDICATORVALUEAT, Styler.IndUrl, pos) != 0 && S.Urls != UrlMode.Off) { long a = Ed.Send(SCI_INDICATORSTART, Styler.IndUrl, pos), b = Ed.Send(SCI_INDICATOREND, Styler.IndUrl, pos); Main.OpenUrl(Ed.GetRange(a, b)); return; }
        if (mods == SCMOD_CTRL && S.DelimiterOpen != "" && S.DelimiterClose != "") SelectDelimited(pos);
    }
    void SelectDelimited(long pos)
    {
        var (t, _) = Text(); int p = CharOf(pos), l = Ed.LineOf(pos), lo = S.DelimiterMultiLine ? 0 : CharOf(Ed.LineStart(l)), hi = S.DelimiterMultiLine ? t.Length : CharOf(Ed.LineEnd(l)); char o = S.DelimiterOpen[0], c = S.DelimiterClose[0]; int a = -1, b = -1;
        for (int i = Math.Min(p, t.Length) - 1, depth = 0; i >= lo; i--) { if (o != c && t[i] == c) depth++; else if (t[i] == o && depth-- == 0) { a = i + 1; break; } }
        for (int i = p, depth = 0; i < hi; i++) { if (o != c && t[i] == o) depth++; else if (t[i] == c && depth-- == 0) { b = i; break; } }
        if (a >= 0 && b >= a) { long x = ByteOf(a), y = ByteOf(b); DispatcherQueue.TryEnqueue(() => Ed.Select(x, y)); }
    }

    // ---- user defined languages ------------------------------------------------------------------
    void StyleUdl(DocBuffer d, long end)
    {
        if (d.UdlLexer is not { } lx) return; int line = Ed.LineOf(Ed.Send(SCI_GETENDSTYLED)); line = Math.Min(line, d.UdlStates.Count - 1); int last = Ed.LineOf(end), count = Ed.LineCount;
        int level = line == 0 ? SC_FOLDLEVELBASE : (int)(Ed.Send(SCI_GETFOLDLEVEL, line - 1) >> 16); if (level < SC_FOLDLEVELBASE) level = SC_FOLDLEVELBASE; Ed.Send(SCI_STARTSTYLING, Ed.LineStart(line)); byte[] buf = new byte[512];
        for (; line <= last && line < count; line++)
        {
            long a = Ed.LineStart(line), b = line + 1 < count ? Ed.LineStart(line + 1) : Ed.Length; int n = (int)(b - a); if (n > buf.Length) buf = new byte[n * 2]; Array.Clear(buf, 0, n);
            var next = lx.StyleLine(Ed.RangeBytes(a, b), buf.AsSpan(0, n), d.UdlStates[line], out int opens, out int closes, out int min);
            if (n > 0) Ed.SendBytes(SCI_SETSTYLINGEX, n, buf.AsSpan(0, n)); int cur = opens > 0 ? Math.Max(SC_FOLDLEVELBASE, level + min) : level, after = Math.Max(SC_FOLDLEVELBASE, level + opens - closes);
            int lev = cur | after << 16 | (after > cur ? SC_FOLDLEVELHEADERFLAG : 0) | (d.Udl!.FoldCompact && Ed.LineEnd(line) == a ? SC_FOLDLEVELWHITEFLAG : 0); if (Ed.Send(SCI_GETFOLDLEVEL, line) != lev) Ed.Send(SCI_SETFOLDLEVEL, line, lev); level = after;
            if (d.UdlStates.Count > line + 1) { if (line == last && !Equals(d.UdlStates[line + 1], next) && last + 1 < count) last = Math.Min(count - 1, last + 200); d.UdlStates[line + 1] = next; } else d.UdlStates.Add(next);
        }
    }

    // ---- deferred decorations: links, smart highlighting, tags -------------------------------------
    public void QueueDecorate() => _idle.Start();
    (long, long) Visible() { long f = Ed.Send(SCI_GETFIRSTVISIBLELINE); int a = (int)Ed.Send(SCI_DOCLINEFROMVISIBLE, f), b = (int)Ed.Send(SCI_DOCLINEFROMVISIBLE, f + Ed.Send(SCI_LINESONSCREEN) + 1); return (Ed.LineStart(a), Ed.LineEnd(Math.Min(b, Ed.LineCount - 1))); }
    void Decorate()
    {
        if (Current is not { } d) return; bool big = d.Large && S.LargeFileRestriction; var (a, b) = Visible();
        if (b - a > 2_000_000) b = a + 2_000_000;
        Ed.ClearIndicator(Styler.IndUrl, a, b - a);
        if (S.Urls != UrlMode.Off && (!big || S.LargeFileAllowUrl)) { var t = Ed.GetRange(a, b); var m = new TextOps.ByteMapper(t, t.Length == b - a); foreach (var h in UrlScanner.Find(t, S.UriSchemes)) { int x = m.ToByte(h.Start); Ed.FillIndicator(Styler.IndUrl, a + x, m.ToByte(h.End) - x); } }
        if (!big || S.LargeFileAllowSmart) SmartHighlight(a, b); MatchTags(d, big);
    }
    string _smart = "";
    void SmartHighlight(long a, long b)
    {
        Ed.ClearIndicator(Styler.IndSmart); var other = Main.Other(this); if (S.SmartHighlightOtherView && other.Current != null && other.Visibility == Visibility.Visible) other.Ed.ClearIndicator(Styler.IndSmart); _smart = "";
        if (!S.SmartHighlight || !Ed.HasSelection || Ed.IsRect || Ed.SelCount > 1) return; long s = Ed.SelStart, e = Ed.SelEnd; if (e - s > 1024 || Ed.LineOf(s) != Ed.LineOf(e)) return;
        bool word = S.SmartHighlightUseFind ? S.FindWholeWord : S.SmartHighlightWholeWord, mc = S.SmartHighlightUseFind ? S.FindMatchCase : S.SmartHighlightCase; var q = Ed.GetRange(s, e); if (q.Trim() == "") return;
        if (word && (Ed.Send(SCI_WORDSTARTPOSITION, s, 1) != s || Ed.Send(SCI_WORDENDPOSITION, s, 1) != e)) return; _smart = q; int flags = (word ? SCFIND_WHOLEWORD : 0) | (mc ? SCFIND_MATCHCASE : 0);
        MarkAll(Ed, Styler.IndSmart, q, flags, a, b); if (S.SmartHighlightOtherView && other.Current != null && other.Visibility == Visibility.Visible) { var (x, y) = other.Visible(); MarkAll(other.Ed, Styler.IndSmart, q, flags, x, y); }
    }
    public static int MarkAll(SciEditor ed, int ind, string q, int flags, long a, long b)
    {
        var u = Encoding.UTF8.GetBytes(q); if (u.Length == 0) return 0; int n = 0; ed.Send(SCI_SETSEARCHFLAGS, flags);
        while (a < b) { ed.Send(SCI_SETTARGETRANGE, a, b); long p = ed.SendBytes(SCI_SEARCHINTARGET, u.Length, u); if (p < 0) break; long e = ed.Send(SCI_GETTARGETEND); if (e <= p) break; ed.FillIndicator(ind, p, e - p); n++; a = e; }
        return n;
    }
    bool _tagged;
    void MatchTags(DocBuffer d, bool big)
    {
        if (_tagged) { Ed.ClearIndicator(Styler.IndTagMatch); Ed.ClearIndicator(Styler.IndTagAttr); _tagged = false; }
        if (!S.TagMatch || big || d.Udl != null || d.Lang.Lexer is not ("xml" or "hypertext" or "phpscript") || Ed.Length > 8_000_000 || Ed.SelCount > 1) return;
        var (t, _) = Text(); if (TagMatcher.Find(t, CharOf(Ed.Pos)) is not { } m) return; _tagged = true;
        void F(int ind, int s, int e) { if (e > s) { long x = ByteOf(s); Ed.FillIndicator(ind, x, ByteOf(e) - x); } }
        F(Styler.IndTagMatch, m.Open.Start, m.Open.NameEnd); F(Styler.IndTagMatch, m.Open.End - (m.Open.SelfClose ? 2 : 1), m.Open.End); if (m.Close is { } c) F(Styler.IndTagMatch, c.Start, c.End);
        if (S.TagAttributes) foreach (var (s, e) in TagMatcher.Attributes(t, m.Open)) F(Styler.IndTagAttr, s, e);
    }
}

/// <summary>Finds the XML/HTML element around a position.</summary>
public static class TagMatcher
{
    public readonly record struct Tag(int Start, int NameEnd, int End, bool IsClose, bool SelfClose, string Name);
    static readonly HashSet<string> Void = new(StringComparer.OrdinalIgnoreCase) { "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr" };
    static bool NameCh(char c) => char.IsLetterOrDigit(c) || c is '-' or '_' or ':' or '.';
    static IEnumerable<Tag> Scan(string t, int from)
    {
        for (int i = t.IndexOf('<', from); i >= 0 && i < t.Length - 1; i = i + 1 >= t.Length ? -1 : t.IndexOf('<', i))
        {
            if (string.CompareOrdinal(t, i, "<!--", 0, 4) == 0) { int e = t.IndexOf("-->", i + 4, StringComparison.Ordinal); if (e < 0) yield break; i = e + 3; continue; }
            if (string.CompareOrdinal(t, i, "<![CDATA[", 0, 9) == 0) { int e = t.IndexOf("]]>", i, StringComparison.Ordinal); if (e < 0) yield break; i = e + 3; continue; }
            if (t[i + 1] == '?') { int e = t.IndexOf("?>", i, StringComparison.Ordinal); if (e < 0) yield break; i = e + 2; continue; }
            bool close = t[i + 1] == '/'; int n = i + (close ? 2 : 1), ne = n; while (ne < t.Length && NameCh(t[ne])) ne++; if (ne == n || char.IsDigit(t[n])) { i++; continue; }
            int q = ne; char quote = '\0'; while (q < t.Length && (quote != 0 || t[q] != '>')) { if (quote != 0) { if (t[q] == quote) quote = '\0'; } else if (t[q] is '"' or '\'') quote = t[q]; else if (t[q] == '<') break; q++; }
            if (q >= t.Length || t[q] != '>') { i = ne; continue; }
            var name = t[n..ne]; yield return new(i, ne, q + 1, close, t[q - 1] == '/', name); i = q + 1;
            if (!close && t[i - 2] != '/' && (name.Equals("script", StringComparison.OrdinalIgnoreCase) || name.Equals("style", StringComparison.OrdinalIgnoreCase))) { int e = t.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase); if (e >= 0) i = e; }
        }
    }
    public static (Tag Open, Tag? Close)? Find(string t, int pos)
    {
        // Cheap test first: the caret has to be inside "<...>".
        int lt = pos > 0 ? t.LastIndexOf('<', Math.Min(pos - 1, t.Length - 1)) : -1; if (lt < 0 || pos - lt > 4000) { if (pos < t.Length && t[pos] == '<') lt = pos; else return null; }
        var stack = new List<Tag>(); Tag? want = null; int depth = -1;
        foreach (var g in Scan(t, 0))
        {
            bool hit = pos >= g.Start && pos <= g.End && (pos < g.End || pos > g.Start); if (want == null && g.Start > pos) return null;
            if (!g.IsClose)
            {
                if (g.SelfClose || Void.Contains(g.Name)) { if (hit) return (g, null); continue; }
                stack.Add(g); if (hit) { want = g; depth = stack.Count; }
            }
            else
            {
                int i = stack.FindLastIndex(x => x.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)); if (i < 0) { if (hit) return null; continue; }
                var o = stack[i]; stack.RemoveRange(i, stack.Count - i); if (hit) return (o, g); if (want != null && i < depth) return i == depth - 1 ? (o, g) : null;
            }
        }
        return null;
    }
    public static IEnumerable<(int, int)> Attributes(string t, Tag g)
    {
        int i = g.NameEnd; while (i < g.End - 1) { while (i < g.End && (char.IsWhiteSpace(t[i]) || t[i] == '/')) i++; int s = i; while (i < g.End && NameCh(t[i])) i++; if (i == s) { i++; continue; } int j = i; while (j < g.End && char.IsWhiteSpace(t[j])) j++; if (j < g.End && t[j] == '=') { j++; while (j < g.End && char.IsWhiteSpace(t[j])) j++; if (j < g.End && t[j] is '"' or '\'') { int e = t.IndexOf(t[j], j + 1); i = e < 0 || e >= g.End ? g.End - 1 : e + 1; } else { while (j < g.End - 1 && !char.IsWhiteSpace(t[j])) j++; i = j; } } yield return (s, i); }
    }
}
