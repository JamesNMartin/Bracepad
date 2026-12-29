using System.Diagnostics;
namespace Caret;

/// <summary>The places where Bracepad acts on something other than itself. The UI tests replace them, so running every command opens no browser and leaves the user's clipboard alone.</summary>
static class Outside
{
    /// <summary>Receives a line per action instead of performing it.</summary>
    internal static Action<string>? Log = null;
    /// <summary>Answers file dialogs: kind ("open", "save", "folder") and wanted extensions in, paths out.</summary>
    internal static Func<string, string[], string[]>? Pick = null;
    /// <summary>Stands in for the Windows clipboard.</summary>
    internal static Dictionary<uint, byte[]>? Clipboard = null;
    public static Process? Start(ProcessStartInfo i) { if (Log == null) return Process.Start(i); Log($"start {i.FileName} {i.Arguments}{string.Join(' ', i.ArgumentList)}"); return null; }
}
