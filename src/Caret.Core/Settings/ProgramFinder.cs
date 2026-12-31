namespace Caret.Core;

/// <summary>
/// Finds programs the way a command prompt does, but never in the current folder: Bracepad often starts in the folder of a
/// document, and a program lying there must not stand in for one of Windows.
/// </summary>
public sealed class ProgramFinder(IEnumerable<string> folders, Func<string, string?>? registered = null)
{
    /// <summary>What Windows adds to a name by itself.</summary>
    static readonly string[] Endings = [".com", ".exe", ".bat", ".cmd", ".pif", ".lnk"];
    readonly string[] _folders = [.. folders.Select(f => f.Trim().Trim('"')).Where(Path.IsPathFullyQualified)];

    /// <summary>The full path, or the text itself when it is a web address or the like. Null when nothing is found.</summary>
    /// <param name="from">The folder that paths such as .\build.cmd start from.</param>
    public string? Find(string program, string? from = null)
    {
        if (program == "") return null; int colon = program.IndexOf(':'); if (colon > 1 && program[..colon].All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '-' or '.')) return program;
        if (Path.IsPathFullyQualified(program)) return At(program);
        if (program.IndexOfAny(['\\', '/']) >= 0) return from == null ? null : At(Path.GetFullPath(Path.Combine(from, program)));
        if (colon >= 0) return null;
        if (_folders.Select(f => Program(Path.Combine(f, program))).FirstOrDefault(p => p != null) is { } found) return found;
        return registered?.Invoke(Path.HasExtension(program) ? program : program + ".exe") is { } r && Path.IsPathFullyQualified(r) && File.Exists(r) ? r : null;
    }
    static string? At(string path) => File.Exists(path) || Directory.Exists(path) ? path : Program(path);
    static string? Program(string path) => Path.HasExtension(path) && File.Exists(path) ? path : Endings.Select(e => path + e).FirstOrDefault(File.Exists);

    /// <summary>
    /// A program that Windows may start in place of this file, because its name is the file's with an ending added
    /// (notes.txt.cmd beside notes.txt), or null.
    /// </summary>
    public static string? Impostor(string path) => Endings.Select(e => Path.TrimEndingDirectorySeparator(path) + e).FirstOrDefault(File.Exists);
}
