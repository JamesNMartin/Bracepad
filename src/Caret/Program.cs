using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Caret.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
namespace Caret;

public static class Program
{
    public static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew(); static Mutex? _mutex; static string _pipe = "";
    /// <summary>"--setup" or "--uninstall" when Bracepad was started for that alone.</summary>
    public static string? SetupTask { get; private set; }
    [STAThread]
    static int Main(string[] args)
    {
        // Only as the first argument, which a file name never looks like.
        if (args is ["--setup" or "--uninstall", ..])
        {
            var folder = Array.IndexOf(args, "--folder") is > 0 and var at && at + 1 < args.Length ? args[at + 1] : null; if (args.Contains("--silent")) return SetupWindow.RunSilently(args[0] == "--uninstall", folder);
            SetupTask = args[0]; Run(); return 0;
        }
        var cl = CommandLine.Parse(args, Environment.CurrentDirectory); AppPaths.Init(cl.SettingsDir); App.Settings = AppSettings.Load(AppPaths.Settings); App.Settings.LoadError ??= AppPaths.ImportError; App.Args = cl;
        // One instance per user and settings folder.
        _pipe = "Bracepad-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserName + "|" + AppPaths.Config.ToLowerInvariant())))[..16];
        _mutex = new Mutex(true, @"Local\" + _pipe, out bool first); App.FirstInstance = first; bool multi = cl.MultiInstance || App.Settings.MultiInstance == 2 || App.Settings.MultiInstance == 1 && cl.OpenSession;
        if (!first && !multi && Forward(args)) return 0;
        Run(); return 0;
    }
    static void Run()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ => { SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread())); new App(); });
    }
    static bool Forward(string[] args)
    {
        try
        {
            using var p = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly); p.Connect(3000); Native.AllowSetForegroundWindow(-1);
            p.Write(JsonSerializer.SerializeToUtf8Bytes(new[] { Environment.CurrentDirectory }.Concat(args).ToArray())); return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { return false; }
    }
    public static async Task ListenAsync(Action<CommandLine> open)
    {
        while (App.FirstInstance)
        {
            try
            {
                using var p = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await p.WaitForConnectionAsync(); using var ms = new MemoryStream(); await p.CopyToAsync(ms);
                if (JsonSerializer.Deserialize<string[]>(ms.ToArray()) is { Length: > 0 } a) open(CommandLine.Parse(a[1..], a[0]));
            }
            catch (Exception e) when (e is IOException or JsonException) { App.Log(e.Message); await Task.Delay(200); }
        }
    }
}
