using Caret.Core;
using Microsoft.Win32;
namespace Caret;

/// <summary>Finds other programs by their full path, so that one in the folder of a document can't stand in for them.</summary>
static class Programs
{
    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows), System = Environment.GetFolderPath(Environment.SpecialFolder.System);

    /// <summary>Explorer, the command prompt or PowerShell, where Windows has them.</summary>
    public static string OfWindows(string name) => name switch { "explorer.exe" => Path.Combine(Windows, name), "powershell.exe" => Path.Combine(System, "WindowsPowerShell", "v1.0", name), _ => Path.Combine(System, name) };

    /// <inheritdoc cref="ProgramFinder.Find"/>
    public static string? Find(string program, string? from = null) => new ProgramFinder([System, Windows, .. (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')], Registered).Find(program, from);

    /// <summary>Where a program such as a browser says it is. Any program can write to the user's own list, so an administrator only gets the one of the computer.</summary>
    static string? Registered(string name)
    {
        if (name.Contains('\\')) return null;
        foreach (var root in MainWindow.Elevated ? new[] { Registry.LocalMachine } : [Registry.CurrentUser, Registry.LocalMachine])
            try { using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name); if (key?.GetValue(null) is string s && Environment.ExpandEnvironmentVariables(s).Trim().Trim('"') is { Length: > 0 } path) return path; }
            catch (Exception e) when (e is UnauthorizedAccessException or global::System.Security.SecurityException or IOException) { }
        return null;
    }
}
