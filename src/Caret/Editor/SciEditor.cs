using System.Runtime.InteropServices;
using System.Text;
using Caret.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WinUIEditor;
using static Caret.Core.Sci;
namespace Caret;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct SciNotification
{
    public nint HwndFrom; public nuint IdFrom; public uint Code; public nint Position; public int Ch, Modifiers, ModificationType; public byte* Text; public nint Length, LinesAdded;
    public int Message; public nuint WParam; public nint LParam; public nint Line; public int FoldLevelNow, FoldLevelPrev, Margin, ListType, X, Y, Token; public nint AnnotationLinesAdded; public int Updated, ListCompletionMethod, CharacterSource;
}

/// <summary>Thin, allocation-light wrapper around the WinUI Scintilla control.</summary>
public sealed unsafe class SciEditor
{
    readonly delegate* unmanaged<nint, uint, nuint, nint, int*, nint> _fn; readonly nint _ptr;
    public CodeEditorControl Control { get; }
    public delegate void NotifyHandler(SciEditor sender, in SciNotification n);
    public event NotifyHandler? Notify;

    public SciEditor()
    {
        Control = new CodeEditorControl { UseLayoutRounding = true };
        _fn = (delegate* unmanaged<nint, uint, nuint, nint, int*, nint>)(nint)Control.SendMessage((ScintillaMessage)SCI_GETDIRECTSTATUSFUNCTION, 0, 0);
        _ptr = (nint)Control.SendMessage((ScintillaMessage)SCI_GETDIRECTPOINTER, 0, 0);
        Control.NotifyMessageReceived += (_, p) => { try { Notify?.Invoke(this, in *(SciNotification*)(nint)p); } catch (Exception e) { App.Report(e); } };
        Control.Loaded += (_, _) => Control.DispatcherQueue.TryEnqueue(KeepBars); Control.SizeChanged += (_, _) => KeepBars();
    }

