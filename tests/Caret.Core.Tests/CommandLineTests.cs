using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class CommandLineTests
{
    static CommandLine P(params string[] a) => CommandLine.Parse(a, @"C:\work");
    [Fact] public void Files_are_resolved_against_the_callers_folder() => Assert.Equal([@"C:\work\a.txt", @"D:\b c.txt"], P("a.txt", "\"D:\\b c.txt\"").Files);
    [Fact] public void Position_and_language() { var c = P("-n12", "-c3", "-lpython", "-Lfr", "x.py"); Assert.Equal((12L, 3L, "python", "fr"), (c.Line, c.Column, c.Language, c.UiLanguage)); Assert.Single(c.Files); }
    [Fact] public void Switches_that_start_like_short_options() { var c = P("-nosession", "-notabbar", "-noPlugin", "-loadingTime", "-multiInst"); Assert.True(c.NoSession && c.NoTabBar && c.NoPlugins && c.LoadingTime && c.MultiInstance); Assert.Equal(-1, c.Line); Assert.Null(c.Language); }
    [Fact] public void Values_lose_their_quotes() { var c = P("-udl=\"My Lang\"", "-titleAdd=\"x y\"", @"-settingsDir=D:\s"); Assert.Equal(("My Lang", "x y", @"D:\s"), (c.Udl, c.TitleAdd, c.SettingsDir)); }
    [Fact] public void Window_position() { var c = P("-x10", "-y-20"); Assert.Equal((10, -20), (c.X, c.Y)); }
    [Fact] public void Read_only_variants() { Assert.False(P("-fullReadOnly").FullReadOnlySavingForbidden); var c = P("-fullReadOnlySavingForbidden"); Assert.True(c.FullReadOnly && c.FullReadOnlySavingForbidden); }
    [Fact] public void Notepad_style_takes_the_rest_as_one_name() => Assert.Equal([@"C:\work\my file.txt"], P("-notepadStyleCmdline", "my", "file.txt").Files);
    [Fact] public void Z_skips_the_next_argument() => Assert.Equal([@"C:\work\b.txt"], P("-z", @"C:\Windows\notepad.exe", "b.txt").Files);
    [Fact] public void Unreadable_number_is_ignored() => Assert.Equal(-1, P("-nabc").Line);
}
