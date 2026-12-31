using System.Text;
using System.Text.RegularExpressions;
namespace Caret.Core;

/// <summary>
/// A command from the Run window, such as "C:\Tools\x.exe" -f "$(FULL_CURRENT_PATH)", with its variables filled in. The program
/// and its arguments are told apart before that, and what a variable holds stays one piece, so text from a document
/// or a file name can't become a program or further arguments.
/// </summary>
public sealed partial record RunLine(string Program, string Arguments)
{
    [GeneratedRegex(@"\G\$\((\w+)\)")] private static partial Regex Variable();
    [GeneratedRegex(@"\$\((\w+)\)")] private static partial Regex Variables();
    [GeneratedRegex(@"(^|\s)-f(i|il|ile)?\s", RegexOptions.IgnoreCase)] private static partial Regex ScriptFile();

    /// <param name="value">What a variable holds, or null when there is none of that name.</param>
    /// <param name="find">Gives the full path of a program, or null when there is none.</param>
    /// <exception cref="FormatException">The command can't be run; the message says why.</exception>
    public static RunLine Parse(string command, Func<string, string?> value, Func<string, string?> find)
    {
        var s = Environment.ExpandEnvironmentVariables(command).Trim(); if (s == "") throw new FormatException("Enter a command.");
        string Fill(string t) => Variables().Replace(t, m => value(m.Groups[1].Value) ?? m.Value);
        string program, rest = "";
        if (s[0] == '"') { int q = s.IndexOf('"', 1); if (q < 0) q = s.Length; program = Fill(s[1..q]); if (q + 1 < s.Length) rest = s[(q + 1)..].Trim(); }
        else if (Path.IsPathFullyQualified(Fill(s)) && (File.Exists(Fill(s)) || Directory.Exists(Fill(s)))) program = Fill(s);
        else { int space = s.IndexOf(' '); program = Fill(space < 0 ? s : s[..space]); if (space >= 0) rest = s[(space + 1)..].Trim(); }
        var full = find(program) ?? throw new FormatException($"\"{program}\" was not found. To run a program from the folder of the document, begin with .\\ or give its full path.");
        return new(full, Insert(rest, value, Reserved(full, rest)));
    }

    /// <summary>Characters that the command interpreters act on, even inside quotation marks. Nothing makes them safe there.</summary>
    static string Reserved(string program, string rest) => Path.GetFileName(program.Replace('\\', '/')).ToLowerInvariant() switch
    {
        "cmd.exe" => "\"&|<>^%!\r\n\0", var n when n.EndsWith(".bat") || n.EndsWith(".cmd") => "\"&|<>^%!\r\n\0",
        "powershell.exe" or "pwsh.exe" when !ScriptFile().IsMatch(rest) => "\"'`$;&|<>(){}@#,\r\n\0\u2018\u2019\u201A\u201B\u201C\u201D\u201E", _ => "\0",
    };

    static string Insert(string args, Func<string, string?> value, string reserved)
    {
        var sb = new StringBuilder(); bool quoted = false; int closed = -1;   // where a quotation mark was added last
        for (int i = 0; i < args.Length;)
        {
            if (Variable().Match(args, i) is not { Success: true } m || value(m.Groups[1].Value) is not { } v)
            {
                if (args[i] == '"' && Slashes(sb) % 2 == 0) quoted = !quoted; sb.Append(args[i++]); continue;
            }
            i += m.Length; if (v.IndexOfAny([.. reserved]) is >= 0 and var bad) throw new FormatException($"The command was not run, because $({m.Groups[1].Value}) holds {(v[bad] < ' ' ? "a line break or control character" : $"the character {v[bad]}")}, which the program would act on.");
            bool wrap = !quoted && v.Any(c => char.IsWhiteSpace(c) || c == '"');
            if (wrap) { if (closed == sb.Length) sb.Length--; else { sb.Append('\\', Slashes(sb)); sb.Append('"'); } }
            foreach (char c in v) { if (c == '"') sb.Append('\\', Slashes(sb) + 1); sb.Append(c); }
            // Backslashes right before a quotation mark would take away its meaning.
            if (wrap || quoted && i < args.Length && args[i] == '"') sb.Append('\\', Slashes(sb)); if (wrap) { sb.Append('"'); closed = sb.Length; }
        }
        return sb.ToString();
    }
    static int Slashes(StringBuilder sb) { int n = 0; while (n < sb.Length && sb[sb.Length - 1 - n] == '\\') n++; return n; }
}
