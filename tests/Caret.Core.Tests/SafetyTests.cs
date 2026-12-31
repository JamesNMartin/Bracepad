using Caret.Core;
using Xunit;
using static Caret.Core.Sci;
namespace Caret.Core.Tests;

/// <summary>What a document, a file name, a session or a macro holds must not decide what Bracepad starts, reads or deletes.</summary>
public sealed class SafetyTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bracepad-safety").FullName; public void Dispose() => Directory.Delete(_dir, true);
    string Put(string name) { var p = Path.GetFullPath(Path.Combine(_dir, name)); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, "x"); return p; }

    static RunLine Run(string command, string value, string program = @"C:\t\tool.exe") => RunLine.Parse(command, n => n == "V" ? value : null, _ => program);
    [Theory]
    [InlineData("tool $(V)", "plain", "plain"), InlineData("tool $(V)", "two words", "\"two words\""), InlineData("tool \"$(V)\"", "two words", "\"two words\""), InlineData("tool -f=\"$(V)\" -x", "a b", "-f=\"a b\" -x")]
    [InlineData("tool $(V)", "a\" --evil \"b", "\"a\\\" --evil \\\"b\""), InlineData("tool \"$(V)\"", "a\" --evil \"b", "\"a\\\" --evil \\\"b\""), InlineData("tool \"$(V)\"", @"C:\", @"""C:\\"""), InlineData("tool $(V)", @"C:\a b\", @"""C:\a b\\""")]
    [InlineData("tool \"$(V)\\x.txt\"", @"C:\a b", @"""C:\a b\x.txt"""), InlineData("tool $(V)", "%PATH%", "%PATH%"), InlineData("tool $(V)", "$(V)", "$(V)"), InlineData("tool $(NONE)", "x", "$(NONE)"), InlineData("tool", "x", "")]
    public void A_variable_stays_one_argument(string command, string value, string want) => Assert.Equal(want, Run(command, value).Arguments);

    [Theory]
    [InlineData("cmd /c \"$(V)\"", "a&calc", @"C:\Windows\System32\cmd.exe"), InlineData("x $(V)", "%PATH%", @"C:\t\build.CMD"), InlineData("x $(V)", "a\ncalc", @"C:\t\build.bat"), InlineData("powershell -Command $(V)", "a;calc", @"C:\x\powershell.exe"), InlineData("pwsh -c '$(V)'", "a'b", @"C:\x\pwsh.exe")]
    public void Command_interpreters_get_nothing_they_would_act_on(string command, string value, string program) => Assert.Contains("$(V)", Assert.Throws<FormatException>(() => Run(command, value, program)).Message);
    [Fact] public void Scripts_and_plain_names_still_run() { Assert.Equal("/c \"C:\\a b\\x.txt\"", Run("cmd /c \"$(V)\"", @"C:\a b\x.txt", @"C:\cmd.exe").Arguments); Assert.Equal("-File \"C:\\a (b)\\x.ps1\"", Run("powershell -File \"$(V)\"", @"C:\a (b)\x.ps1", @"C:\powershell.exe").Arguments); }
    [Fact] public void A_variable_with_spaces_does_not_split_the_program()
    {
        string? asked = null; var line = RunLine.Parse("$(V) -a", _ => @"C:\my docs\x.exe -b", p => asked = p); Assert.Equal((@"C:\my docs\x.exe -b", "-a"), (asked, line.Arguments));
    }
    [Fact] public void An_unknown_program_or_an_empty_command_is_refused() { Assert.Throws<FormatException>(() => RunLine.Parse("nothing", _ => null, _ => null)); Assert.Throws<FormatException>(() => RunLine.Parse("  ", _ => null, p => p)); }

    [Fact] public void Programs_are_not_taken_from_the_folder_of_the_document()
    {
        var system = Put("system/cmd.exe"); Put("doc/cmd.exe"); Put("doc/other.exe"); var doc = Path.Combine(_dir, "doc"); var f = new ProgramFinder([Path.Combine(_dir, "system"), ".", ""]);
        Assert.Equal(system, f.Find("cmd", doc)); Assert.Equal(system, f.Find("cmd.exe", doc)); Assert.Null(f.Find("other", doc)); Assert.Null(f.Find("other.exe", doc)); Assert.Null(f.Find("C:other.exe", doc));
        Assert.Equal(Path.Combine(doc, "other.exe"), f.Find("./other.exe", doc)); Assert.Null(f.Find("./other.exe")); Assert.Equal(Path.Combine(doc, "other.exe"), f.Find(Path.Combine(doc, "other.exe"))); Assert.Equal(doc, f.Find(doc)); Assert.Equal("https://example.com/?q=a b", f.Find("https://example.com/?q=a b"));
    }
    [Fact] public void Registered_programs_are_found_last()
    {
        var own = Put("system/tool.exe"); var app = Put("apps/browser.exe"); string? asked = null; var f = new ProgramFinder([Path.Combine(_dir, "system")], n => { asked = n; return app; });
        Assert.Equal(own, f.Find("tool")); Assert.Null(asked); Assert.Equal(app, f.Find("browser")); Assert.Equal("browser.exe", asked); Assert.Null(new ProgramFinder([], _ => "browser.exe").Find("browser"));
    }
    [Fact] public void Notices_a_program_named_like_the_file() { var a = Put("notes.txt"); Assert.Null(ProgramFinder.Impostor(a)); Put("notes.txt.md"); Assert.Null(ProgramFinder.Impostor(a)); var b = Put("notes.txt.cmd"); Assert.Equal(b, ProgramFinder.Impostor(a)); }

    [Fact] public void Macros_send_only_what_recording_gives()
    {
        MacroStep Step(int type, int msg) => new(type, msg, 1, 1, ""); int[] bound = [SCI_LINEDOWN];
        Assert.True(MacroRules.Allows(Step(0, SCI_LINEDOWN), bound)); Assert.False(MacroRules.Allows(Step(0, SCI_LINEUP), bound)); Assert.True(MacroRules.Allows(Step(0, SCI_NEWLINE), [])); Assert.True(MacroRules.Allows(Step(1, SCI_REPLACESEL), [])); Assert.True(MacroRules.Allows(Step(2, 41000), []));
        foreach (int m in new[] { SCI_REPLACESEL, SCI_ADDTEXT, SCI_GETTEXT, SCI_SETDOCPOINTER, SCI_GETCURLINE, 2 }) Assert.False(MacroRules.Allows(Step(0, m), [])); Assert.False(MacroRules.Allows(Step(1, SCI_GETTEXT), []));
    }

    [Fact] public void Backups_of_a_session_are_only_files_of_the_backup_folder()
    {
        var folder = Path.Combine(_dir, "backup"); var file = Put("backup/new 1@2026"); Put("secret.txt");
        Assert.Equal(file, Session.Backup(file, folder)); Assert.Equal(file, Session.Backup(@"D:\old\backup\new 1@2026", folder));
        foreach (var bad in new[] { "", "..", ".", @"..\", "../secret.txt", Path.Combine(_dir, "secret.txt"), "new 1@2026:x", "none" }) Assert.Null(Session.Backup(bad, folder));
    }
}
