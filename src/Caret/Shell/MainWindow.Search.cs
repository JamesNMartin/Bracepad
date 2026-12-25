using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Caret.Core.Cmd;
using static Caret.Core.Sci;
namespace Caret;

public enum FindStatus { Found, Wrapped, NotFound, Bad }
public sealed partial class MainWindow
{
    public FindWindow? FindDialog; public FindOptions LastFind = new(); public string FindMessage = "";
    public static FindOptions FromSettings(string find, string repl = "") => new() { Find = find, Replace = repl, Mode = (SearchMode)S.FindMode, MatchCase = S.FindMatchCase, WholeWord = S.FindWholeWord && S.FindMode != 2, DotNewline = S.FindDotNewline };
    void RegisterSearch()
    {
        bool W() => Active.Current is { } d && !d.ReadOnly; void Dlg(int id, int tab, Func<bool>? en = null) => On(id, () => OpenFind(tab), null, en);
        Dlg(IDM_SEARCH_FIND, 0); Dlg(IDM_SEARCH_REPLACE, 1); Dlg(IDM_SEARCH_FINDINFILES, 2); Dlg(IDM_SEARCH_MARK, 4);
        void Next(bool back) { if (LastFind.Find == "" && S.FindHistory.Count > 0) LastFind = FromSettings(S.FindHistory[0]); if (LastFind.Find == "") { OpenFind(0); return; } Report(Find(LastFind, back, S.FindWrap)); }
        On(IDM_SEARCH_FINDNEXT, () => Next(false)); On(IDM_SEARCH_FINDPREV, () => Next(true));
        void SetAnd(bool back, bool vol) { var q = Ed.HasSelection ? Ed.Selected : WordAtCaret(); if (q == "") return; if (!Ed.HasSelection) { long a = Ed.Send(SCI_WORDSTARTPOSITION, Ed.Pos, 1); Ed.Select(a, a + Encoding.UTF8.GetByteCount(q)); } if (vol) { Report(Find(new() { Find = q, MatchCase = false }, back, S.FindWrap)); return; } Remember(S.FindHistory, q); LastFind = FromSettings(q) with { Mode = SearchMode.Normal }; Report(Find(LastFind, back, S.FindWrap)); }
        On(IDM_SEARCH_SETANDFINDNEXT, () => SetAnd(false, false)); On(IDM_SEARCH_SETANDFINDPREV, () => SetAnd(true, false)); On(IDM_SEARCH_VOLATILE_FINDNEXT, () => SetAnd(false, true)); On(IDM_SEARCH_VOLATILE_FINDPREV, () => SetAnd(true, true));
        On(IDM_SEARCH_FINDINCREMENT, OpenIncremental); On(IDM_FOCUS_ON_FOUND_RESULTS, () => { if (Dock.IsShown(Results) && Results.HasFocus) Active.FocusEditor(); else { Dock.Show(Results); Results.FocusContent(); } }); On(IDM_SEARCH_GOTONEXTFOUND, () => Results.Step(1)); On(IDM_SEARCH_GOTOPREVFOUND, () => Results.Step(-1));
        On(IDM_SEARCH_GOTOLINE, GoToAsync); On(IDM_SEARCH_GOTOMATCHINGBRACE, () => { if (Braces() is { } b) { Ed.Send(SCI_ENSUREVISIBLE, Ed.LineOf(b.other)); Ed.GoTo(b.other); Ed.Send(SCI_CHOOSECARETX); } }); On(IDM_SEARCH_SELECTMATCHINGBRACES, () => { if (Braces() is { } b) { long lo = Math.Min(b.at, b.other), hi = Math.Max(b.at, b.other); Ed.Select(lo + 1, hi); } });
        On(IDM_SEARCH_CHANGED_NEXT, () => JumpChange(1)); On(IDM_SEARCH_CHANGED_PREV, () => JumpChange(-1)); On(IDM_SEARCH_CLEAR_CHANGE_HISTORY, async () => { if (Doc.Dirty) { await InfoAsync("Clear change history", "Save the document first. Clearing the history also clears undo."); return; } Ed.Send(SCI_EMPTYUNDOBUFFER); Ed.Send(SCI_SETCHANGEHISTORY, 0); Ed.Send(SCI_SETCHANGEHISTORY, S.ChangeHistoryMargin || S.ChangeHistoryInText ? 3 | (S.ChangeHistoryInText ? 4 : 0) : 0); });
        int[] all = [IDM_SEARCH_MARKALLEXT1, IDM_SEARCH_MARKALLEXT2, IDM_SEARCH_MARKALLEXT3, IDM_SEARCH_MARKALLEXT4, IDM_SEARCH_MARKALLEXT5], one = [IDM_SEARCH_MARKONEEXT1, IDM_SEARCH_MARKONEEXT2, IDM_SEARCH_MARKONEEXT3, IDM_SEARCH_MARKONEEXT4, IDM_SEARCH_MARKONEEXT5], un = [IDM_SEARCH_UNMARKALLEXT1, IDM_SEARCH_UNMARKALLEXT2, IDM_SEARCH_UNMARKALLEXT3, IDM_SEARCH_UNMARKALLEXT4, IDM_SEARCH_UNMARKALLEXT5], up = [IDM_SEARCH_GOPREVMARKER1, IDM_SEARCH_GOPREVMARKER2, IDM_SEARCH_GOPREVMARKER3, IDM_SEARCH_GOPREVMARKER4, IDM_SEARCH_GOPREVMARKER5, IDM_SEARCH_GOPREVMARKER_DEF], dn = [IDM_SEARCH_GONEXTMARKER1, IDM_SEARCH_GONEXTMARKER2, IDM_SEARCH_GONEXTMARKER3, IDM_SEARCH_GONEXTMARKER4, IDM_SEARCH_GONEXTMARKER5, IDM_SEARCH_GONEXTMARKER_DEF], cp = [IDM_SEARCH_STYLE1TOCLIP, IDM_SEARCH_STYLE2TOCLIP, IDM_SEARCH_STYLE3TOCLIP, IDM_SEARCH_STYLE4TOCLIP, IDM_SEARCH_STYLE5TOCLIP, IDM_SEARCH_MARKEDTOCLIP];
        for (int i = 0; i < 6; i++) { int ind = i < 5 ? Styler.IndExt[i] : Styler.IndFound; On(up[i], () => JumpIndicator(ind, -1)); On(dn[i], () => JumpIndicator(ind, 1)); On(cp[i], () => Clip(string.Join(Ed.EolText, IndicatorRanges(ind).Select(r => Ed.GetRange(r.a, r.b))))); if (i == 5) break; On(all[i], () => StyleToken(ind, true)); On(one[i], () => StyleToken(ind, false)); On(un[i], () => Ed.ClearIndicator(ind)); }
        On(IDM_SEARCH_CLEARALLMARKS, () => { foreach (int i in Styler.IndExt) Ed.ClearIndicator(i); }); On(IDM_SEARCH_ALLSTYLESTOCLIP, () => Clip(string.Join(Ed.EolText, Styler.IndExt.SelectMany(i => IndicatorRanges(i)).OrderBy(r => r.a).Select(r => Ed.GetRange(r.a, r.b)))));
        const int BM = 1 << Styler.MarkBookmark; On(IDM_SEARCH_TOGGLE_BOOKMARK, () => { var (a, b) = SelLines(); for (int l = a; l <= b; l++) Ed.Send((Ed.Send(SCI_MARKERGET, l) & BM) != 0 ? SCI_MARKERDELETE : SCI_MARKERADD, l, Styler.MarkBookmark); });
        void Jump(int dir) { long l = dir > 0 ? Ed.Send(SCI_MARKERNEXT, Ed.CurLine + 1, BM) : Ed.CurLine == 0 ? -1 : Ed.Send(SCI_MARKERPREVIOUS, Ed.CurLine - 1, BM); if (l < 0) l = dir > 0 ? Ed.Send(SCI_MARKERNEXT, 0, BM) : Ed.Send(SCI_MARKERPREVIOUS, Ed.LineCount, BM); if (l >= 0) GoLine((int)l); else Flash("There are no bookmarks."); }
        On(IDM_SEARCH_NEXT_BOOKMARK, () => Jump(1)); On(IDM_SEARCH_PREV_BOOKMARK, () => Jump(-1)); On(IDM_SEARCH_CLEAR_BOOKMARKS, () => { Ed.Send(SCI_MARKERDELETEALL, Styler.MarkBookmark); }); On(IDM_SEARCH_INVERSEMARKS, () => { for (int l = 0; l < Ed.LineCount; l++) Ed.Send((Ed.Send(SCI_MARKERGET, l) & BM) != 0 ? SCI_MARKERDELETE : SCI_MARKERADD, l, Styler.MarkBookmark); });
        List<int> Marked() { var r = new List<int>(); for (long l = Ed.Send(SCI_MARKERNEXT, 0, BM); l >= 0; l = Ed.Send(SCI_MARKERNEXT, l + 1, BM)) r.Add((int)l); return r; } bool CopyMarked() { var m = Marked(); if (m.Count == 0) { Flash("There are no bookmarks."); return false; } Clip(string.Concat(m.Select(l => Ed.LineText(l) + Ed.EolText))); return true; }
        void Delete(IEnumerable<int> lines) { using (Ed.Group()) foreach (int l in lines.OrderDescending()) { Ed.Send(SCI_MARKERDELETE, l, Styler.MarkBookmark); long s = Ed.LineStart(l), e = l + 1 < Ed.LineCount ? Ed.LineStart(l + 1) : Ed.Length; if (l + 1 >= Ed.LineCount && l > 0) s = Ed.LineEnd(l - 1); Ed.Send(SCI_DELETERANGE, s, e - s); } }
        On(IDM_SEARCH_COPYMARKEDLINES, () => { CopyMarked(); }); On(IDM_SEARCH_CUTMARKEDLINES, () => { if (CopyMarked()) Delete(Marked()); }, null, W); On(IDM_SEARCH_DELETEMARKEDLINES, () => Delete(Marked()), null, W); On(IDM_SEARCH_DELETEUNMARKEDLINES, () => { var m = Marked().ToHashSet(); Delete(Enumerable.Range(0, Ed.LineCount).Where(l => !m.Contains(l))); }, null, W);
        On(IDM_SEARCH_PASTEMARKEDLINES, () => { if (Native.GetClipboardText(Hwnd) is not { } c) return; var t = c.text.WithEol(Ed.EolText); if (t.EndsWith(Ed.EolText)) t = t[..^Ed.EolText.Length]; using (Ed.Group()) foreach (int l in Marked().OrderDescending()) Ed.ReplaceRange(Ed.LineStart(l), Ed.LineEnd(l), t); }, null, W);
        On(IDM_SEARCH_FINDCHARINRANGE, () => new CharRangeWindow(this).Show());
    }
    public static void Remember(List<string> h, string v, int max = 30) { if (v == "") return; h.Remove(v); h.Insert(0, v); if (h.Count > max) h.RemoveRange(max, h.Count - max); }
    public void Report(FindStatus s) { if (s == FindStatus.NotFound) { Flash($"Can't find \"{LastFind.Find}\"."); if (!S.MuteSounds) Native.MessageBeep(0); } else if (s == FindStatus.Bad) Flash(FindMessage, true); else if (s == FindStatus.Wrapped) Flash(FindMessage); }
    /// <summary>Text of saved-before files with unsaved changes, so Find in Files sees what is on screen.</summary>
    public Dictionary<string, string> UnsavedTexts() { var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var d in AllDocs.Where(d => d.Dirty && !d.IsUntitled)) r[d.FullName] = d == Active.Current ? Active.Text().Text : With(d, e => e.GetText()); return r; }
    public void OpenFind(int tab)
    {
        string? fill = null; if (S.FindFillFromSelection) { var t = Ed.HasSelection ? Ed.SelEnd - Ed.SelStart <= S.FindFillMax ? Ed.Selected : "" : S.FindFillCaretWord ? WordAtCaret() : ""; if (t != "" && t.IndexOfAny(['\r', '\n']) < 0) fill = t; }
        if (FindDialog == null || FindDialog.IsClosed) FindDialog = new(this); FindDialog.Open(tab, fill);
    }
    void GoLine(int l) { Ed.Send(SCI_ENSUREVISIBLE, l); long first = Ed.Send(SCI_GETFIRSTVISIBLELINE), on = Ed.Send(SCI_LINESONSCREEN), v = Ed.Send(SCI_VISIBLEFROMDOCLINE, l); Ed.GoTo(Ed.LineStart(l)); if (v < first || v >= first + on) Ed.Send(SCI_SETFIRSTVISIBLELINE, Math.Max(0, v - on / 2)); Ed.Send(SCI_CHOOSECARETX); }

    // ---- searching the current document --------------------------------------------------------------------
    Searcher? Compile(FindOptions o) { try { return new(o); } catch (Exception e) when (e is PCRE.PcrePatternException or ArgumentException or FormatException) { FindMessage = "Invalid regular expression: " + e.Message; return null; } }
    public FindStatus Find(FindOptions o, bool back, bool wrap)
    {
        if (Ed.Length > EditorView.MaxText) return FindHuge(o, back, wrap); if (Compile(o) is not { } s) return FindStatus.Bad; var v = Active; var (t, _) = v.Text(); int a = v.CharOf(Ed.SelStart), b = v.CharOf(Ed.SelEnd);
        try
        {
            Searcher.Found? f; if (back) f = s.Previous(t, 0, a); else { f = s.Next(t, b, t.Length); if (f is { Hit.Length: 0 } z && z.Hit.Start == b && a == b) f = b < t.Length ? s.Next(t, b + (char.IsHighSurrogate(t[b]) ? 2 : 1), t.Length) : null; } bool wrapped = false;
            if (f == null && wrap) { f = back ? s.Previous(t, 0, t.Length) : s.Next(t, 0, t.Length); wrapped = f != null; } if (f is not { } h) return FindStatus.NotFound; Show_(v, h.Hit);
            FindMessage = back ? "Reached the top; continued from the bottom." : "Reached the bottom; continued from the top."; return wrapped ? FindStatus.Wrapped : FindStatus.Found;
        }
        catch (PCRE.PcreMatchException e) { FindMessage = e.Message; return FindStatus.Bad; }
    }
    /// <summary>.NET strings end at about a billion characters. Beyond that the editor searches its own bytes, without regular expressions.</summary>
    FindStatus FindHuge(FindOptions o, bool back, bool wrap)
    {
        if (o.Mode == SearchMode.Regex) { FindMessage = "Regular expressions can't be used in a document larger than 1 GB."; return FindStatus.Bad; }
        var q = Encoding.UTF8.GetBytes(o.Mode == SearchMode.Extended ? Searcher.Unescape(o.Find) : o.Find); if (q.Length == 0) return FindStatus.NotFound; Ed.Send(SCI_SETSEARCHFLAGS, (o.MatchCase ? SCFIND_MATCHCASE : 0) | (o.WholeWord ? SCFIND_WHOLEWORD : 0));
        long Scan(long from, long to) { Ed.Send(SCI_SETTARGETSTART, from); Ed.Send(SCI_SETTARGETEND, to); return Ed.SendBytes(SCI_SEARCHINTARGET, q.Length, q); } long p = back ? Scan(Ed.SelStart, 0) : Scan(Ed.SelEnd, Ed.Length); bool wrapped = false;
        if (p < 0 && wrap) { p = back ? Scan(Ed.Length, 0) : Scan(0, Ed.Length); wrapped = p >= 0; } if (p < 0) return FindStatus.NotFound; Ed.SelectAndShow(p, Ed.Send(SCI_GETTARGETEND)); FindMessage = back ? "Reached the top; continued from the bottom." : "Reached the bottom; continued from the top."; return wrapped ? FindStatus.Wrapped : FindStatus.Found;
    }
    static void Show_(EditorView v, Hit h) => v.Ed.SelectAndShow(v.ByteOf(h.Start), v.ByteOf(h.End));
    (int a, int b) Range(bool inSel) => inSel && Ed.HasSelection ? (Active.CharOf(Ed.SelStart), Active.CharOf(Ed.SelEnd)) : (0, Active.Text().Text.Length);
    public FindStatus ReplaceOne(FindOptions o, bool back, bool wrap)
    {
        if (Doc.ReadOnly) { FindMessage = "This document is read-only."; return FindStatus.Bad; } if (Compile(o) is not { } s) return FindStatus.Bad; var v = Active; var (t, _) = v.Text(); int a = v.CharOf(Ed.SelStart), b = v.CharOf(Ed.SelEnd);
        // The selection is replaced only when it is itself a match; otherwise this first finds one.
        if (s.Next(t, a, t.Length) is { } f && f.Hit.Start == a && f.Hit.End == b && (b > a || o.Mode == SearchMode.Regex)) { var r = s.ReplacementFor(t, f); long p = Ed.SelStart; Ed.ReplaceRange(p, Ed.SelEnd, r); long e = p + Encoding.UTF8.GetByteCount(r); if (back) Ed.Select(p, p); else Ed.Select(e, e); if (S.ReplaceStays) { Ed.Select(p, e); return FindStatus.Found; } }
        return Find(o, back, wrap);
    }
    public int ReplaceAll(FindOptions o, bool inSel, bool wrap = true, bool back = false) => ReplaceAllIn(Doc, o, inSel, wrap, back);
    public int ReplaceAllIn(DocBuffer d, FindOptions o, bool inSel = false, bool wrap = true, bool back = false)
    {
        if (d.ReadOnly || Compile(o) is not { } s) return -1; bool cur = d == Active.Current; var t = cur ? Active.Text().Text : With(d, e => e.GetText()); int a = 0, b = t.Length; if (cur && inSel) (a, b) = Range(true); else if (cur && !wrap) { if (back) b = Active.CharOf(Ed.SelEnd); else a = Active.CharOf(Ed.SelStart); }
        var hits = s.All(t, a, b).ToList(); if (hits.Count == 0) return 0; var map = new TextOps.ByteMapper(t, false); var edits = hits.Select(h => { long x = map.ToByte(h.Hit.Start); return (x, y: (long)map.ToByte(h.Hit.End), r: s.ReplacementFor(t, h)); }).ToList();
        With(d, e =>
        {
            long sa = e.SelStart, sb = e.SelEnd, first = e.Send(SCI_GETFIRSTVISIBLELINE), grow = 0; using (e.Group())
            {
                if (edits.Count < 20000) for (int i = edits.Count - 1; i >= 0; i--) { e.ReplaceRange(edits[i].x, edits[i].y, edits[i].r); grow += Encoding.UTF8.GetByteCount(edits[i].r) - (edits[i].y - edits[i].x); }
                else { var sbd = new StringBuilder(); int last = hits[0].Hit.Start; for (int i = 0; i < hits.Count; i++) { sbd.Append(t, last, hits[i].Hit.Start - last).Append(edits[i].r); last = hits[i].Hit.End; } var n = sbd.ToString(); e.ReplaceRange(edits[0].x, edits[^1].y, n); grow = Encoding.UTF8.GetByteCount(n) - (edits[^1].y - edits[0].x); }
            }
            if (inSel) e.Select(sa, sb + grow); e.Send(SCI_SETFIRSTVISIBLELINE, first);
        });
        return hits.Count;
    }
    public int Count(FindOptions o, bool inSel) { if (Compile(o) is not { } s) return -1; var (a, b) = Range(inSel); return s.All(Active.Text().Text, a, b).Count(); }
    public int MarkAll(FindOptions o, bool inSel, bool bookmark, bool purge)
    {
        if (Compile(o) is not { } s) return -1; var (a, b) = Range(inSel); if (purge) { Ed.ClearIndicator(Styler.IndFound); if (bookmark) Ed.Send(SCI_MARKERDELETEALL, Styler.MarkBookmark); } var t = Active.Text().Text; var m = new TextOps.ByteMapper(t, false); int n = 0;
        foreach (var h in s.All(t, a, b)) { long x = m.ToByte(h.Hit.Start), y = m.ToByte(h.Hit.End); if (y > x) Ed.FillIndicator(Styler.IndFound, x, y - x); if (bookmark) for (int l = Ed.LineOf(x), e = Ed.LineOf(y); l <= e; l++) if ((Ed.Send(SCI_MARKERGET, l) & 1 << Styler.MarkBookmark) == 0) Ed.Send(SCI_MARKERADD, l, Styler.MarkBookmark); n++; } return n;
    }
    public void ClearMarks() { Ed.ClearIndicator(Styler.IndFound); if (S.MarkBookmark) Ed.Send(SCI_MARKERDELETEALL, Styler.MarkBookmark); }
    public int FindAll(FindOptions o, IEnumerable<DocBuffer> docs, bool inSel)
    {
        if (Compile(o) is not { } s) return -1; var res = new List<FileHits>(); int n = 0; foreach (var d in docs) { n++; bool cur = d == Active.Current; var t = cur ? Active.Text().Text : With(d, e => e.GetText()); var (a, b) = cur && inSel ? Range(true) : (0, t.Length); if (FileSearch.InText(d.FullName, t, s, a, b, d) is { } h) res.Add(h); }
        Results.Add(o, res, n); Dock.Show(Results); return res.Sum(r => r.Count);
    }

    // ---- marks and jumps ------------------------------------------------------------------------------------
    void StyleToken(int ind, bool all)
    {
        long a = Ed.SelStart, b = Ed.SelEnd; bool sel = a != b; if (!sel) { a = Ed.Send(SCI_WORDSTARTPOSITION, a, 1); b = Ed.Send(SCI_WORDENDPOSITION, a, 1); } if (a == b) return; if (!all) { foreach (var (x, y) in sel ? Selections() : [(a, b)]) { bool on = Ed.Send(SCI_INDICATORVALUEAT, ind, x) != 0 && Ed.Send(SCI_INDICATOREND, ind, x) >= y; if (on) Ed.ClearIndicator(ind, x, y - x); else Ed.FillIndicator(ind, x, y - x); } return; }
        EditorView.MarkAll(Ed, ind, Ed.GetRange(a, b), (S.StyleTokenCase ? SCFIND_MATCHCASE : 0) | (S.StyleTokenWholeWord && !sel ? SCFIND_WHOLEWORD : 0), 0, Ed.Length);
    }
    List<(long a, long b)> IndicatorRanges(int ind) { var r = new List<(long, long)>(); long p = 0, n = Ed.Length; while (p < n) { long e = Ed.Send(SCI_INDICATOREND, ind, p); if (Ed.Send(SCI_INDICATORVALUEAT, ind, p) != 0) r.Add((p, e == 0 ? n : e)); if (e <= p) break; p = e; } return r; }
    void JumpIndicator(int ind, int dir) { var r = IndicatorRanges(ind); if (r.Count == 0) { Flash("Nothing has that style."); return; } var h = dir > 0 ? r.FirstOrDefault(x => x.a >= Ed.SelEnd, r[0]) : r.LastOrDefault(x => x.b <= Ed.SelStart, r[^1]); Ed.SelectAndShow(h.a, h.b); }
    void JumpChange(int dir)
    {
        const int M = 0xF << 21; long l = Ed.CurLine; bool On(long x) => x >= 0 && x < Ed.LineCount && (Ed.Send(SCI_MARKERGET, x) & M) != 0; while (On(l)) l += dir; long f = l < 0 ? -1 : dir > 0 ? Ed.Send(SCI_MARKERNEXT, l, M) : Ed.Send(SCI_MARKERPREVIOUS, l, M);
        if (f < 0) f = dir > 0 ? Ed.Send(SCI_MARKERNEXT, 0, M) : Ed.Send(SCI_MARKERPREVIOUS, Ed.LineCount, M); if (f < 0) { Flash("There are no changes."); return; } if (dir < 0) while (On(f - 1)) f--; GoLine((int)f);
    }
    (long at, long other)? Braces() { long p = Ed.Pos; foreach (long q in new[] { p - 1, p }) if (q >= 0 && q < Ed.Length && "()[]{}".Contains((char)Ed.CharAt(q))) { Ed.Send(SCI_COLOURISE, 0, Ed.Length); long m = Ed.Send(SCI_BRACEMATCH, q, 0); if (m >= 0) return (q, m); } return null; }
    async Task GoToAsync()
    {
        var pos = Ui_.Radio(null, ["Line", "Offset"], 0, _ => { }, 2); var box = new NumberBox { Minimum = 0, MinWidth = 260, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline }; var info = Ui_.Styled("", "Subtle"); bool ok = false;
        void Show() { bool line = pos.SelectedIndex == 0; box.Header = line ? "Go to line" : "Go to offset"; box.Maximum = line ? Ed.LineCount : Ed.Length; box.Value = line ? Ed.CurLine + 1 : Ed.Pos; info.Text = line ? $"Current line {Ed.CurLine + 1:N0} of {Ed.LineCount:N0}" : $"Current offset {Ed.Pos:N0} of {Ed.Length:N0}"; } pos.SelectionChanged += (_, _) => Show(); Show();
        ok = await DialogAsync("Go to", Ui_.Stack(10, pos, box, info), "Go", init: d => { d.Opened += (_, _) => box.Focus(FocusState.Programmatic); }) == ContentDialogResult.Primary; if (!ok || double.IsNaN(box.Value)) return;
        if (pos.SelectedIndex == 0) GoLine(Math.Clamp((int)box.Value - 1, 0, Ed.LineCount - 1)); else { long p = Math.Min((long)box.Value, Ed.Length); while (p > 0 && (Ed.CharAt(p) & 0xC0) == 0x80) p--; Ed.Send(SCI_ENSUREVISIBLE, Ed.LineOf(p)); Ed.GoTo(p); } Active.FocusEditor();
    }

    // ---- incremental search -----------------------------------------------------------------------------------
    TextBox? _inc; void CloseIncremental() { _bars.Children.Clear(); _inc = null; Ed.ClearIndicator(Styler.IndInc); Active.FocusEditor(); }
    void OpenIncremental()
    {
        if (_inc != null) { _inc.Focus(FocusState.Programmatic); _inc.SelectAll(); return; } var box = _inc = new TextBox { Width = 260, PlaceholderText = Ui_.L("Find") }; var status = Ui_.Styled("", "Subtle"); status.VerticalAlignment = VerticalAlignment.Center; bool mc = false, hl = true; if (Ed.HasSelection && Ed.LineOf(Ed.SelStart) == Ed.LineOf(Ed.SelEnd)) box.Text = Ed.Selected;
        void Go(bool back, bool step)
        {
            Ed.ClearIndicator(Styler.IndInc); if (box.Text == "") { status.Text = ""; return; } if (!step) Ed.Select(Ed.SelStart, Ed.SelStart); var o = new FindOptions { Find = box.Text, MatchCase = mc }; var r = Find(o, back, true); if (hl) EditorView.MarkAll(Ed, Styler.IndInc, box.Text, mc ? SCFIND_MATCHCASE : 0, 0, Ed.Length);
            status.Text = r == FindStatus.NotFound ? "Phrase not found" : r == FindStatus.Wrapped ? FindMessage : $"{Count(o, false):N0} matches";
        }
        box.TextChanged += (_, _) => Go(false, false); box.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Go(Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down), true); } };
        var bar = Ui_.Row(8, Ui_.Icon("\uE8BB", "Close incremental search", CloseIncremental, 10), box, Ui_.Icon("\uE70E", "Previous", () => Go(true, true)), Ui_.Icon("\uE70D", "Next", () => Go(false, true)), Ui_.Check("Highlight all", hl, v => { hl = v; Go(false, false); }), Ui_.Check("Match case", mc, v => { mc = v; Go(false, false); }), status); bar.Padding = new(8, 4, 8, 4); _bars.Children.Add(bar); box.Loaded += (_, _) => { box.Focus(FocusState.Programmatic); box.SelectAll(); };
    }
}
