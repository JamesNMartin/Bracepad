using System.Text;
using Caret.Core;
using static Caret.Core.Sci;
namespace Caret;

public sealed partial class EditorView
{
    ApiDatabase? _api; string _apiFor = "?"; ApiEntry? _tip; int _overload; long _tipOpen;
    ApiDatabase? Api { get { var k = Current!.Udl?.Name ?? Current.Lang.Name; if (_apiFor != k) { _apiFor = k; try { _api = ApiDatabase.Load([AppPaths.Apis, System.IO.Path.Combine(AppPaths.Data, "autoCompletion")], k); } catch (System.Xml.XmlException e) { _api = null; App.Log(e.Message); } } return _api; } }
    static bool WordCh(int c) => c is >= '0' and <= '9' or >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '_' or >= 0x80;
    (long start, string prefix) Prefix() { long p = Ed.Pos, s = Ed.Send(SCI_WORDSTARTPOSITION, p, 1); return (s, Ed.GetRange(s, p)); }
    bool Allowed => Current is { } d && !(d.Large && S.LargeFileRestriction && !S.LargeFileAllowAutoC);

    /// <summary>mode: 0 functions, 1 words, 2 both (keywords plus words, no built-ins from the API file twice).</summary>
    public void ShowCompletion(int mode, bool auto = false)
    {
        var (start, pre) = Prefix(); if (pre.Length == 0 && (auto || mode == 1)) return; var set = new SortedSet<string>(Cmp.I);
        if (mode is 0 or 2) { if (Api is { } db) foreach (var e in db.Entries) Add(e.Name); foreach (var w in Current!.Lang.Keywords.Where(k => k.Key.StartsWith("instre") || k.Key == "type1").SelectMany(k => k.Value.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries))) if (mode == 2 || Api == null) Add(w); }
        if (mode is 1 or 2)
        {
            var (t, _) = Text(); int self = CharOf(start); if (t.Length > 20_000_000) t = t[..20_000_000];
            for (int i = 0; i < t.Length;) { if (!char.IsLetterOrDigit(t[i]) && t[i] != '_') { i++; continue; } int s = i; while (i < t.Length && (char.IsLetterOrDigit(t[i]) || t[i] == '_')) i++; if (s != self && i - s > pre.Length && i - s < 200 && string.Compare(t, s, pre, 0, pre.Length, StringComparison.OrdinalIgnoreCase) == 0) set.Add(t[s..i]); if (set.Count > 5000) break; }
        }
        void Add(string w) { if (w.Length >= pre.Length && w.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) set.Add(w); }
        if (auto && S.AutoCompleteIgnoreNumbers && pre.All(char.IsDigit)) return; if (set.Count == 0 || auto && set.Count == 1 && set.First() == pre) { if (Ed.Send(SCI_AUTOCACTIVE) != 0) Ed.Send(SCI_AUTOCCANCEL); return; }
        if (!auto && set.Count == 1) { Ed.Send(SCI_SETSEL, start, Ed.Pos); Ed.ReplaceSel(set.First()); return; }
        Ed.Send(SCI_AUTOCSETIGNORECASE, 1); Ed.Send(SCI_AUTOCSHOW, Encoding.UTF8.GetByteCount(pre), string.Join('\n', set));
    }
    sealed class Cmp : IComparer<string> { public static readonly Cmp I = new(); public int Compare(string? a, string? b) { int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : string.CompareOrdinal(a, b); } }

    public void ShowPathCompletion()
    {
        long ls = Ed.LineStart(Ed.CurLine), p = Ed.Pos; var line = Ed.GetRange(ls, p); int s = -1; for (int i = line.Length - 2; i >= 0; i--) if (line[i + 1] is '\\' or '/' && line[i] == ':' && i > 0 && char.IsLetter(line[i - 1])) { s = i - 1; break; } else if (line[i] is '"' or '\'' or '<' or '>' or '|') break; if (s < 0 && line.IndexOf(@"\\", StringComparison.Ordinal) is >= 0 and var u) s = u; if (s < 0) return;
        var path = line[s..]; int cut = path.LastIndexOfAny(['\\', '/']) + 1; var dir = path[..cut]; var leaf = path[cut..];
        try { var items = new DirectoryInfo(dir).EnumerateFileSystemInfos(leaf + "*").Take(2000).OrderBy(x => x is not DirectoryInfo).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => x.Name + (x is DirectoryInfo ? "\\" : "")).ToList(); if (items.Count == 0) return; Ed.Send(SCI_AUTOCSETORDER, SC_ORDER_CUSTOM); Ed.Send(SCI_AUTOCSHOW, Encoding.UTF8.GetByteCount(leaf), string.Join('\n', items)); Ed.Send(SCI_AUTOCSETORDER, SC_ORDER_PERFORMSORT); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Main.Flash(e.Message); }
    }
    void AutoCSelected(in SciNotification n)
    {
        if (n.ListCompletionMethod == SC_AC_TAB && !S.AutoCompleteTab) { Ed.Send(SCI_AUTOCCANCEL); Ed.Send(SCI_TAB); } else if (n.ListCompletionMethod == SC_AC_NEWLINE && !S.AutoCompleteEnter) { Ed.Send(SCI_AUTOCCANCEL); Ed.Send(SCI_NEWLINE); }
    }

    // ---- parameter hints -------------------------------------------------------------------------
    public void ShowCallTip()
    {
        if (Api is not { } db) return; long p = Ed.Pos; int depth = 0; long lim = Math.Max(0, p - 4000);
        for (long i = p - 1; i >= lim; i--)
        {
            char c = (char)Ed.CharAt(i); if (c == db.Stop) depth++; else if (c == db.Terminal && depth == 0) break; else if (c == db.Start && depth-- == 0)
            {
                long e = i; while (e > 0 && Ed.CharAt(e - 1) is 32 or 9) e--; long s = Ed.Send(SCI_WORDSTARTPOSITION, e, 1); var name = Ed.GetRange(s, e); if (db.Find(name) is not { IsFunction: true, Overloads.Count: > 0 } f) break;
                if (f != _tip) _overload = 0; _tip = f; _tipOpen = i; RenderTip(); return;
            }
        }
        Ed.Send(SCI_CALLTIPCANCEL); _tip = null;
    }
    void RenderTip()
    {
        var db = Api!; var o = _tip!.Overloads[_overload]; int arg = 0, depth = 0; char q = '\0';
        for (long i = _tipOpen + 1; i < Ed.Pos; i++) { char c = (char)Ed.CharAt(i); if (q != 0) { if (c == q) q = '\0'; } else if (c is '"' or '\'') q = c; else if (c is '(' or '[' or '{') depth++; else if (c is ')' or ']' or '}') { if (depth-- == 0) { Ed.Send(SCI_CALLTIPCANCEL); _tip = null; return; } } else if (c == db.Separator && depth == 0) arg++; }
        var sb = new StringBuilder(); if (_tip.Overloads.Count > 1) sb.Append($"\u0001{_overload + 1} of {_tip.Overloads.Count}\u0002"); if (o.RetVal != "") sb.Append(o.RetVal).Append(' '); sb.Append(_tip.Name).Append(' ').Append(db.Start); int hs = -1, he = -1;
        for (int i = 0; i < o.Params.Length; i++) { if (i > 0) sb.Append(db.Separator).Append(' '); if (i == arg) hs = Encoding.UTF8.GetByteCount(sb.ToString()); sb.Append(o.Params[i]); if (i == arg) he = Encoding.UTF8.GetByteCount(sb.ToString()); }
        sb.Append(db.Stop); if (o.Description != "") sb.Append('\n').Append(o.Description.Replace("\r", "")); Ed.Send(SCI_CALLTIPSHOW, Ed.Send(SCI_WORDSTARTPOSITION, _tipOpen, 1), sb.ToString()); if (hs >= 0) Ed.Send(SCI_CALLTIPSETHLT, hs, he);
    }
    /// <summary>Which overload the parameter hint shows, for the tests.</summary>
    internal string HintText => _tip == null ? "" : $"{_tip.Name} {_overload + 1} of {_tip.Overloads.Count}";
    public void CallTipStep(int d) { if (_tip == null || Ed.Send(SCI_CALLTIPACTIVE) == 0) return; _overload = (_overload + d + _tip.Overloads.Count) % _tip.Overloads.Count; RenderTip(); }
    long _tipPos = -1;
    void CallTipFollow() { if (_tip == null || Ed.Send(SCI_CALLTIPACTIVE) == 0) return; long p = Ed.Pos; if (p == _tipPos) return; _tipPos = p; if (p <= _tipOpen || Ed.LineOf(p) > Ed.LineOf(_tipOpen) + 20) { Ed.Send(SCI_CALLTIPCANCEL); _tip = null; } else RenderTip(); }

    // ---- typing ------------------------------------------------------------------------------------
    void CharAdded(DocBuffer d, int ch)
    {
        if (S.AutoIndent != 0) Main.WithoutRecording(() => Indent(d, ch)); else if (ch is '\n' or '\r' && Ed.SelCount == 1) { int l = Ed.CurLine; if (ch == (Ed.Eol == EolMode.Cr ? '\r' : '\n') && Ed.LineEnd(l) >= Ed.LineStart(l)) { Ed.Send(SCI_SETLINEINDENTATION, l, 0); Ed.GoTo(Ed.LineStart(l)); } }
        if (Main.IsPlayingMacro || Ed.SelCount > 1 || !Allowed) return; Pairs(d, ch); if (S.ParameterHints && Api is { } db && (ch == db.Start || ch == db.Separator || ch == db.Stop)) ShowCallTip();
        if (S.AutoComplete && WordCh(ch) && Ed.Send(SCI_AUTOCACTIVE) == 0 && Prefix().prefix.Length >= Math.Max(1, S.AutoCompleteFrom)) ShowCompletion(S.AutoCompleteMode, true); else if (S.AutoComplete && S.AutoCompleteBrief && Ed.Send(SCI_AUTOCACTIVE) != 0 && WordCh(ch)) ShowCompletion(S.AutoCompleteMode, true);
    }
    void SetIndent(int line, int indent) { Ed.Send(SCI_SETLINEINDENTATION, line, indent); Ed.GoTo(Ed.Send(SCI_GETLINEINDENTPOSITION, line)); }
    void Indent(DocBuffer d, int ch)
    {
        if (Ed.SelCount > 1 || Ed.HasSelection) return; int line = Ed.CurLine, tab = Styler.Indent(d).width; bool nl = ch == (Ed.Eol == EolMode.Cr ? '\r' : '\n'); bool c = S.AutoIndent == 1 && d.Udl == null && d.Lang.Lexer is "cpp" or "hypertext" or "phpscript" or "perl" or "rust" or "powershell" or "json" or "css" or "d" && S.AutoIndent == 1, py = S.AutoIndent == 1 && d.Lang.Lexer is "python" or "gdscript" && S.AutoIndent == 1;
        if (nl)
        {
            if (line == 0) return; int prev = line - 1; while (prev > 0 && Ed.LineEnd(prev) == Ed.LineStart(prev)) prev--; int ind = (int)Ed.Send(SCI_GETLINEINDENTATION, prev); var t = Ed.LineText(prev).AsSpan().TrimEnd(); char last = t.Length > 0 ? t[^1] : '\0'; int target = ind;
            if (c && last is '{' or '[' or '(' && c) { target = ind + tab; long p = Ed.Pos; if (Ed.CharAt(p) is (byte)'}' or (byte)']' or (byte)')' && p < Ed.Length && prev == line - 1) { using (Ed.Group()) { Ed.Send(SCI_INSERTTEXT, p, Ed.EolText); Ed.Send(SCI_SETLINEINDENTATION, line + 1, ind); SetIndent(line, target); } return; } }
            else if (py && last == ':') target = ind + tab;
            else if (c && last == ';' && prev > 0 && Control(Ed.LineText(prev - 1)) && Ed.Send(SCI_GETLINEINDENTATION, prev - 1) < ind) target = (int)Ed.Send(SCI_GETLINEINDENTATION, prev - 1);   // body of a brace-less if/for/while ends here
            else if (c && Control(t.ToString())) target = ind + tab;
            SetIndent(line, target);
        }
        else if (c && ch is '}' or '{' && c)
        {
            long p = Ed.Pos; if (Ed.Send(SCI_GETLINEINDENTPOSITION, line) != p - 1) return; int target = -1;
            if (ch == '}') { long m = Ed.Send(SCI_BRACEMATCH, p - 1, 0); if (m >= 0) target = (int)Ed.Send(SCI_GETLINEINDENTATION, Ed.LineOf(m)); }
            else if (line > 0 && Control(Ed.LineText(line - 1))) target = (int)Ed.Send(SCI_GETLINEINDENTATION, line - 1);
            if (target >= 0) { SetIndent(line, target); Ed.GoTo(Ed.Pos + 1); }
        }
    }
    static bool Control(string l) => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\s*(\}\s*)?(else\b\s*$|else\s+if\s*\(.*\)\s*$|(if|for|foreach|while)\b\s*\(.*\)\s*$)");

    static readonly HashSet<string> NoClose = new(StringComparer.OrdinalIgnoreCase) { "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr" };
    void Pairs(DocBuffer d, int ch)
    {
        long p = Ed.Pos; if (p == 0) return; byte next = p < Ed.Length ? Ed.CharAt(p) : (byte)0, before = p > 1 ? Ed.CharAt(p - 2) : (byte)0;
        if (_pairPos == p - 1 && ch is ')' or ']' or '}' or '"' or '\'' && next == ch) { Ed.Send(SCI_DELETERANGE, p, 1); _pairPos = -1; return; } _pairPos = -1;
        foreach (var cp in S.CustomPairs) if (cp is [var a, var b] && a == ch) { Ed.Send(SCI_INSERTTEXT, p, b.ToString()); _pairPos = p; return; }
        char? close = ch switch { '(' when S.AutoParen => ')', '[' when S.AutoBracket => ']', '{' when S.AutoBrace => '}', '"' when S.AutoDoubleQuote && !WordCh(before) && before != '"' => '"', '\'' when S.AutoQuote && !WordCh(before) && before != '\'' => '\'', _ => null };
        if (close is { } c && (next is 0 or 9 or 10 or 13 or 32 or (byte)')' or (byte)']' or (byte)'}' or (byte)';' or (byte)',' or (byte)'<' or (byte)'>')) { Ed.Send(SCI_INSERTTEXT, p, c.ToString()); _pairPos = p; return; }
        if (ch == '>' && S.AutoCloseTag && d.Lang.Lexer is "hypertext" or "xml" or "phpscript" && S.AutoCloseTag && ch == '>')
        {
            var t = Ed.GetRange(Math.Max(0, p - 2000), p); int lt = t.LastIndexOf('<'); if (lt < 0 || t[^2] is '/' or '-' or '?' or '%' || lt + 1 >= t.Length || t[lt + 1] is '/' or '!' or '?' or '%') return; int e = lt + 1; while (e < t.Length && (char.IsLetterOrDigit(t[e]) || t[e] is '-' or ':' or '_' or '.')) e++; var name = t[(lt + 1)..e];
            if (name != "" && (d.Lang.Lexer == "xml" || !NoClose.Contains(name))) Ed.Send(SCI_INSERTTEXT, p, $"</{name}>");
        }
    }
}
