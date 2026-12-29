using System.Xml.Linq;
using Caret.Core;
using Xunit;

namespace Caret.Core.Tests;

public sealed class FormerSettingsTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("caret-former-").FullName; string From => Path.Combine(_root, "Caret"); string To => Path.Combine(_root, "Bracepad");
    public void Dispose() => Directory.Delete(_root, true);
    void Put(string name, string text) { var f = Path.Combine(From, name); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, text); }
    void PutSettings() { Directory.CreateDirectory(From); new AppSettings { TabWidth = 7 }.Save(Path.Combine(From, "config.json")); }

    [Fact] public void Takes_over_settings_and_unsaved_documents()
    {
        PutSettings(); Put("backup/new 1@x", "unsaved"); Put("plugins/Mine/Mine.dll", "x"); Put("Local Storage/theirs", "x"); var outside = Path.Combine(_root, "elsewhere", "a.txt");
        Put("session.xml", new XElement("NotepadPlus", new XElement("File", new XAttribute("backupFilePath", Path.Combine(From, "backup", "new 1@x"))), new XElement("File", new XAttribute("backupFilePath", outside))).ToString());
        Assert.True(FormerSettings.Import(From, To)); Assert.Equal(7, AppSettings.Load(Path.Combine(To, "config.json")).TabWidth); Assert.True(File.Exists(Path.Combine(To, "plugins", "Mine", "Mine.dll"))); Assert.False(Directory.Exists(Path.Combine(To, "Local Storage")));
        var paths = XDocument.Load(Path.Combine(To, "session.xml")).Descendants("File").Select(f => f.Attribute("backupFilePath")!.Value).ToList(); Assert.Equal([Path.Combine(To, "backup", "new 1@x"), outside], paths); Assert.Equal("unsaved", File.ReadAllText(paths[0]));
        Assert.True(File.Exists(Path.Combine(From, "backup", "new 1@x"))); Assert.False(Directory.Exists(To + ".importing"));
    }
    [Fact] public void Never_replaces_settings_that_are_there()
    {
        PutSettings(); Directory.CreateDirectory(To); Assert.False(FormerSettings.Import(From, To)); Assert.Empty(Directory.EnumerateFileSystemEntries(To));
    }
    [Fact] public void Leaves_the_folder_of_another_app_alone()
    {
        Assert.False(FormerSettings.Import(From, To)); Put("config.json", "{\"theme\":\"dark\"}"); Assert.False(FormerSettings.Import(From, To)); FormerSettings.Delete(From); Assert.True(File.Exists(Path.Combine(From, "config.json")));
    }
    [Fact] public void Deletes_only_its_own_files()
    {
        PutSettings(); Put("backup/x", "x"); Put("Local Storage/theirs", "x"); FormerSettings.Delete(From); Assert.Equal(["Local Storage"], Directory.EnumerateFileSystemEntries(From).Select(f => Path.GetFileName(f)!));
    }
}
