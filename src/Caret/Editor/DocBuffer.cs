using Caret.Core;
namespace Caret;

/// <summary>One open document. The text lives in a Scintilla document shared by every view that shows it.</summary>
public sealed class DocBuffer
{
    static int _next; public int Id { get; } = ++_next;
    public string Path = "";                 // empty while untitled
    public string UntitledName = "";
    public bool IsUntitled => Path.Length == 0;
    public string Name => IsUntitled ? UntitledName : System.IO.Path.GetFileName(Path);
    public string FullName => IsUntitled ? UntitledName : Path;
    public string? Directory => IsUntitled ? null : System.IO.Path.GetDirectoryName(Path);
    public nint Doc; public bool Prepared;    // Prepared: code page, history and lexer have been set on the document
    public DocEncoding Encoding = DocEncoding.Utf8; public bool EncodingChanged;
    public EolMode Eol; public LanguageInfo Lang = null!; public UdlDefinition? Udl; public UdlLexer? UdlLexer; public List<UdlLexer.State> UdlStates = [];
    bool _dirty; public bool Dirty { get => _dirty || EncodingChanged || ForceDirty; set => _dirty = value; } public bool ForceDirty;
    public bool UserReadOnly, FileReadOnly, Monitoring, Pinned, Renamed, Rtl, Large, Missing; public bool? Wrap; public int TabColor = -1;
    public DateTime DiskTime; public long DiskSize; public string? BackupPath; public long Version, BackupVersion = -1; public DateTime LastActive = DateTime.UtcNow;
    public readonly ViewState[] States = [new(), new()];
    public (long version, string text, bool ascii)? TextCache;
    public System.IO.FileSystemWatcher? Watcher;
    public string LangKey => Udl != null ? "udl:" + Udl.Name : Lang.Name;
    public bool ReadOnly => UserReadOnly || FileReadOnly || Monitoring;
}
public sealed class ViewState { public long FirstDocLine, XOffset, Anchor, Caret; public int Mode; public string? Serialized; public List<int> Folds = []; public bool Restore; }
