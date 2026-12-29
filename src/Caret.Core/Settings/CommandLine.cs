namespace Caret.Core;

/// <summary>The command line switches Notepad++ documents.</summary>
public sealed class CommandLine
{
    public List<string> Files { get; } = []; public bool MultiInstance, NoPlugins, NoSession, NoTabBar, ReadOnly, FullReadOnly, FullReadOnlySavingForbidden, SystemTray, LoadingTime, AlwaysOnTop, OpenSession, Recursive, QuickPrint, FoldersAsWorkspace, Monitor, Help;
    public string? Language, Udl, UiLanguage, SettingsDir, TitleAdd, PluginMessage, GhostText, GhostFile, GhostUdl; public int GhostSpeed = 2; public long Line = -1, Column = -1, Position = -1; public int? X, Y;
    public static CommandLine Parse(IReadOnlyList<string> args, string cwd)
    {
        var c = new CommandLine();
        for (int i = 0; i < args.Count; i++)
        {
            var a = args[i]; if (a.Length < 2 || a[0] != '-') { File_(a); continue; }
            string? V(string p) => a.StartsWith(p, StringComparison.OrdinalIgnoreCase) ? a[p.Length..].Trim('"') : null; long N(int skip) => long.TryParse(a.AsSpan(skip), out long v) ? v : -1;
            switch (a)
            {
                case "--help": c.Help = true; break; case "-multiInst": c.MultiInstance = true; break; case "-noPlugin": c.NoPlugins = true; break; case "-nosession": c.NoSession = true; break; case "-notabbar": c.NoTabBar = true; break;
                case "-ro": c.ReadOnly = true; break; case "-fullReadOnly": c.FullReadOnly = true; break; case "-fullReadOnlySavingForbidden": c.FullReadOnlySavingForbidden = c.FullReadOnly = true; break; case "-systemtray": c.SystemTray = true; break; case "-loadingTime": c.LoadingTime = true; break; case "-alwaysOnTop": c.AlwaysOnTop = true; break;
                case "-openSession": c.OpenSession = true; break; case "-r": c.Recursive = true; break; case "-quickPrint": c.QuickPrint = true; break; case "-openFoldersAsWorkspace": c.FoldersAsWorkspace = true; break; case "-monitor": c.Monitor = true; break;
                case "-notepadStyleCmdline": for (i++; i < args.Count; i++) { if (args[i].Equals("/p", StringComparison.OrdinalIgnoreCase)) c.QuickPrint = true; else { File_(string.Join(' ', args.Skip(i))); break; } } return c;
                case "-z": i++; break;   // skips the next argument (image hijack support)
                default:
                    if (V("-udl=") is { } u) c.Udl = u; else if (V("-settingsDir=") is { } s) c.SettingsDir = s; else if (V("-titleAdd=") is { } t) c.TitleAdd = t; else if (V("-pluginMessage=") is { } pm) c.PluginMessage = pm; else if (V("-qSpeed") is { } q) c.GhostSpeed = int.TryParse(q, out int sp) ? Math.Clamp(sp, 1, 3) : 2;
                    else if (V("-qn=") is { } qn) c.GhostUdl = qn; else if (V("-qt=") is { } qt) c.GhostText = qt; else if (V("-qf=") is { } qf) c.GhostFile = qf;
                    else if (a[1] == 'l') c.Language = a[2..]; else if (a[1] == 'L') c.UiLanguage = a[2..]; else if (a[1] == 'n') c.Line = N(2); else if (a[1] == 'c') c.Column = N(2); else if (a[1] == 'p') c.Position = N(2); else if (a[1] == 'x') c.X = int.TryParse(a.AsSpan(2), out int x) ? x : null; else if (a[1] == 'y') c.Y = int.TryParse(a.AsSpan(2), out int y) ? y : null; else File_(a);
                    break;
            }
        }
        return c;
        void File_(string f) { f = f.Trim('"'); if (f.Length == 0) return; try { c.Files.Add(Path.GetFullPath(f, cwd)); } catch (ArgumentException) { c.Files.Add(f); } }
    }
    public const string HelpText = """
        Bracepad [--help] [-multiInst] [-noPlugin] [-lLanguage] [-udl="My UDL Name"] [-LlangCode] [-nLineNumber] [-cColumnNumber] [-pPosition] [-xLeftPos] [-yTopPos] [-monitor] [-nosession] [-notabbar] [-systemtray] [-ro] [-fullReadOnly] [-fullReadOnlySavingForbidden] [-loadingTime] [-alwaysOnTop] [-openSession] [-r] [-quickPrint] [-qn="Easter egg name" | -qt="a text to display" | -qf="file.txt"] [-qSpeed1|2|3] [-settingsDir="d:\your settings dir\"] [-openFoldersAsWorkspace] [-titleAdd="additional title bar text"] [filePath]

        --help : This help message
        -multiInst : Launch another Bracepad instance
        -noPlugin : Launch without loading any plugin
        -l : Open the file or ghost type with this language (for example -lpython)
        -udl="My UDL Name" : Open the file with a user defined language
        -L : Use this user interface language (for example -Lfr)
        -n, -c, -p : Go to the line, column or position
        -x, -y : Move the window to this position
        -monitor : Open the file with monitoring (tail -f) on
        -nosession : Launch without the previous session
        -notabbar : Launch without the tab bar
        -ro : Make the opened files read-only
        -fullReadOnly : Open every file read-only; toggling is still possible
        -fullReadOnlySavingForbidden : Open every file read-only and disable saving
        -systemtray : Launch minimized in the notification area
        -loadingTime : Show the start-up time
        -alwaysOnTop : Keep the window on top
        -openSession : Open a session file; filePath must be a session file
        -r : Open files in subfolders too; use with a wildcard in filePath
        -quickPrint : Print the given file, then quit
        -qt, -qf, -qSpeed : Ghost type a text or a file's content
        -settingsDir="d:\your settings dir\" : Use this settings folder
        -openFoldersAsWorkspace : Open the given folders as workspace
        -titleAdd="string" : Add text to the title bar
        filePath : File or folder name to open (absolute or relative)
        """;
}
