using System.Runtime.InteropServices;
namespace Caret;

static partial class Native
{
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(nint token, int kind, out int value, int size, out int needed);
    /// <summary>
    /// Whether the user agreed to run Bracepad as administrator while their other programs run without those rights. Where
    /// Windows doesn't tell the two apart, other programs have the same rights anyway and there is nothing to protect.
    /// </summary>
    public static bool IsElevated() { using var me = System.Security.Principal.WindowsIdentity.GetCurrent(); return GetTokenInformation(me.Token, 18, out int type, 4, out _) && type == 2; }   // TokenElevationType, TokenElevationTypeFull
    [DllImport("user32.dll")] public static extern nint SetWindowLongPtrW(nint h, int i, nint v);
    [DllImport("user32.dll")] public static extern nint GetWindowLongPtrW(nint h, int i);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int c);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] public static extern bool EnableWindow(nint h, bool e);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern bool MessageBeep(uint t);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(nint h, uint k, byte a, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterClipboardFormatW(string n);
    [DllImport("user32.dll")] public static extern bool OpenClipboard(nint h);
    [DllImport("user32.dll")] public static extern bool CloseClipboard();
    [DllImport("user32.dll")] public static extern bool EmptyClipboard();
    [DllImport("user32.dll")] public static extern nint GetClipboardData(uint f);
    [DllImport("user32.dll")] public static extern nint SetClipboardData(uint f, nint h);
    [DllImport("user32.dll")] public static extern bool IsClipboardFormatAvailable(uint f);
    [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(nint h);
    [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(nint h);
    [DllImport("user32.dll")] public static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenuW(nint m, uint f, nuint id, string? t);
    [DllImport("user32.dll")] public static extern int TrackPopupMenu(nint m, uint f, int x, int y, int r, nint h, nint rc);
    [DllImport("user32.dll")] public static extern bool DestroyMenu(nint m);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("kernel32.dll")] public static extern nint GlobalAlloc(uint f, nuint n);
    [DllImport("kernel32.dll")] public static extern nint GlobalLock(nint h);
    [DllImport("kernel32.dll")] public static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32.dll")] public static extern nuint GlobalSize(nint h);
    [DllImport("kernel32.dll")] public static extern nint GlobalFree(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandleW(string? n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIconW(uint m, ref NOTIFYICONDATA d);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref SHFILEOPSTRUCT op);
    [DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, nint a, nint b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint LoadImageW(nint inst, string n, uint t, int x, int y, uint f);
    public delegate nint SubclassProc(nint h, uint m, nint w, nint l, nuint id, nuint data);
    [DllImport("comctl32.dll")] public static extern bool SetWindowSubclass(nint h, SubclassProc p, nuint id, nuint data);
    [DllImport("comctl32.dll")] public static extern nint DefSubclassProc(nint h, uint m, nint w, nint l);
    public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA { public int cbSize; public nint hWnd; public uint uID, uFlags, uCallbackMessage; public nint hIcon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip; public uint dwState, dwStateMask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo; public uint uVersion; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle; public uint dwInfoFlags; public Guid guidItem; public nint hBalloonIcon; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT { public nint hwnd; public uint wFunc; public string pFrom; public string? pTo; public ushort fFlags; public bool fAnyOperationsAborted; public nint hNameMappings; public string? lpszProgressTitle; }
    /// <summary>Moves a file to the recycle bin (never deletes permanently without the shell asking).</summary>
    public static bool Recycle(nint hwnd, string path) { if (Outside.Log != null) { Outside.Log("recycle " + path); File.Delete(path); return true; } var op = new SHFILEOPSTRUCT { hwnd = hwnd, wFunc = 3, pFrom = path + "\0", fFlags = 0x40 | 0x10 | 0x4000 }; return SHFileOperationW(ref op) == 0 && !op.fAnyOperationsAborted; }

    static readonly uint Column = RegisterClipboardFormatW("MSDEVColumnSelect"), Line = RegisterClipboardFormatW("MSDEVLineSelect"), LineVs = RegisterClipboardFormatW("VisualStudioEditorOperationsLineCutCopyClipboardTag"), Borland = RegisterClipboardFormatW("Borland IDE Block Type");
    public static readonly uint Html = RegisterClipboardFormatW("HTML Format"), Rtf = RegisterClipboardFormatW("Rich Text Format"), Binary = RegisterClipboardFormatW("Notepad++ Binary Text Length"), RawText = RegisterClipboardFormatW("Notepad++ Binary Text");
    public enum Shape { Stream, Rectangular, Line }

    static bool Has(uint f) => Outside.Clipboard?.ContainsKey(f) ?? IsClipboardFormatAvailable(f);
    static void Close() { if (Outside.Clipboard == null) CloseClipboard(); }
    static bool Open(nint h) { if (Outside.Clipboard != null) return true; for (int i = 0; i < 10; i++) { if (OpenClipboard(h)) return true; Thread.Sleep(10); } return false; }
    static unsafe void Put(uint fmt, ReadOnlySpan<byte> d)
    {
        if (Outside.Clipboard is { } o) { o[fmt] = d.ToArray(); return; }
        nint h = GlobalAlloc(0x42, (nuint)Math.Max(1, d.Length)); if (h == 0) return;
        d.CopyTo(new Span<byte>((void*)GlobalLock(h), d.Length)); GlobalUnlock(h); if (SetClipboardData(fmt, h) == 0) GlobalFree(h);
    }
    public static bool SetClipboard(nint hwnd, string text, Shape shape = Shape.Stream, params (uint fmt, byte[] data)[] extra)
    {
        if (!Open(hwnd)) return false;
        try
        {
            if (Outside.Clipboard is { } o) o.Clear(); else EmptyClipboard(); Put(13, MemoryMarshal.AsBytes((text + "\0").AsSpan()));
            if (shape == Shape.Rectangular) { Put(Column, [0]); Put(Borland, [2]); } else if (shape == Shape.Line) { Put(Line, [0]); Put(LineVs, [0]); }
            foreach (var (f, d) in extra) Put(f, d);
            return true;
        }
        finally { Close(); }
    }
    static unsafe byte[]? Get(uint fmt)
    {
        if (Outside.Clipboard is { } o) return o.GetValueOrDefault(fmt);
        nint h = GetClipboardData(fmt); if (h == 0) return null; void* p = (void*)GlobalLock(h); if (p == null) return null;
        try { return new Span<byte>(p, (int)GlobalSize(h)).ToArray(); } finally { GlobalUnlock(h); }
    }
    public static (string text, Shape shape)? GetClipboardText(nint hwnd)
    {
        if (!Has(13) || !Open(hwnd)) return null;
        try
        {
            if (Get(13) is not { } b) return null; var s = MemoryMarshal.Cast<byte, char>(b); int z = s.IndexOf('\0'); if (z >= 0) s = s[..z];
            var shape = Has(Column) || Get(Borland) is [2, ..] ? Shape.Rectangular : Has(Line) || Has(LineVs) ? Shape.Line : Shape.Stream;
            return (new(s), shape);
        }
        finally { Close(); }
    }
    public static byte[]? GetClipboardBytes(nint hwnd, uint fmt) { if (!Has(fmt) || !Open(hwnd)) return null; try { return Get(fmt); } finally { Close(); } }
}