    // ---- scroll bars ------------------------------------------------------------------------
    internal ScrollBar? VBar { get; private set; }
    /// <summary>A WinUI scroll bar remembers a position it was given while its range was too short, and returns to it when the range grows. The editor control doesn't notice, so put the bar back where the text is.</summary>
    void KeepBars()
    {
        if (VBar != null) return; ScrollBar? v = null, h = null; Walk(Control); if (v == null || h == null) return; VBar = v; Follow(v, SCI_GETFIRSTVISIBLELINE); Follow(h, SCI_GETXOFFSET);
        void Walk(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is ScrollBar b) { if (b.Name == "VerticalScrollBar") v = b; else if (b.Name == "HorizontalScrollBar") h = b; } else Walk(c); } }
    }
    void Follow(ScrollBar bar, int msg)
    {
        bool queued = false; void Check() { queued = false; long at = Send(msg); if ((long)bar.Value != at) bar.Value = at; }
        bar.ValueChanged += (_, _) => { if (!queued) queued = bar.DispatcherQueue.TryEnqueue(Check); };
    }

    // ---- messages ---------------------------------------------------------------------------
    public long Send(int msg, long w = 0, long l = 0) { int status; return _fn(_ptr, (uint)msg, (nuint)w, (nint)l, &status); }
    public long Send(int msg, long w, string s) { fixed (byte* p = Z(s)) return Send(msg, w, (long)p); }
    public long Send(int msg, string w, string l) { fixed (byte* a = Z(w), b = Z(l)) return Send(msg, (long)a, (long)b); }
    public long SendBytes(int msg, long w, ReadOnlySpan<byte> d) { fixed (byte* p = d) { byte z = 0; return Send(msg, w, (long)(p == null ? &z : p)); } }
    static byte[] Z(string s) { var b = new byte[Encoding.UTF8.GetByteCount(s) + 1]; Encoding.UTF8.GetBytes(s, b); return b; }

    // ---- text --------------------------------------------------------------------------------
    public long Length => Send(SCI_GETLENGTH);
    public int LineCount => (int)Send(SCI_GETLINECOUNT);
    /// <summary>Raw UTF-8 bytes; only valid until the next modification.</summary>
    public ReadOnlySpan<byte> Bytes => new((void*)Send(SCI_GETCHARACTERPOINTER), checked((int)Length));
    public ReadOnlySpan<byte> RangeBytes(long start, long end) => start >= end ? default : new((void*)Send(SCI_GETRANGEPOINTER, start, end - start), checked((int)(end - start)));
    public string GetText() => Encoding.UTF8.GetString(Bytes);
    public string GetRange(long start, long end) => Encoding.UTF8.GetString(RangeBytes(start, end));
    public void SetText(string s) { var b = Encoding.UTF8.GetBytes(s); Send(SCI_CLEARALL); SendBytes(SCI_ADDTEXT, b.Length, b); }
    public string LineText(int line) => GetRange(LineStart(line), LineEnd(line));
    public long LineStart(long line) => Send(SCI_POSITIONFROMLINE, line);
    public long LineEnd(long line) => Send(SCI_GETLINEENDPOSITION, line);
    public int LineOf(long pos) => (int)Send(SCI_LINEFROMPOSITION, pos);
    public byte CharAt(long pos) => (byte)Send(SCI_GETCHARAT, pos);
    public string Selected => GetRange(SelStart, SelEnd);
    public string SelectedAll { get { long n = Send(SCI_GETSELTEXT, 0, 0); if (n <= 0) return ""; var b = new byte[n + 1]; fixed (byte* p = b) Send(SCI_GETSELTEXT, 0, (long)p); return Encoding.UTF8.GetString(b, 0, (int)n); } }
    public void ReplaceSel(string s) => Send(SCI_REPLACESEL, 0, s);
    public void ReplaceRange(long start, long end, string s) { Send(SCI_SETTARGETRANGE, start, end); var b = Encoding.UTF8.GetBytes(s); SendBytes(SCI_REPLACETARGET, b.Length, b); }
    /// <summary>Replaces the smallest differing middle part, which keeps markers, history and caret stable.</summary>
    public void ReplaceRangeMinimal(long start, long end, string s)
    {
        var n = Encoding.UTF8.GetBytes(s); var o = RangeBytes(start, end); int a = 0, m = Math.Min(n.Length, o.Length); while (a < m && n[a] == o[a]) a++;
        while (a > 0 && a < n.Length && (n[a] & 0xC0) == 0x80) a--;
        int b = 0; while (b < m - a && n[^(b + 1)] == o[^(b + 1)]) b++;
        while (b > 0 && (n[^b] & 0xC0) == 0x80) b--;
        if (a == n.Length && a == o.Length) return;
        Send(SCI_SETTARGETRANGE, start + a, end - b); SendBytes(SCI_REPLACETARGET, n.Length - a - b, n.AsSpan(a, n.Length - a - b));
    }

    // ---- selection ---------------------------------------------------------------------------
    public long Pos { get => Send(SCI_GETCURRENTPOS); set => Send(SCI_SETCURRENTPOS, value); }
    public long Anchor { get => Send(SCI_GETANCHOR); set => Send(SCI_SETANCHOR, value); }
    public long SelStart => Send(SCI_GETSELECTIONSTART);
    public long SelEnd => Send(SCI_GETSELECTIONEND);
    public bool HasSelection => Send(SCI_GETSELECTIONEMPTY) == 0;
    public int SelCount => (int)Send(SCI_GETSELECTIONS);
    public bool IsRect => Send(SCI_SELECTIONISRECTANGLE) != 0;
    public int CurLine => LineOf(Pos);
    public void Select(long anchor, long caret) => Send(SCI_SETSEL, anchor, caret);
    public void GoTo(long pos) => Send(SCI_GOTOPOS, pos);
    public EolMode Eol { get => (EolMode)Send(SCI_GETEOLMODE); set => Send(SCI_SETEOLMODE, (int)value); }
    public string EolText => Encodings.EolString(Eol);
    public bool ReadOnly { get => Send(SCI_GETREADONLY) != 0; set => Send(SCI_SETREADONLY, value ? 1 : 0); }
    public void ShowRange(long start, long end)
    {
        for (int l = LineOf(start), e = LineOf(end); l <= e; l++) Send(SCI_ENSUREVISIBLEENFORCEPOLICY, l);
        Send(SCI_SCROLLRANGE, end, start);
    }
    /// <summary>Selects and centres vertically when the target is off screen, like Notepad++'s find.</summary>
    public void SelectAndShow(long start, long end)
    {
        int line = LineOf(start); Send(SCI_ENSUREVISIBLE, line); Send(SCI_ENSUREVISIBLE, LineOf(end));
        long first = Send(SCI_GETFIRSTVISIBLELINE), on = Send(SCI_LINESONSCREEN), vis = Send(SCI_VISIBLEFROMDOCLINE, line);
        Select(start, end);
        if (vis < first || vis >= first + on) Send(SCI_SETFIRSTVISIBLELINE, Math.Max(0, vis - on / 2));
        Send(SCI_SCROLLRANGE, start, end); Send(SCI_CHOOSECARETX);
    }

    public Undo Group() => new(this);
    public readonly struct Undo : IDisposable { readonly SciEditor _e; public Undo(SciEditor e) { _e = e; e.Send(SCI_BEGINUNDOACTION); } public void Dispose() => _e.Send(SCI_ENDUNDOACTION); }

    // ---- styles ------------------------------------------------------------------------------
    /// <summary>0xRRGGBB → Scintilla's 0xBBGGRR.</summary>
    public static int Bgr(uint rgb) => (int)((rgb & 0xFF) << 16 | rgb & 0xFF00 | rgb >> 16 & 0xFF);
    public static int Abgr(uint rgb, byte a = 255) => Bgr(rgb) | a << 24;
    public void Element(int element, uint rgb, byte a = 255) => Send(SCI_SETELEMENTCOLOUR, element, (uint)Abgr(rgb, a));
    public void Indicator(int id, int style, uint rgb, int alpha = 100, int outline = 100, bool under = true) { Send(SCI_INDICSETSTYLE, id, style); Send(SCI_INDICSETFORE, id, Bgr(rgb)); Send(SCI_INDICSETALPHA, id, alpha); Send(SCI_INDICSETOUTLINEALPHA, id, outline); Send(SCI_INDICSETUNDER, id, under ? 1 : 0); }
    public void FillIndicator(int id, long start, long len) { Send(SCI_SETINDICATORCURRENT, id); Send(SCI_INDICATORFILLRANGE, start, len); }
    public void ClearIndicator(int id, long start = 0, long len = -1) { Send(SCI_SETINDICATORCURRENT, id); Send(SCI_INDICATORCLEARRANGE, start, len < 0 ? Length : len); }

    // ---- documents ---------------------------------------------------------------------------
    public nint DocPointer { get => (nint)Send(SCI_GETDOCPOINTER); set => Send(SCI_SETDOCPOINTER, 0, value); }
    public nint CreateEmptyDocument() => (nint)Send(SCI_CREATEDOCUMENT, 0, 0);
    /// <summary>Builds a document without touching what the view shows. The caller owns one reference.</summary>
    public nint CreateDocument(ReadOnlySpan<byte> utf8, bool plain)
    {
        int opt = (plain ? SC_DOCUMENTOPTION_STYLES_NONE : 0) | (utf8.Length > 0x40000000 ? SC_DOCUMENTOPTION_TEXT_LARGE : 0);
        nint loader = (nint)Send(SCI_CREATELOADER, utf8.Length + 1024L, opt); if (loader == 0) throw new OutOfMemoryException("The document is too large to open.");
        var vt = *(nint**)loader;   // ILoader: Release, AddData, ConvertToDocument
        if (utf8.Length > 0) fixed (byte* p = utf8) if (((delegate* unmanaged<nint, byte*, nint, int>)vt[1])(loader, p, utf8.Length) != 0) { ((delegate* unmanaged<nint, int>)vt[0])(loader); throw new OutOfMemoryException("The document is too large to open."); }
        return ((delegate* unmanaged<nint, nint>)vt[2])(loader);
    }
    public void ReleaseDocument(nint doc) => Send(SCI_RELEASEDOCUMENT, 0, doc);

    [DllImport("Lexilla.dll", CharSet = CharSet.Ansi, BestFitMapping = false)] static extern nint CreateLexer(string name);
    /// <summary>Attaches a Lexilla lexer to the current document. Returns false when the lexer is unknown.</summary>
    public bool SetLexer(string name) { nint l = CreateLexer(name); Send(SCI_SETILEXER, 0, l); return l != 0; }
}
