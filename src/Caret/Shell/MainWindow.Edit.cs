using System.Diagnostics;
using System.Globalization;
using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Cmd;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class MainWindow
{
    long _beginSel = -1; bool _beginCol; DocBuffer? _beginDoc;
    void RegisterEdit()
    {
        bool W() => Active.Current is { } d && !d.ReadOnly; bool Sel() => Ed.HasSelection; bool Any() => Ed.HasSelection || S.CopyLineWithoutSelection;
        On(IDM_EDIT_UNDO, () => { if (Ed.Send(SCI_CANUNDO) != 0) Ed.Send(SCI_UNDO); }, null, W); On(IDM_EDIT_REDO, () => { if (Ed.Send(SCI_CANREDO) != 0) Ed.Send(SCI_REDO); }, null, W);
        On(IDM_EDIT_CUT, () => { if (CopySelection()) { if (Ed.HasSelection) Ed.Send(SCI_CLEAR); else Ed.Send(SCI_LINEDELETE); } }, null, () => W() && Any()); On(IDM_EDIT_COPY, () => { CopySelection(); }, null, Any); On(IDM_EDIT_PASTE, () => { if (Native.GetClipboardText(Hwnd) is { } c) Paste(c.text, c.shape); }, null, W); On(IDM_EDIT_DELETE, () => { Ed.Send(SCI_CLEAR); }, null, W); On(IDM_EDIT_SELECTALL, () => { Ed.Send(SCI_SELECTALL); });
        On(IDM_EDIT_BEGINENDSELECT, () => BeginEnd(false), () => _beginSel >= 0 && !_beginCol); On(IDM_EDIT_BEGINENDSELECT_COLUMNMODE, () => BeginEnd(true), () => _beginSel >= 0 && _beginCol);
        void Date(int id, Func<DateTime, string> f) => On(id, () => Insert_(f(DateTime.Now)), null, W);
        Date(IDM_EDIT_INSERT_DATETIME_SHORT, d => S.ReverseDateOrder ? $"{d:d} {d:t}" : $"{d:t} {d:d}"); Date(IDM_EDIT_INSERT_DATETIME_LONG, d => S.ReverseDateOrder ? $"{d:D} {d:t}" : $"{d:t} {d:D}"); Date(IDM_EDIT_INSERT_DATETIME_CUSTOMIZED, d => { try { return d.ToString(S.DateFormat); } catch (FormatException) { return d.ToString("s"); } });
        On(IDM_EDIT_FULLPATHTOCLIP, () => Clip(Doc.FullName)); On(IDM_EDIT_FILENAMETOCLIP, () => Clip(Doc.Name)); On(IDM_EDIT_CURRENTDIRTOCLIP, () => Clip(Doc.Directory ?? "")); On(IDM_EDIT_COPY_ALL_NAMES, () => Clip(string.Join("\r\n", AllDocs.Select(d => d.Name)))); On(IDM_EDIT_COPY_ALL_PATHS, () => Clip(string.Join("\r\n", AllDocs.Select(d => d.FullName))));
        On(IDM_EDIT_INS_TAB, () => { Ed.Send(Ed.HasSelection && Ed.LineOf(Ed.SelStart) != Ed.LineOf(Ed.SelEnd) ? SCI_TAB : SCI_LINEINDENT); }, null, W); On(IDM_EDIT_RMV_TAB, () => { Ed.Send(Ed.HasSelection && Ed.LineOf(Ed.SelStart) != Ed.LineOf(Ed.SelEnd) ? SCI_BACKTAB : SCI_LINEDEDENT); }, null, W);
        foreach (var (id, k) in new[] { (IDM_EDIT_UPPERCASE, CaseKind.Upper), (IDM_EDIT_LOWERCASE, CaseKind.Lower), (IDM_EDIT_PROPERCASE_FORCE, CaseKind.ProperForce), (IDM_EDIT_PROPERCASE_BLEND, CaseKind.ProperBlend), (IDM_EDIT_SENTENCECASE_FORCE, CaseKind.SentenceForce), (IDM_EDIT_SENTENCECASE_BLEND, CaseKind.SentenceBlend), (IDM_EDIT_INVERTCASE, CaseKind.Invert), (IDM_EDIT_RANDOMCASE, CaseKind.Random) }) On(id, () => MapSelections(s => TextOps.ConvertCase(s, k)), null, () => W() && Sel());
        On(IDM_EDIT_DUP_LINE, () => { Ed.Send(SCI_LINEDUPLICATE); }, null, W); On(IDM_EDIT_LINE_UP, () => { Ed.Send(SCI_MOVESELECTEDLINESUP); }, null, W); On(IDM_EDIT_LINE_DOWN, () => { Ed.Send(SCI_MOVESELECTEDLINESDOWN); }, null, W);
        On(IDM_EDIT_REMOVE_ANY_DUP_LINES, () => MapLines(TextOps.RemoveDuplicateLines), null, W); On(IDM_EDIT_REMOVE_CONSECUTIVE_DUP_LINES, () => MapLines(TextOps.RemoveConsecutiveDuplicates), null, W); On(IDM_EDIT_REMOVEEMPTYLINES, () => MapLines(l => TextOps.RemoveEmptyLines(l, false)), null, W); On(IDM_EDIT_REMOVEEMPTYLINESWITHBLANK, () => MapLines(l => TextOps.RemoveEmptyLines(l, true)), null, W);
        On(IDM_EDIT_SPLIT_LINES, () => { var (a, b) = SelLines(); Ed.Send(SCI_SETTARGETRANGE, Ed.LineStart(a), Ed.LineEnd(b)); int edge = (S.EdgeColumns ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out int v) ? v : 0).FirstOrDefault(); Ed.Send(SCI_LINESSPLIT, edge > 0 ? Ed.Send(SCI_TEXTWIDTH, STYLE_DEFAULT, new string('P', edge)) : 0); }, null, W);
        On(IDM_EDIT_JOIN_LINES, () => { var (a, b) = SelLines(); if (b > a) { Ed.Send(SCI_SETTARGETRANGE, Ed.LineStart(a), Ed.LineEnd(b)); Ed.Send(SCI_LINESJOIN); } }, null, () => W() && Sel());
        On(IDM_EDIT_BLANKLINEABOVECURRENT, () => { int l = Ed.CurLine; long p = Ed.LineStart(l); using (Ed.Group()) { Ed.Send(SCI_INSERTTEXT, p, Ed.EolText); Ed.GoTo(p); } }, null, W); On(IDM_EDIT_BLANKLINEBELOWCURRENT, () => { long p = Ed.LineEnd(Ed.CurLine); using (Ed.Group()) { Ed.Send(SCI_INSERTTEXT, p, Ed.EolText); Ed.GoTo(p + Ed.EolText.Length); } }, null, W);
        void Sort(int asc, int desc, SortKind k) { On(asc, () => SortLines(k, false), null, W); if (desc != 0) On(desc, () => SortLines(k, true), null, W); }
        Sort(IDM_EDIT_SORTLINES_REVERSE_ORDER, 0, SortKind.Reverse); Sort(IDM_EDIT_SORTLINES_RANDOMLY, 0, SortKind.Random); Sort(IDM_EDIT_SORTLINES_LEXICOGRAPHIC_ASCENDING, IDM_EDIT_SORTLINES_LEXICOGRAPHIC_DESCENDING, SortKind.Lexicographic); Sort(IDM_EDIT_SORTLINES_LEXICO_CASE_INSENS_ASCENDING, IDM_EDIT_SORTLINES_LEXICO_CASE_INSENS_DESCENDING, SortKind.LexicographicIgnoreCase); Sort(IDM_EDIT_SORTLINES_LOCALE_ASCENDING, IDM_EDIT_SORTLINES_LOCALE_DESCENDING, SortKind.Locale); Sort(IDM_EDIT_SORTLINES_INTEGER_ASCENDING, IDM_EDIT_SORTLINES_INTEGER_DESCENDING, SortKind.Integer); Sort(IDM_EDIT_SORTLINES_DECIMALCOMMA_ASCENDING, IDM_EDIT_SORTLINES_DECIMALCOMMA_DESCENDING, SortKind.DecimalComma); Sort(IDM_EDIT_SORTLINES_DECIMALDOT_ASCENDING, IDM_EDIT_SORTLINES_DECIMALDOT_DESCENDING, SortKind.DecimalDot); Sort(IDM_EDIT_SORTLINES_LENGTH_ASCENDING, IDM_EDIT_SORTLINES_LENGTH_DESCENDING, SortKind.Length);
        On(IDM_EDIT_BLOCK_COMMENT, () => LineComment(0), null, W); On(IDM_EDIT_BLOCK_COMMENT_SET, () => LineComment(1), null, W); On(IDM_EDIT_BLOCK_UNCOMMENT, () => LineComment(2), null, W); On(IDM_EDIT_STREAM_COMMENT, () => StreamComment(), null, W); On(IDM_EDIT_STREAM_UNCOMMENT, () => { StreamUncomment(); }, null, W);
        On(IDM_EDIT_AUTOCOMPLETE, () => Active.ShowCompletion(0), null, W); On(IDM_EDIT_AUTOCOMPLETE_CURRENTFILE, () => Active.ShowCompletion(1), null, W); On(IDM_EDIT_AUTOCOMPLETE_PATH, () => Active.ShowPathCompletion(), null, W); On(IDM_EDIT_FUNCCALLTIP, () => Active.ShowCallTip()); On(IDM_EDIT_FUNCCALLTIP_PREVIOUS, () => Active.CallTipStep(-1)); On(IDM_EDIT_FUNCCALLTIP_NEXT, () => Active.CallTipStep(1));
        On(IDM_EDIT_TRIMTRAILING, () => Trim(true, false), null, W); On(IDM_EDIT_TRIMLINEHEAD, () => Trim(false, true), null, W); On(IDM_EDIT_TRIM_BOTH, () => Trim(true, true), null, W); On(IDM_EDIT_EOL2WS, () => EolToSpace(), null, W); On(IDM_EDIT_TRIMALL, () => { using (Ed.Group()) { Trim(true, true); EolToSpace(); } }, null, W);
        On(IDM_EDIT_TAB2SW, () => MapLines(l => [.. l.Select(x => TextOps.TabsToSpaces(x, Tab))]), null, W); On(IDM_EDIT_SW2TAB_ALL, () => MapLines(l => [.. l.Select(x => TextOps.SpacesToTabs(x, Tab, false))]), null, W); On(IDM_EDIT_SW2TAB_LEADING, () => MapLines(l => [.. l.Select(x => TextOps.SpacesToTabs(x, Tab, true))]), null, W);
        On(IDM_EDIT_PASTE_AS_HTML, () => PasteRaw(Native.Html), null, W); On(IDM_EDIT_PASTE_AS_RTF, () => PasteRaw(Native.Rtf), null, W); On(IDM_EDIT_COPY_BINARY, () => CopyBinary(false), null, Sel); On(IDM_EDIT_CUT_BINARY, () => CopyBinary(true), null, () => W() && Sel()); On(IDM_EDIT_PASTE_BINARY, () => { if (Native.GetClipboardBytes(Hwnd, Native.RawText) is { } b && Native.GetClipboardBytes(Hwnd, Native.Binary) is { Length: >= 4 } n) { int len = Math.Min(BitConverter.ToInt32(n), b.Length); using (Ed.Group()) { Ed.Send(SCI_CLEAR); Ed.SendBytes(SCI_ADDTEXT, len, b.AsSpan(0, len)); } } else Execute(IDM_EDIT_PASTE); }, null, W);
        On(IDM_EDIT_OPENSELECTEDFILETOEDIT, () => OpenSelectedAsync(false)); On(IDM_EDIT_OPENSELECTEDFILEFOLDERINEXPLORER, () => OpenSelectedAsync(true)); On(IDM_EDIT_REDACT_SELECTION, () => { bool dot = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down); MapSelections(s => string.Concat(s.EnumerateRunes().Select(r => r.Value is 10 or 13 ? r.ToString() : dot ? "●" : "█"))); }, null, () => W() && Sel());
        On(IDM_EDIT_SEARCHONINTERNET, () => { var q = Ed.HasSelection ? Ed.Selected : WordAtCaret(); if (q != "") OpenUrl((S.SearchEngine switch { 0 when S.CustomSearchEngine != "" => S.CustomSearchEngine, 2 => "https://search.yahoo.com/search?q=$(CURRENT_WORD)", 3 => "https://stackoverflow.com/search?q=$(CURRENT_WORD)", 4 => "https://www.bing.com/search?q=$(CURRENT_WORD)", 5 => "https://www.google.com/search?q=$(CURRENT_WORD)", _ => "https://duckduckgo.com/?q=$(CURRENT_WORD)" }).Replace("$(CURRENT_WORD)", Uri.EscapeDataString(q))); }); On(IDM_EDIT_CHANGESEARCHENGINE, () => new PreferencesWindow(this, "Search Engine").Show());
        foreach (var (all, next, f) in new[] { (IDM_EDIT_MULTISELECTALL, IDM_EDIT_MULTISELECTNEXT, 0), (IDM_EDIT_MULTISELECTALLMATCHCASE, IDM_EDIT_MULTISELECTNEXTMATCHCASE, SCFIND_MATCHCASE), (IDM_EDIT_MULTISELECTALLWHOLEWORD, IDM_EDIT_MULTISELECTNEXTWHOLEWORD, SCFIND_WHOLEWORD), (IDM_EDIT_MULTISELECTALLMATCHCASEWHOLEWORD, IDM_EDIT_MULTISELECTNEXTMATCHCASEWHOLEWORD, SCFIND_MATCHCASE | SCFIND_WHOLEWORD) }) { On(all, () => MultiSelect(f, true)); On(next, () => MultiSelect(f, false)); }
        On(IDM_EDIT_MULTISELECTUNDO, () => { if (Ed.SelCount > 1) { Ed.Send(SCI_DROPSELECTIONN, Ed.SelCount - 1); Ed.Send(SCI_SETMAINSELECTION, Ed.SelCount - 1); Ed.Send(SCI_SCROLLCARET); } }, null, () => Ed.SelCount > 1); On(IDM_EDIT_MULTISELECTSSKIP, () => { int n = Ed.SelCount; MultiSelect(_multiFlags, false); if (Ed.SelCount > n) Ed.Send(SCI_DROPSELECTIONN, n - 1); }, null, Sel);
        On(IDM_EDIT_COLUMNMODETIP, () => InfoAsync("Column mode", "Hold Alt and drag with the mouse, or hold Alt+Shift and press the arrow keys, to select a column.\n\nHold Ctrl and click to add more carets, then type in all of them at once. \"Begin/End Select in Column Mode\" on the Edit menu selects a large column without dragging.")); On(IDM_EDIT_COLUMNMODE, () => new ColumnWindow(this).Show(), null, W);
        On(IDM_EDIT_TOGGLEREADONLY, () => { Doc.UserReadOnly = !Doc.UserReadOnly; SetRo(Doc); }, () => Doc.UserReadOnly); On(IDM_EDIT_SETREADONLYFORALLDOCS, () => { foreach (var d in AllDocs) { d.UserReadOnly = true; SetRo(d); } }); On(IDM_EDIT_CLEARREADONLYFORALLDOCS, () => { foreach (var d in AllDocs) { d.UserReadOnly = false; SetRo(d); } });
        On(IDM_EDIT_TOGGLESYSTEMREADONLY, async () => { var d = Doc; try { File.SetAttributes(d.Path, File.GetAttributes(d.Path) ^ FileAttributes.ReadOnly); d.FileReadOnly = !d.FileReadOnly; SetRo(d); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await InfoAsync("Read-only attribute", e.Message); } }, () => Doc.FileReadOnly, () => !Doc.IsUntitled);
        On(IDM_EDIT_RTL, () => { Doc.Rtl = true; Ed.Send(SCI_SETBIDIRECTIONAL, 2); }, () => Doc.Rtl); On(IDM_EDIT_LTR, () => { Doc.Rtl = false; Ed.Send(SCI_SETBIDIRECTIONAL, 0); }, () => !Doc.Rtl);
    }
    void SetRo(DocBuffer d) { With(d, e => e.ReadOnly = d.ReadOnly); StateChanged(d); if (d == Active.Current) UpdateAll(); }
    int Tab => (int)Ed.Send(SCI_GETTABWIDTH); public void Clip(string s) { if (Native.SetClipboard(Hwnd, s)) Flash("Copied to the clipboard."); else Flash("Another program is using the clipboard.", true); }

    // ---- clipboard ---------------------------------------------------------------------------------------
    bool CopySelection()
    {
        bool ok; if (Ed.HasSelection || Ed.SelCount > 1) { var t = Ed.IsRect || Ed.SelCount == 1 ? Ed.SelectedAll : string.Join(Ed.EolText, Selections().Select(x => Ed.GetRange(x.a, x.b))); ok = Native.SetClipboard(Hwnd, t, Ed.IsRect ? Native.Shape.Rectangular : Native.Shape.Stream); }
        else { if (!S.CopyLineWithoutSelection) return false; ok = Native.SetClipboard(Hwnd, Ed.LineText(Ed.CurLine) + Ed.EolText, Native.Shape.Line); } if (!ok) Flash("Another program is using the clipboard.", true); return ok;
    }
    void CopyBinary(bool cut) { var b = Ed.RangeBytes(Ed.SelStart, Ed.SelEnd).ToArray(); if (Native.SetClipboard(Hwnd, Encoding.UTF8.GetString(b), Native.Shape.Stream, (Native.Binary, BitConverter.GetBytes(b.Length)), (Native.RawText, b)) && cut) Ed.Send(SCI_CLEAR); }
    void PasteRaw(uint fmt) { if (Native.GetClipboardBytes(Hwnd, fmt) is not { } b) { Flash("The clipboard has no content in that format."); return; } int z = Array.IndexOf(b, (byte)0); if (z >= 0) b = b[..z]; Insert_(fmt == Native.Html ? Encoding.UTF8.GetString(b) : Encoding.Latin1.GetString(b)); }
    void Insert_(string s) { if (Ed.SelCount > 1) MapSelections(_ => s, true); else Ed.ReplaceSel(s); }
    /// <summary>Selections in document order.</summary>
    List<(long a, long b)> Selections() => [.. Enumerable.Range(0, Ed.SelCount).Select(i => (a: Ed.Send(SCI_GETSELECTIONNSTART, i), b: Ed.Send(SCI_GETSELECTIONNEND, i))).OrderBy(x => x.a)];
    internal void Paste(string text, Native.Shape shape = Native.Shape.Stream)
    {
        if (Doc.ReadOnly) return; var eol = Ed.EolText;
        using (Ed.Group())
        {
            if (shape == Native.Shape.Rectangular)
            {
                if (Ed.HasSelection || Ed.IsRect) Ed.Send(SCI_CLEAR); var ls = TextOps.SplitLines(text); if (ls.Count > 1 && ls[^1] == "") ls.RemoveAt(ls.Count - 1); long at = Ed.SelStart; int line = Ed.LineOf(at); long col = Ed.Send(SCI_GETCOLUMN, at) + Ed.Send(SCI_GETSELECTIONNCARETVIRTUALSPACE, 0); long end = at; int w = ls.Max(l => l.Length);
                for (int i = 0; i < ls.Count; i++)
                {
                    if (line + i >= Ed.LineCount) Ed.Send(SCI_APPENDTEXT, eol.Length, eol); long p = Ed.Send(SCI_FINDCOLUMN, line + i, col), c = Ed.Send(SCI_GETCOLUMN, p); bool more = p < Ed.LineEnd(line + i); var s = (c < col ? new string(' ', (int)(col - c)) : "") + (more ? ls[i].PadRight(w) : ls[i]); Ed.Send(SCI_INSERTTEXT, p, s); end = p + Encoding.UTF8.GetByteCount(s);
                }
                Ed.GoTo(end); return;
            }
            text = text.WithEol(eol);
            if (shape == Native.Shape.Line && !Ed.HasSelection) { long p = Ed.LineStart(Ed.CurLine), c = Ed.Pos; Ed.Send(SCI_INSERTTEXT, p, text); Ed.GoTo(c + Encoding.UTF8.GetByteCount(text)); return; }
            if (Ed.SelCount > 1) { var ls = TextOps.SplitLines(text.EndsWith(eol) ? text[..^eol.Length] : text); int i = 0; bool each = ls.Count == Ed.SelCount; MapSelections(_ => each ? ls[i++] : text, true); return; }
            Ed.ReplaceSel(text); Ed.Send(SCI_SCROLLCARET); Ed.Send(SCI_CHOOSECARETX);
        }
    }
    void BeginEnd(bool column)
    {
        if (_beginSel < 0 || _beginDoc != Doc || _beginCol != column) { _beginSel = Ed.Pos; _beginCol = column; _beginDoc = Doc; Flash("Selection started. Move the caret, then run the command again."); return; }
        if (column) { Ed.Send(SCI_CHANGESELECTIONMODE, SC_SEL_RECTANGLE); Ed.Send(SCI_SETRECTANGULARSELECTIONANCHOR, _beginSel); Ed.Send(SCI_SETRECTANGULARSELECTIONCARET, Ed.Pos); } else Ed.Send(SCI_SETANCHOR, _beginSel); _beginSel = -1;
    }

    // ---- transforms --------------------------------------------------------------------------------------
    /// <summary>Replaces each selection with f(text) and keeps the results selected.</summary>
    public void MapSelections(Func<string, string> f, bool collapse = false)
    {
        var sel = Selections(); bool rect = Ed.IsRect; long ra = Ed.Send(SCI_GETRECTANGULARSELECTIONANCHOR), rc = Ed.Send(SCI_GETRECTANGULARSELECTIONCARET); var texts = sel.Select(x => f(Ed.GetRange(x.a, x.b))).ToList(); var outp = new List<(long, long)>(); long shift = 0;
        using (Ed.Group()) for (int i = 0; i < sel.Count; i++) { var (a, b) = sel[i]; long n = Encoding.UTF8.GetByteCount(texts[i]); Ed.ReplaceRange(a + shift, b + shift, texts[i]); outp.Add((a + shift, a + shift + n)); shift += n - (b - a); }
        if (rect && shift == 0 && !collapse) { Ed.Send(SCI_SETRECTANGULARSELECTIONANCHOR, ra); Ed.Send(SCI_SETRECTANGULARSELECTIONCARET, rc); return; }
        for (int i = 0; i < outp.Count; i++) Ed.Send(i == 0 ? SCI_SETSELECTION : SCI_ADDSELECTION, outp[i].Item2, collapse ? outp[i].Item2 : outp[i].Item1);
    }
    /// <summary>Lines touched by the selection; the whole document when nothing spans a line.</summary>
    (int a, int b) SelLines() { int a = Ed.LineOf(Ed.SelStart), b = Ed.LineOf(Ed.SelEnd); if (b > a && Ed.SelEnd == Ed.LineStart(b)) b--; return (a, b); }
    (int a, int b, bool sel) Scope() { if (!Ed.HasSelection || Ed.LineOf(Ed.SelStart) == Ed.LineOf(Ed.SelEnd)) return (0, Ed.LineCount - 1, false); var (a, b) = SelLines(); return (a, b, true); }
    public void MapLines(Func<List<string>, List<string>> f)
    {
        var (a, b, sel) = Scope(); long s = Ed.LineStart(a), e = Ed.LineEnd(b); var src = Ed.GetRange(s, e); var l = TextOps.SplitLines(src); bool tail = !sel && l.Count > 1 && l[^1] == ""; if (tail) l.RemoveAt(l.Count - 1); int before = l.Count; var r = f(l); var t = string.Join(Ed.EolText, r) + (tail && r.Count > 0 ? Ed.EolText : "");
        if (t == src) return; long pos = Ed.Pos; using (Ed.Group()) { if (r.Count == 0 && sel && b + 1 < Ed.LineCount) e = Ed.LineStart(b + 1); Ed.ReplaceRangeMinimal(s, e, t); } if (sel) Ed.Select(s, s + Encoding.UTF8.GetByteCount(t)); else Ed.GoTo(Math.Min(pos, Ed.Length));
    }
    void SortLines(SortKind k, bool desc)
    {
        int c1 = 0, c2 = -1; long ra = 0, rc = 0; bool rect = Ed.IsRect; if (rect) { ra = Ed.Send(SCI_GETRECTANGULARSELECTIONANCHOR); rc = Ed.Send(SCI_GETRECTANGULARSELECTIONCARET); long x = Ed.Send(SCI_GETCOLUMN, ra), y = Ed.Send(SCI_GETCOLUMN, rc); c1 = (int)Math.Min(x, y); c2 = (int)Math.Max(x, y); if (c1 == c2) c2 = -1; }
        try { MapLines(l => TextOps.Sort(l, k, desc, c1, c2)); if (rect) { Ed.Send(SCI_SETRECTANGULARSELECTIONANCHOR, ra); Ed.Send(SCI_SETRECTANGULARSELECTIONCARET, rc); } } catch (SortException e) { _ = InfoAsync("Sort lines", e.Message); }
    }
    void Trim(bool trail, bool lead) { var (a, b, _) = Scope(); TrimLines(Ed, a, b, trail, lead); }
    static void TrimLines(SciEditor e, int a, int b, bool trail, bool lead)
    {
        using var _ = e.Group(); for (int l = b; l >= a; l--)
        {
            long s = e.LineStart(l), n = e.LineEnd(l); var t = e.RangeBytes(s, n); int x = 0, y = t.Length; if (trail) while (y > 0 && t[y - 1] is 32 or 9 && y > 0) y--; if (lead) while (x < y && t[x] is 32 or 9 && x < y) x++;
            int len = t.Length; if (y < len) e.Send(SCI_DELETERANGE, s + y, len - y); if (x > 0) e.Send(SCI_DELETERANGE, s, x);
        }
    }
    void EolToSpace() { var (a, b, _) = Scope(); Ed.Send(SCI_SETTARGETRANGE, Ed.LineStart(a), Ed.LineEnd(b)); long s = Ed.LineStart(a), e = Ed.LineEnd(b); var t = Ed.GetRange(s, e).WithEol(" "); using (Ed.Group()) Ed.ReplaceRange(s, e, t); }

    // ---- comments ----------------------------------------------------------------------------------------
    (string line, string open, string close) Comment()
    {
        if (Doc.Udl is { } u) { var c = UdlDefinition.Slots(u.Lists["Comments"], 5); string F(int i) => c[i].FirstOrDefault(x => x != "((EOL))") ?? ""; return (F(0), F(3), F(4)); } var l = Doc.Lang; if (l.Lexer == "hypertext" && l.Name != "html" && Ed.Send(SCI_GETSTYLEAT, Ed.SelStart) is >= 104 and <= 127 or 18 && App.Languages.ByName("php") is { } p && l.Lexer == "hypertext") return (p.CommentLine != "" ? p.CommentLine : "//", "/*", "*/"); return (l.CommentLine, l.CommentStart, l.CommentEnd);
    }
    /// <summary>mode: 0 toggle, 1 comment, 2 uncomment.</summary>
    void LineComment(int mode)
    {
        var (lc, open, close) = Comment(); bool pair = lc == ""; if (pair && open == "") { Flash("This language has no comment syntax."); return; } var (a, b) = SelLines(); bool had = Ed.HasSelection, caretLast = Ed.Pos >= Ed.Anchor; var pre = pair ? open : lc;
        using (Ed.Group()) for (int l = a; l <= b; l++)
        {
            var t = Ed.LineText(l); var body = t.TrimStart(' ', '\t'); if (body == "" && b > a) continue; long s = Ed.LineStart(l); long p = s + Encoding.UTF8.GetByteCount(t.AsSpan(0, t.Length - body.Length)); bool on = body.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && (!pair || body.TrimEnd().EndsWith(close));
            if (on && mode != 1) { int n = pre.Length + (body.Length > pre.Length && body[pre.Length] == ' ' ? 1 : 0); if (pair) { var tr = t.TrimEnd(); int k = close.Length + (tr.Length > close.Length && tr[^(close.Length + 1)] == ' ' && tr.Length - close.Length - 1 > t.Length - body.Length + n - 1 ? 1 : 0); long e = s + Encoding.UTF8.GetByteCount(tr); Ed.Send(SCI_DELETERANGE, e - k, k); } Ed.Send(SCI_DELETERANGE, p, Encoding.UTF8.GetByteCount(body.AsSpan(0, n))); }
            else if (mode != 2 && !(mode == 0 && on)) { if (pair) Ed.Send(SCI_INSERTTEXT, Ed.LineEnd(l), " " + close); Ed.Send(SCI_INSERTTEXT, p, pre + " "); }
        }
        if (had && b > a) { long s = Ed.LineStart(a), e = Ed.LineEnd(b); if (caretLast) Ed.Select(s, e); else Ed.Select(e, s); }
    }
    void StreamComment()
    {
        var (_, open, close) = Comment(); if (open == "") { LineComment(1); return; } long a = Ed.SelStart, b = Ed.SelEnd; if (a == b) { a = Ed.Send(SCI_WORDSTARTPOSITION, a, 1); b = Ed.Send(SCI_WORDENDPOSITION, a, 1); if (a == b) { a = Ed.LineStart(Ed.CurLine); b = Ed.LineEnd(Ed.CurLine); } }
        using (Ed.Group()) { Ed.Send(SCI_INSERTTEXT, b, " " + close); Ed.Send(SCI_INSERTTEXT, a, open + " "); } long n = Encoding.UTF8.GetByteCount(open) + 1; Ed.Select(a + n, b + n);
    }
    void StreamUncomment()
    {
        var (_, open, close) = Comment(); if (open == "") { LineComment(2); return; } var (t, _) = Active.Text(); int a = Active.CharOf(Ed.SelStart), b = Active.CharOf(Ed.SelEnd); int s = a + open.Length <= t.Length && string.CompareOrdinal(t, a, open, 0, open.Length) == 0 ? a : a > 0 ? t.LastIndexOf(open, Math.Min(a - 1 + open.Length, t.Length) - 1, StringComparison.Ordinal) : -1; if (s < 0) return; int e = t.IndexOf(close, Math.Max(s + open.Length, b - close.Length), StringComparison.Ordinal), inner = t.LastIndexOf(close, Math.Max(0, a - 1), StringComparison.Ordinal); if (e < 0 || inner > s && inner < a - close.Length) return;
        int s2 = s + open.Length, e1 = e; if (s2 < e1 && t[s2] == ' ') s2++; if (e1 > s2 && t[e1 - 1] == ' ') e1--; long bs = Active.ByteOf(s), bs2 = Active.ByteOf(s2), be = Active.ByteOf(e1), be2 = Active.ByteOf(e + close.Length); using (Ed.Group()) { Ed.Send(SCI_DELETERANGE, be, be2 - be); Ed.Send(SCI_DELETERANGE, bs, bs2 - bs); } Ed.Select(bs, be - (bs2 - bs));
    }

    // ---- multi select ------------------------------------------------------------------------------------
    int _multiFlags;
    void MultiSelect(int flags, bool all)
    {
        _multiFlags = flags; if (!Ed.HasSelection) { long p = Ed.Pos, a = Ed.Send(SCI_WORDSTARTPOSITION, p, 1), b = Ed.Send(SCI_WORDENDPOSITION, p, 1); if (a == b) return; Ed.Send(SCI_SETSELECTION, b, a); if (!all) return; }
        Ed.Send(SCI_SETSEARCHFLAGS, flags); Ed.Send(SCI_TARGETWHOLEDOCUMENT); Ed.Send(all ? SCI_MULTIPLESELECTADDEACH : SCI_MULTIPLESELECTADDNEXT); Ed.Send(SCI_SCROLLCARET);
    }
    public string WordAtCaret() { long p = Ed.Pos, a = Ed.Send(SCI_WORDSTARTPOSITION, p, 1), b = Ed.Send(SCI_WORDENDPOSITION, p, 1); return Ed.GetRange(a, b); }
    async Task OpenSelectedAsync(bool folder)
    {
        var t = Ed.HasSelection ? Ed.Selected.Trim(' ', '\t', '"', '\'', '<', '>') : PathAtCaret(); if (t == "" || t.Contains('\n')) { Flash("Select a file name first."); return; } string? hit = null;
        try { foreach (var c in new[] { t, Doc.Directory is { } d ? System.IO.Path.Combine(d, t) : null }.Concat(Workspace.Roots.Select(r => System.IO.Path.Combine(r, t)))) if (c != null && System.IO.Path.IsPathFullyQualified(c) && (File.Exists(c) || Directory.Exists(c))) { hit = System.IO.Path.GetFullPath(c); break; } } catch (ArgumentException) { }
        if (hit == null) { await InfoAsync("Open", $"\"{t}\" doesn't exist."); return; } if (folder || Directory.Exists(hit)) Shell("explorer.exe", File.Exists(hit) ? $"/select,\"{hit}\"" : $"\"{hit}\""); else await OpenAsync([hit]);
    }
    string PathAtCaret() { var l = Ed.LineText(Ed.CurLine); int p = Encoding.UTF8.GetCharCount(Ed.RangeBytes(Ed.LineStart(Ed.CurLine), Ed.Pos)); bool Ok(char c) => !" \t\"'<>|*?()[]{},;".Contains(c); int a = p, b = p; while (a > 0 && Ok(l[a - 1])) a--; while (b < l.Length && Ok(l[b])) b++; return l[a..b]; }
    public void OpenUrl(string u) { if (!Uri.TryCreate(u.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + u : u, UriKind.Absolute, out var uri)) { Flash("That link is not valid."); return; } if (uri.IsFile && !File.Exists(uri.LocalPath) && !Directory.Exists(uri.LocalPath)) { Flash($"{uri.LocalPath} doesn't exist."); return; } if (uri.IsFile && File.Exists(uri.LocalPath)) { _ = App.Run(() => OpenAsync([uri.LocalPath])); return; } Outside.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
}
