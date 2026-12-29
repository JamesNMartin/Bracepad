using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
namespace Caret.Core;

public sealed record InstallOptions(string Folder, bool StartMenu = true, bool Desktop = false, bool ContextMenu = true);

/// <summary>
/// Installs Bracepad for the current user, which needs no administrator, and removes it again. Everything it adds is
/// recorded, so that removing takes out no more than that. Settings are kept elsewhere and stay.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class Installation
{
    public const string Program = Name + ".exe";
    /// <summary>Version 1.0.0 had this name. Installing replaces it.</summary>
    const string Name = "Bracepad", FormerName = "Caret", Manifest = "installed-files.txt", Classes = @"Software\Classes\";
    readonly string _name = Name;
    string Exe => _name + ".exe"; string UninstallKey => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _name;
    // The same places as FileAssociation in the app, which the user can change later under Preferences.
    string Document => _name + ".Document"; string MenuKey => Classes + @"*\shell\" + _name;
    public Installation() { }
    Installation(string name) => _name = name;
    Installation Former => new(FormerName) { User = User, StartMenuFolder = StartMenuFolder, DesktopFolder = DesktopFolder };
    /// <summary>These make a copy portable. They are never installed or removed.</summary>
    public const string PortableMark = "doLocalConf.xml", PortableFolder = "Settings";

    /// <summary>Stands in for HKEY_CURRENT_USER in the tests.</summary>
    public RegistryKey User { get; init; } = Registry.CurrentUser;
    public string StartMenuFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    public string DesktopFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
    static string FormerDefaultFolder => Path.Combine(Path.GetDirectoryName(DefaultFolder)!, FormerName);

    /// <summary>Whether the app is installed under its former name.</summary>
    public bool HasFormer => Former.Current != null;
    /// <summary>What to install when the user asks for nothing else: as before, also when that was under the former name.</summary>
    public InstallOptions Suggested => Current ?? (Former.Current is not { } f ? new(DefaultFolder) : Same(f.Folder, FormerDefaultFolder) ? f with { Folder = DefaultFolder } : f);

    /// <summary>The options of the installed version, or null when there is none.</summary>
    public InstallOptions? Current
    {
        get
        {
            using var key = User.OpenSubKey(UninstallKey); if (key?.GetValue("InstallLocation") is not string { Length: > 0 } folder) return null;
            folder = Path.TrimEndingDirectorySeparator(folder); return new(folder, key.GetValue("StartMenu") is 1, key.GetValue("Desktop") is 1, Opens(MenuKey + @"\command", Path.Combine(folder, Exe)));
        }
    }

    /// <summary>Whether this folder holds the installed version, and not a portable or a built copy.</summary>
    public bool IsAt(string folder) => Current is { } o && Same(o.Folder, folder);

    /// <summary>Copies the app and registers it. Installing over an earlier version updates it.</summary>
    public void Install(string source, InstallOptions options, string version, IProgress<double>? progress = null)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)); var target = CheckFolder(source, options.Folder);
        var files = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(source, f))
            .Where(f => f != Manifest && !f.Equals(PortableMark, StringComparison.OrdinalIgnoreCase) && !f.StartsWith(PortableFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!files.Contains(Program, StringComparer.OrdinalIgnoreCase)) throw new FileNotFoundException($"{Program} is missing from the setup files.");
        ThrowIfRunning(target); var earlier = Current; if (earlier != null) ThrowIfRunning(earlier.Folder);
        var former = Former; var replaced = former.Current; ThrowIfRunning(target, FormerName); if (replaced != null) ThrowIfRunning(replaced.Folder, FormerName);

        Directory.CreateDirectory(target); var old = ReadManifest(target);
        // Written first: an installation that breaks off can still be repaired or removed.
        File.WriteAllLines(Path.Combine(target, Manifest), files.Union(old, StringComparer.OrdinalIgnoreCase)); long size = 0;
        for (int i = 0; i < files.Count; i++)
        {
            var to = Path.Combine(target, files[i]); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(Path.Combine(source, files[i]), to, true);
            size += new FileInfo(to).Length; progress?.Report((i + 1.0) / files.Count);
        }
        DeleteFiles(target, [.. old.Except(files, StringComparer.OrdinalIgnoreCase)], manifest: false); File.WriteAllLines(Path.Combine(target, Manifest), files);

        if (earlier != null)
        {
            RemoveShortcuts(earlier); SetMenu(earlier.Folder, false);
            // An earlier version in another folder goes, or nothing would ever remove it.
            if (!Same(earlier.Folder, target)) { MoveFileTypes(earlier.Folder, target); DeleteFiles(earlier.Folder, ReadManifest(earlier.Folder)); }
        }
        if (replaced != null)
        {
            former.RemoveShortcuts(replaced); former.SetMenu(replaced.Folder, false); TakeFileTypes(former, replaced.Folder, target);
            if (!Same(replaced.Folder, target)) DeleteFiles(replaced.Folder, ReadManifest(replaced.Folder)); User.DeleteSubKeyTree(former.UninstallKey, false);
        }
        Register(options with { Folder = target }, version, size);
    }

    /// <summary>Removes the registration and the files. When this process is one of the files, a helper deletes them after it ends.</summary>
    public void Uninstall()
    {
        var options = Current ?? throw new IOException("Bracepad is not installed for this user."); ThrowIfRunning(options.Folder); var files = ReadManifest(options.Folder);
        RemoveShortcuts(options); SetMenu(options.Folder, false); RemoveFileTypes(options.Folder); User.DeleteSubKeyTree(UninstallKey, false);
        if (Path.GetDirectoryName(Environment.ProcessPath) is { } here && Same(here, options.Folder)) DeleteAfterExit(options.Folder, files); else DeleteFiles(options.Folder, files);
    }

    /// <summary>Stops when Bracepad runs from this folder, or from anywhere when there is none.</summary>
    public static void ThrowIfRunning(string? folder) => ThrowIfRunning(folder, Name);
    static void ThrowIfRunning(string? folder, string name)
    {
        foreach (var process in Process.GetProcessesByName(name))
            using (process)
            {
                try { if (process.Id == Environment.ProcessId || process.MainModule?.FileName is not { } file || folder != null && !Inside(folder, file)) continue; }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { continue; }   // of another user, or just ended
                throw new IOException($"{name} is running. Save your work, close {name}, then try again. If it is in the notification area, right-click its icon there and choose Exit.");
            }
    }
    static string CheckFolder(string source, string folder)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new IOException("Enter the full path of a folder.");
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (Path.GetPathRoot(target) is { } root && Same(root, target)) throw new IOException("Choose a folder, not a whole drive.");
        if (Same(source, target) || Inside(source, target) || Inside(target, source)) throw new IOException("Bracepad can't be installed into the folder it runs from.");
        // Files of the same name that belong to something else would be overwritten, and later removed.
        if (Directory.Exists(target) && !File.Exists(Path.Combine(target, Manifest)) && Directory.EnumerateFileSystemEntries(target).Any()) throw new IOException($"The folder {target} has other files in it. Choose an empty or a new one.");
        return target;
    }
    static bool Same(string a, string b) => Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);
    static bool Inside(string folder, string path) => path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    // ---- files ---------------------------------------------------------------------------------------

    /// <summary>The installed files. A damaged list must not lead to files elsewhere.</summary>
    static List<string> ReadManifest(string folder)
    {
        var list = Path.Combine(folder, Manifest);
        return !File.Exists(list) ? [] : [.. File.ReadAllLines(list).Where(f => f.Length > 0 && !Path.IsPathRooted(f) && Inside(folder, Path.GetFullPath(Path.Combine(folder, f))))];
    }
    /// <summary>The folders of the files, the deepest first.</summary>
    static List<string> FoldersOf(IEnumerable<string> files)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files) for (var f = Path.GetDirectoryName(file); !string.IsNullOrEmpty(f); f = Path.GetDirectoryName(f)) folders.Add(f);
        return [.. folders.OrderByDescending(f => f.Length), "."];
    }
    /// <summary>Deletes the listed files, and folders only when nothing else is in them.</summary>
    static void DeleteFiles(string folder, List<string> files, bool manifest = true)
    {
        foreach (var file in manifest ? files.Append(Manifest) : files) if (File.Exists(Path.Combine(folder, file))) File.Delete(Path.Combine(folder, file));
        foreach (var path in FoldersOf(files).Select(f => Path.GetFullPath(Path.Combine(folder, f)))) if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
    }
    /// <summary>A running program can't delete its own file, so PowerShell, which every Windows has, waits for its end.</summary>
    static void DeleteAfterExit(string folder, List<string> files)
    {
        const string script = """
            $ErrorActionPreference = 'SilentlyContinue'
            Wait-Process -Id $env:CARET_PROCESS -Timeout 120
            $files = @(Get-Content -LiteralPath $env:CARET_FILES -Encoding UTF8 | ForEach-Object { Join-Path $env:CARET_FOLDER $_ })
            for ($i = 0; $i -lt 30 -and $files.Count; $i++) {
              foreach ($f in $files) { Remove-Item -LiteralPath $f -Force }
              $files = @($files | Where-Object { Test-Path -LiteralPath $_ })
              if ($files.Count) { Start-Sleep -Milliseconds 500 }
            }
            foreach ($d in Get-Content -LiteralPath $env:CARET_FOLDERS -Encoding UTF8) { try { [IO.Directory]::Delete([IO.Path]::GetFullPath((Join-Path $env:CARET_FOLDER $d))) } catch { } }
            Remove-Item -LiteralPath $env:CARET_FILES, $env:CARET_FOLDERS -Force
            """;
        var (fileList, folderList) = (Path.GetTempFileName(), Path.GetTempFileName()); File.WriteAllLines(fileList, files.Append(Manifest), Encoding.UTF8); File.WriteAllLines(folderList, FoldersOf(files), Encoding.UTF8);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath(),
            Environment = { ["CARET_PROCESS"] = Environment.ProcessId.ToString(CultureInfo.InvariantCulture), ["CARET_FOLDER"] = folder, ["CARET_FILES"] = fileList, ["CARET_FOLDERS"] = folderList },
        };
        foreach (var a in (string[])["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script))]) start.ArgumentList.Add(a);
        Process.Start(start)?.Dispose();
    }

    // ---- what Windows knows of the app -----------------------------------------------------------------

    void Register(InstallOptions o, string version, long size)
    {
        var program = Path.Combine(o.Folder, Program);
        using (var key = User.CreateSubKey(UninstallKey))
        {
            foreach (var (name, value) in ((string, string)[])[("DisplayName", Name), ("DisplayVersion", version), ("DisplayIcon", program), ("InstallLocation", o.Folder), ("Publisher", "Bracepad contributors"),
                ("UninstallString", $"\"{program}\" --uninstall"), ("QuietUninstallString", $"\"{program}\" --uninstall --silent")]) key.SetValue(name, value);
            foreach (var (name, on) in ((string, bool)[])[("StartMenu", o.StartMenu), ("Desktop", o.Desktop), ("NoModify", true), ("NoRepair", true)]) key.SetValue(name, on ? 1 : 0);
            key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, size / 1024));
        }
        if (o.StartMenu) Shortcut(StartMenuFolder, program); if (o.Desktop) Shortcut(DesktopFolder, program); if (o.ContextMenu) SetMenu(o.Folder, true);
    }
    void RemoveShortcuts(InstallOptions o)
    {
        foreach (var folder in (string[])[o.StartMenu ? StartMenuFolder : "", o.Desktop ? DesktopFolder : ""]) if (folder != "" && File.Exists(Path.Combine(folder, _name + ".lnk"))) File.Delete(Path.Combine(folder, _name + ".lnk"));
    }
    static void Shortcut(string folder, string program)
    {
        Directory.CreateDirectory(folder); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!; var link = shell.CreateShortcut(Path.Combine(folder, Name + ".lnk"));
        link.TargetPath = program; link.WorkingDirectory = Path.GetDirectoryName(program); link.Save();
    }

    static string Command(string program) => $"\"{program}\" \"%1\"";
    bool Opens(string commandKey, string program) { using var key = User.OpenSubKey(commandKey); return key?.GetValue("") is string text && text.Equals(Command(program), StringComparison.OrdinalIgnoreCase); }
    /// <summary>"Edit with Bracepad" in Explorer. An entry of another copy is replaced, but never removed.</summary>
    void SetMenu(string folder, bool on)
    {
        var program = Path.Combine(folder, Exe); if (!on) { if (Opens(MenuKey + @"\command", program)) User.DeleteSubKeyTree(MenuKey, false); return; }
        using var key = User.CreateSubKey(MenuKey); key.SetValue("", "Edit with Bracepad"); key.SetValue("Icon", program); using var command = key.CreateSubKey("command"); command.SetValue("", Command(program));
    }
    /// <summary>File types that the user added under Preferences keep working when the folder changes.</summary>
    void MoveFileTypes(string from, string to)
    {
        if (!Opens(Classes + Document + @"\shell\open\command", Path.Combine(from, Program))) return; var program = Path.Combine(to, Program);
        using (var command = User.CreateSubKey(Classes + Document + @"\shell\open\command")) command.SetValue("", Command(program)); using var icon = User.CreateSubKey(Classes + Document + @"\DefaultIcon"); icon.SetValue("", $"\"{program}\",0");
    }
    /// <summary>The same for the file types that were offered under the former name.</summary>
    void TakeFileTypes(Installation former, string from, string to)
    {
        if (!Opens(Classes + former.Document + @"\shell\open\command", Path.Combine(from, former.Exe))) return; var program = Path.Combine(to, Program);
        using (var document = User.CreateSubKey(Classes + Document))
        {
            document.SetValue("", "Text document"); using var icon = document.CreateSubKey("DefaultIcon"); icon.SetValue("", $"\"{program}\",0"); using var command = document.CreateSubKey(@"shell\open\command"); command.SetValue("", Command(program));
        }
        foreach (var type in former.OfferedTypes()) { using var offered = User.CreateSubKey(Classes + type + @"\OpenWithProgids"); offered.SetValue(Document, Array.Empty<byte>(), RegistryValueKind.None); }
        former.RemoveFileTypes(from);
    }
    List<string> OfferedTypes()
    {
        var types = new List<string>(); using var classes = User.OpenSubKey(@"Software\Classes");
        foreach (var type in classes?.GetSubKeyNames().Where(n => n.StartsWith('.')) ?? []) { using var offered = classes!.OpenSubKey(type + @"\OpenWithProgids", false); if (offered?.GetValueNames().Contains(Document) == true) types.Add(type); }
        return types;
    }
    void RemoveFileTypes(string folder)
    {
        if (!Opens(Classes + Document + @"\shell\open\command", Path.Combine(folder, Exe))) return; User.DeleteSubKeyTree(Classes + Document, false);
        foreach (var type in OfferedTypes()) { using var change = User.OpenSubKey(Classes + type + @"\OpenWithProgids", true); change?.DeleteValue(Document, false); }
    }
}
