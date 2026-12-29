using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

// Unpacks Bracepad into a temporary folder, lets it install itself from there, and cleans up.
// Update Bracepad adds "--update <process id> --page <address>" to --silent and --folder: setup then waits for that Bracepad
// to end, tells the user when something fails, and opens Bracepad again.
var caret = Value("--update") is { } id && int.TryParse(id, out var number) ? Find(number) : null;   // first, before the number can go to another process
var updating = Value("--update") != null;
var folder = Directory.CreateTempSubdirectory("Bracepad-Setup-").FullName;
try
{
    using (var payload = typeof(Program).Assembly.GetManifestResourceStream("program.zip") ?? throw new InvalidDataException("This setup program was built without its content. Use package.ps1."))
    using (var archive = new ZipArchive(payload))
        archive.ExtractToDirectory(folder);
    var start = new ProcessStartInfo(Path.Combine(folder, "Bracepad.exe")) { WorkingDirectory = Environment.CurrentDirectory };
    start.ArgumentList.Add("--setup");
    foreach (var argument in args)
        start.ArgumentList.Add(argument);
    if (!updating)
    {
        using var setup = Process.Start(start)!;
        setup.WaitForExit();
        return setup.ExitCode;
    }
    caret?.WaitForExit(60000);   // if it still runs then, the installation refuses and says why
    start.RedirectStandardError = true;
    using var update = Process.Start(start)!;
    var problem = update.StandardError.ReadToEnd();
    update.WaitForExit();
    if (update.ExitCode != 0)
        OfferPage(problem.Trim());
    Reopen();
    return update.ExitCode;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception)
{
    // Nothing of WinUI is available before the app is unpacked.
    if (updating)
    {
        caret?.WaitForExit(60000);
        OfferPage(ex.Message);
        Reopen();
    }
    else if (!args.Contains("--silent"))
        _ = MessageBox(0, ex.Message, "Bracepad Setup", 0x10);
    return 1;
}
finally
{
    // Files stay in use for a moment after the app ends.
    for (var i = 0; i < 10 && Directory.Exists(folder); i++)
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Thread.Sleep(300);
        }
    }
}

string? Value(string name) => Array.IndexOf(args, name) is >= 0 and var at && at + 1 < args.Length ? args[at + 1] : null;

static Process? Find(int id)
{
    try
    {
        var process = Process.GetProcessById(id);
        _ = process.SafeHandle;
        return process;
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
    {
        return null;   // it has ended already
    }
}

void OfferPage(string problem)
{
    var page = Value("--page");
    var known = Uri.TryCreate(page, UriKind.Absolute, out var address) && address.Scheme == "https";
    var answer = MessageBox(0, $"Bracepad could not be updated.\n\n{problem}{(known ? "\n\nOpen the download page?" : "")}", "Bracepad Setup", known ? 0x10014u : 0x10010u);
    if (known && answer == 6)
        TryStart(new ProcessStartInfo(address!.AbsoluteUri) { UseShellExecute = true });
}

void Reopen()
{
    if (Value("--folder") is not { } target)
        return;
    var start = new ProcessStartInfo(Path.Combine(target, "Bracepad.exe")) { WorkingDirectory = target };
    foreach (var argument in args.Where(a => a.StartsWith("-settingsDir=", StringComparison.Ordinal)))
        start.ArgumentList.Add(argument);
    TryStart(start);
}

static void TryStart(ProcessStartInfo start)
{
    try
    {
        Process.Start(start)?.Dispose();
    }
    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
    {
        _ = MessageBox(0, ex.Message, "Bracepad Setup", 0x10);
    }
}

partial class Program
{
    [LibraryImport("user32", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string title, uint type);
}
