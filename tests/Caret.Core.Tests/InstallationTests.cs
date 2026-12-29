using System.Runtime.Versioning;
using Caret.Core;
using Microsoft.Win32;
using Xunit;

namespace Caret.Core.Tests;

/// <summary>Installs a few small files with a registry key and folders of its own, so nothing else on this computer changes.</summary>
[SupportedOSPlatform("windows")]
public sealed class InstallationTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("caret-install-").FullName, _keyName = $@"Software\Caret-Tests-{Guid.NewGuid():N}"; readonly RegistryKey _key; readonly Installation _inst;
    string Source => Path.Combine(_root, "source"); string Target => Path.Combine(_root, "target [1]"); string Exe => Path.Combine(Target, "Caret.exe"); InstallOptions All => new(Target, true, true, true);
    string Lnk(string folder) => Path.Combine(_root, folder, "Caret.lnk");

    public InstallationTests()
    {
        _key = Registry.CurrentUser.CreateSubKey(_keyName); _inst = new() { User = _key, StartMenuFolder = Path.Combine(_root, "start"), DesktopFolder = Path.Combine(_root, "desktop") };
        Put(Source, "Caret.exe", "1"); Put(Source, "Data/langs.xml", "x"); Put(Source, "old/gone.dll", "x"); Put(Source, "Settings/config.json", "private"); Put(Source, "doLocalConf.xml", "");
    }
    public void Dispose() { _key.Dispose(); Registry.CurrentUser.DeleteSubKeyTree(_keyName, false); Directory.Delete(_root, true); }
    static void Put(string folder, string name, string text) { var f = Path.Combine(folder, name); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, text); }
    string? Value(string key, string name = "") { using var k = _key.OpenSubKey(key); return k?.GetValue(name) as string; }
    void OfferTypes(string exe)
    {
        using (var c = _key.CreateSubKey(@"Software\Classes\Caret.Document\shell\open\command")) c.SetValue("", $"\"{exe}\" \"%1\"");
        using var t = _key.CreateSubKey(@"Software\Classes\.log\OpenWithProgids"); t.SetValue("Caret.Document", Array.Empty<byte>(), RegistryValueKind.None); t.SetValue("Other.App", Array.Empty<byte>(), RegistryValueKind.None);
    }

    [Fact] public void Installs_updates_and_removes_only_its_own_things()
    {
        Assert.False(_inst.IsAt(Target)); _inst.Install(Source, All, "1.0.0"); Assert.Equal(All, _inst.Current); Assert.True(_inst.IsAt(Target + @"\")); Assert.False(_inst.IsAt(Source)); Assert.True(File.Exists(Path.Combine(Target, "Data", "langs.xml"))); Assert.True(File.Exists(Lnk("start")) && File.Exists(Lnk("desktop")));
        Assert.False(Directory.Exists(Path.Combine(Target, "Settings")) || File.Exists(Path.Combine(Target, "doLocalConf.xml")));   // an installed copy is never portable
        Assert.Equal($"\"{Exe}\" \"%1\"", Value(@"Software\Classes\*\shell\Caret\command")); Assert.Equal($"\"{Exe}\" --uninstall", Value(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Caret", "UninstallString")); OfferTypes(Exe);

        File.Delete(Path.Combine(Source, "old", "gone.dll")); Put(Source, "Caret.exe", "2"); Put(Target, "mine.txt", "kept"); _inst.Install(Source, All with { Desktop = false, ContextMenu = false }, "1.1.0");
        Assert.Equal("2", File.ReadAllText(Exe)); Assert.False(Directory.Exists(Path.Combine(Target, "old"))); Assert.False(File.Exists(Lnk("desktop"))); Assert.Null(Value(@"Software\Classes\*\shell\Caret")); Assert.Equal("1.1.0", Value(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Caret", "DisplayVersion"));

        _inst.Uninstall(); Assert.Null(_inst.Current); Assert.Equal(["mine.txt"], Directory.EnumerateFileSystemEntries(Target).Select(f => Path.GetFileName(f)!)); Assert.False(File.Exists(Lnk("start")));
        using var classes = _key.OpenSubKey(@"Software\Classes"); Assert.DoesNotContain("Caret.Document", classes!.GetSubKeyNames()); using var log = classes.OpenSubKey(@".log\OpenWithProgids"); Assert.Equal(["Other.App"], log!.GetValueNames());
    }
    [Fact] public void Moving_takes_the_file_types_along()
    {
        _inst.Install(Source, All, "1.0.0"); OfferTypes(Exe); var other = Path.Combine(_root, "other"); _inst.Install(Source, All with { Folder = other }, "1.0.0");
        Assert.False(Directory.Exists(Target)); Assert.Equal(other, _inst.Current!.Folder); Assert.Equal($"\"{Path.Combine(other, "Caret.exe")}\" \"%1\"", Value(@"Software\Classes\Caret.Document\shell\open\command"));
    }
    [Fact] public void Leaves_the_Explorer_entry_of_another_copy()
    {
        _inst.Install(Source, All with { ContextMenu = false }, "1.0.0"); using (var c = _key.CreateSubKey(@"Software\Classes\*\shell\Caret\command")) c.SetValue("", "\"C:\\Portable\\Caret.exe\" \"%1\""); OfferTypes(@"C:\Portable\Caret.exe");
        Assert.False(_inst.Current!.ContextMenu); _inst.Uninstall(); Assert.NotNull(Value(@"Software\Classes\*\shell\Caret\command")); Assert.NotNull(Value(@"Software\Classes\Caret.Document\shell\open\command"));
    }
    [Fact] public void Refuses_unsuitable_folders()
    {
        Put(_root, "foreign/file.txt", "x"); foreach (var f in new[] { "relative", @"C:\", Source, Path.Combine(Source, "sub"), _root, Path.Combine(_root, "foreign") }) Assert.Throws<IOException>(() => _inst.Install(Source, All with { Folder = f }, "1.0.0")); Assert.Null(_inst.Current); Assert.Throws<IOException>(_inst.Uninstall);
    }
    [Fact] public void A_damaged_list_never_reaches_outside_the_folder()
    {
        _inst.Install(Source, All, "1.0.0"); Put(_root, "precious.txt", "x"); File.AppendAllLines(Path.Combine(Target, "installed-files.txt"), [@"..\precious.txt", Path.Combine(_root, "precious.txt")]); _inst.Uninstall(); Assert.True(File.Exists(Path.Combine(_root, "precious.txt")));
    }
}
