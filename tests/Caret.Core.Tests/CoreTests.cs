using System.Text;
using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class CoreTests
{
    static readonly string Data = Path.Combine(AppContext.BaseDirectory, "Data");
    static string Rep(string text, string find, string rep, SearchMode m = SearchMode.Regex, bool cs = false, bool whole = false) => FileSearch.ReplaceAll(text, new Searcher(new() { Find = find, Replace = rep, Mode = m, MatchCase = cs, WholeWord = whole }), out _);

    [Theory]
    [InlineData("foo bar", @"(\w+) (\w+)", "$2 $1", "bar foo")]
    [InlineData("foo bar", @"(\w+) (\w+)", @"\2 \1", "bar foo")]
    [InlineData("foo bar", @"\w+", @"\u$0", "Foo Bar")]
    [InlineData("foo bar", @"\w+", @"\U$0\E!", "FOO! BAR!")]
    [InlineData("a1 b", @"([a-z])(\d)?", "(?2num:none)", "num none")]
    [InlineData("a1 b", @"(?<l>[a-z])(\d)?", "$+{l}-", "a- b-")]
    [InlineData("a.b", @"\.", @"\n", "a\nb")]
    [InlineData("key=val", @"key=\Kval", "X", "key=X")]
    [InlineData("a\r\nb\r\n", "$", ";", "a;\r\nb;\r\n;")]
    [InlineData("a\r\nb", "^", "> ", "> a\r\n> b")]
    [InlineData("the cat concat", @"\<cat\>", "dog", "the dog concat")]
    [InlineData("a\r\nb\r\n\r\nc", @"\R+", "|", "a|b|c")]
    [InlineData("price", "price", @"$$5 \(ok\)", "$5 (ok)")]
    public void RegexReplace(string t, string f, string r, string want) => Assert.Equal(want, Rep(t, f, r));

    [Fact] public void ExtendedMode() => Assert.Equal("a\tb\u0041", Rep("a\nb", @"\n", @"\t", SearchMode.Extended) + Searcher.Unescape(@"\x41"));
    [Fact] public void WholeWord() => Assert.Equal("X cats X", Rep("cat cats Cat", "cat", "X", SearchMode.Normal, whole: true));
    [Fact] public void MatchCase() => Assert.Equal("X Cat", Rep("cat Cat", "cat", "X", SearchMode.Normal, cs: true));
    [Fact] public void Previous() => Assert.Equal(8, new Searcher(new() { Find = "ab" }).Previous("ab ab   ab", 0, 10)!.Value.Hit.Start);
    [Fact] public void ByteMapping() { var m = new TextOps.ByteMapper("aé😀b", false); Assert.Equal([1, 3, 7, 8], new[] { m.ToByte(1), m.ToByte(2), m.ToByte(4), m.ToByte(5) }); }

    [Theory]
    [InlineData(CaseKind.ProperForce, "hELLO wORLD don't", "Hello World Don't")]
    [InlineData(CaseKind.ProperBlend, "hELLO wORLD", "HELLO WORLD")]
    [InlineData(CaseKind.SentenceForce, "hello WORLD. how ARE you? i am", "Hello world. How are you? I am")]
    [InlineData(CaseKind.Invert, "aBc", "AbC")]
    public void Case(CaseKind k, string s, string want) => Assert.Equal(want, TextOps.ConvertCase(s, k));

    [Fact] public void SortInteger() => Assert.Equal(["-3", "2", "10", "a2", "a10"], TextOps.Sort(["a10", "10", "a2", "2", "-3"], SortKind.Integer, false));
    [Fact] public void SortDecimal() => Assert.Equal(["", "1,5", "2,25", "10"], TextOps.Sort(["10", "2,25", "", "1,5"], SortKind.DecimalComma, false));
    [Fact] public void SortDecimalRejectsText() => Assert.Equal(2, Assert.Throws<SortException>(() => TextOps.Sort(["1", "x"], SortKind.DecimalDot, false)).Line);
    [Fact] public void Tabs() { Assert.Equal("a   b", TextOps.TabsToSpaces("a\tb", 4)); Assert.Equal("\t\tx  y", TextOps.SpacesToTabs("        x  y", 4, true)); Assert.Equal("a\tb", TextOps.SpacesToTabs("a   b", 4, false)); }
    [Fact] public void Numbers() => Assert.Equal(["008", "008", "00A", "00A", "100"], (IEnumerable<string>)[.. TextOps.NumberSeries(8, 2, 2, 16, true, TextOps.LeadKind.Zeros, 4).Select(x => x.PadLeft(3, '0')), TextOps.ToBase(256, 16, true)]);

    public static IEnumerable<object[]> Encs() { foreach (var k in new[] { Uni.Utf8, Uni.Utf8Bom, Uni.Utf16BE, Uni.Utf16LE }) yield return [k]; }
    [Theory, MemberData(nameof(Encs))]
    public void UnicodeRoundTrip(Uni k) { var e = new DocEncoding(k); var raw = Encodings.Encode(Encoding.UTF8.GetBytes("héllo 😀\r\n"), e); var d = Encodings.Decode(raw); Assert.Equal(e, d.Encoding); Assert.Equal("héllo 😀\r\n", Encoding.UTF8.GetString(d.Utf8)); Assert.Equal(EolMode.CrLf, d.Eol); }
    [Fact] public void AllCharacterSetsLoad() { foreach (var c in CharacterSets.All) { var e = new DocEncoding(Uni.CodePage, c.CodePage); Assert.Equal("abc"u8.ToArray(), Encodings.Encode("abc"u8, e)); Assert.True(c.CommandId > 0); } }
    [Fact] public void Utf16WithoutBom() => Assert.Equal(Uni.Utf16LENoBom, Encodings.Decode(Encoding.Unicode.GetBytes("plain text here")).Encoding.Kind);
    [Fact] public void DeclaredCharset() => Assert.Equal(1251, Encodings.Decode([.. "<?xml version=\"1.0\" encoding=\"windows-1251\"?><a>"u8, 0xCF, 0xF0, 0xE8]).Encoding.CodePage);

    [Fact] public void Filter() { var f = new FileFilter(@"*.cs *.txt !*.g.cs !\bin !+\obj*"); Assert.True(f.File("a.cs")); Assert.False(f.File("a.g.cs")); Assert.False(f.File("a.js")); Assert.False(f.Folder("bin", 0)); Assert.True(f.Folder("bin", 1)); Assert.False(f.Folder("obj2", 3)); }

    [Fact]
    public async Task ReplaceInFilesKeepsEncodingAndSkipsLossy()
    {
        var d = Directory.CreateTempSubdirectory("caret"); try
        {
            string a = Path.Combine(d.FullName, "a.txt"), b = Path.Combine(d.FullName, "b.txt"); File.WriteAllBytes(a, Encodings.Encode("x é"u8, DocEncoding.Utf16LE)); File.WriteAllBytes(b, [(byte)'x', 0xE9, (byte)' ', (byte)'c', (byte)'a', (byte)'f', 0xE9]);
            var r = await FileSearch.ReplaceInFilesAsync([a, b], new() { Find = "x", Replace = "→" }, null, default);
            Assert.Equal(1, r.files); Assert.Equal([b], r.failed); Assert.Equal((byte)0xFF, File.ReadAllBytes(a)[0]); Assert.Equal((byte)'x', File.ReadAllBytes(b)[0]);
        }
        finally { d.Delete(true); }
    }

    [Fact]
    public void LanguagesAndThemes()
    {
        var l = new LanguageCatalog(Data); Assert.Equal("cs", l.ForFile("a.cs", default).Name); Assert.Equal("cmake", l.ForFile("CMakeLists.txt", default).Name); Assert.Equal("python", l.ForFile("x", "#!/usr/bin/env python3\n"u8).Name);
        Assert.Contains("class", l.ByName("cs")!.Words("type1").Split(' ')); Assert.True(l.All.Count > 90); Assert.Equal(l.All.Count, l.All.Select(x => x.Name).Distinct().Count());
        foreach (var x in l.All) { Assert.NotEqual("", x.Label); Assert.True(x.Lists.Length <= x.ListClasses.Length, x.Name); }
        var themes = new BuiltInThemes(Data, l); Assert.Equal(["Default", "Dark"], themes.Names.Take(2)); Assert.Null(themes.Create("nope")); var model = themes.Create("Default")!;
        foreach (var n in themes.Names)
        {
            var t = themes.Create(n)!; Assert.Equal(n, t.Name); Assert.Equal(model.Lexers.Count, t.Lexers.Count); Assert.NotNull(t.Default.Fg); Assert.NotEqual(t.Default.Fg, t.Default.Bg);
            foreach (var x in t.Lexers) { Assert.Equal(x.Styles.Count, x.Styles.Select(s => s.Name).Distinct().Count()); Assert.All(x.Styles, s => Assert.NotNull(s.Fg)); }
        }
        // Every language has colours, and every keyword list a style that shows it.
        foreach (var x in l.All.Where(x => x.Lexer is not ("null" or "hypertext") && x.Name != "javascript"))
        {
            var styles = model.Lexer(x.Name); Assert.True(styles != null, x.Name);
            for (int i = 0; i < x.Lists.Length; i++) if (x.Lists[i] != "" && x.Lexer is not ("ps" or "erlang" or "raku" or "asm" or "verilog")) Assert.True(styles.Styles.Any(s => s.KeywordClass == x.ListClasses[i]), $"{x.Name} list {i + 1}");
        }
        Assert.False(model.IsDark); Assert.True(themes.Create("Dark")!.IsDark); Assert.False(themes.Create("Solarized-light")!.IsDark);
        var file = Path.GetTempFileName(); model.Lexer("cpp")!.Styles.First(s => s.KeywordClass == "instre1").UserKeywords = "mine"; model.Save(file); var again = new ThemeFile(file, "x"); File.Delete(file); Assert.Equal("mine", again.Lexer("cpp")!.Styles.First(s => s.KeywordClass == "instre1").UserKeywords); Assert.Equal(model.Globals.Count, again.Globals.Count);
    }

    [Fact]
    public void ShortcutsRoundTrip()
    {
        var json = File.ReadAllText(Path.Combine(Data, "keys.json")); var m = new ShortcutMap(json); var tmp = Path.GetTempFileName();
        Assert.Equal("Ctrl+S", m.Menu[CommandId.Save].Keys[0].ToString());
        m.Menu[CommandId.Save].Keys = [new(true, true, false, 'Q')]; m.Menu[CommandId.NewFile].Keys = []; m.Macros.Add(new() { Name = "M", Key = new(true, false, false, 0x74), Steps = [new(1, Sci.SCI_REPLACESEL, 0, 0, "é\n<x>")] }); m.Commands.Add(new() { Name = "Run", Command = "cmd \"$(FULL_CURRENT_PATH)\"" }); m.Save(tmp);
        var n = new ShortcutMap(json); n.Load(tmp); File.Delete(tmp);
        Assert.Equal("Ctrl+Alt+Q", n.Menu[CommandId.Save].Keys.Single().ToString()); Assert.Empty(n.Menu[CommandId.NewFile].Keys); Assert.Equal("é\n<x>", n.Macros[0].Steps[0].SParam); Assert.Equal(m.Commands[0].Command, n.Commands[0].Command);
    }

    [Fact]
    public void SessionRoundTrip()
    {
        var tmp = Path.GetTempFileName(); var s = new Session { ActiveView = 1 }; s.Views[1].Add(new() { Path = @"C:\a&b.txt", Bookmarks = [3, 9], Folds = [1], TabColor = 2, Pinned = true, OriginalTime = 0x01DA_BCDE_F012_3456 }); s.Save(tmp);
        var r = Session.Load(tmp); File.Delete(tmp); var f = r.Views[1].Single(); Assert.Equal((@"C:\a&b.txt", 2, true, 0x01DA_BCDE_F012_3456), (f.Path, f.TabColor, f.Pinned, f.OriginalTime)); Assert.Equal([3, 9], f.Bookmarks);
    }

    [Fact] public void ApiFilesLoad() { foreach (var f in Directory.GetFiles(Path.Combine(Data, "autoCompletion"), "*.xml")) Assert.NotEmpty(ApiDatabase.Load([Path.GetDirectoryName(f)!], Path.GetFileNameWithoutExtension(f))!.Entries); Assert.True(ApiDatabase.Load([Path.Combine(Data, "autoCompletion")], "perl")!.Find("abs")!.Overloads.Count > 1); Assert.Equal("const char* format", ApiDatabase.Load([Path.Combine(Data, "autoCompletion")], "cpp")!.Find("printf")!.Overloads[0].Params[0]); }
    [Fact] public void SettingsRoundTrip() { var p = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"); new AppSettings { Backdrop = Backdrop.Acrylic, Theme = ThemeMode.Dark }.Save(p); var s = AppSettings.Load(p); File.WriteAllText(p, "{ nope"); var bad = AppSettings.Load(p); File.Delete(p); File.Delete(p + ".corrupt"); Assert.Equal((Backdrop.Acrylic, ThemeMode.Dark), (s.Backdrop, s.Theme)); Assert.NotNull(bad.LoadError); }

    static (string styles, int[] folds) Udl(UdlDefinition d, string text)
    {
        var x = new UdlLexer(d); var st = UdlLexer.State.Root; var sb = new StringBuilder(); var f = new List<int>(); int lvl = 0;
        foreach (var l in text.Split('\n')) { var b = Encoding.UTF8.GetBytes(l + "\n"); var s = new byte[b.Length]; f.Add(lvl); st = x.StyleLine(b, s, st, out int o, out int c, out _); lvl += o - c; sb.Append(string.Concat(s.Take(s.Length - 1).Select(v => (char)('A' + v)))).Append('|'); }
        return (sb.ToString(), [.. f]);
    }
    [Fact]
    public void UdlLexing()
    {
        var d = new UdlDefinition { CaseIgnored = true, FoldComments = true }; d.Lists["Comments"] = "00// 01 02((EOL)) 03/* 04*/"; d.Lists["Keywords1"] = "if else"; d.Lists["Keywords2"] = "foo"; d.Prefix[1] = true; d.Lists["Operators1"] = "+ = ;"; d.Lists["Delimiters"] = "00\" 01\\ 02\""; d.Lists["Folders in code1, open"] = "{"; d.Lists["Folders in code1, close"] = "}"; d.Lists["Numbers, prefix1"] = "0x"; d.Lists["Numbers, extras1"] = "A B C D E F a b c d e f";
        var (s, _) = Udl(d, "IF x+1; // hi\nfoobar 0xFF \"a\\\"b\" y"); Assert.Equal("EEAAMDMACCCCC|FFFFFFADDDDAQQQQQQAA|", s);
        var (s2, f) = Udl(d, "a {\n/* b\nc */ d\n}\ne"); Assert.Equal("AAN|BBBB|BBBBAA|N|A|", s2); Assert.Equal([0, 1, 2, 1, 0], f);
    }
    [Fact]
    public void UdlFileRoundTrip()
    {
        var made = new UdlDefinition { Name = "Notes", Extensions = "nt" }; made.Lists["Comments"] = "00# 01 02((EOL)) 03 04"; made.Lists["Delimiters"] = "00** 01 02**"; made.Styles[19].Nesting = 3;
        var tmp = Path.GetTempFileName(); new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement("NotepadPlus", made.ToXml())).Save(tmp); var d = UdlDefinition.Load(tmp).Single(); File.Delete(tmp); Assert.Equal(("Notes", "nt"), (d.Name, d.Extensions)); Assert.Equal(made.Lists, d.Lists); var c = d.Clone(); Assert.Equal(d.Lists, c.Lists); Assert.Equal(d.Styles[19].Nesting, c.Styles[19].Nesting);
        var (s, _) = Udl(d, "# Title\nsome **bold** text"); Assert.StartsWith("CCCCCCC|", s); Assert.Contains("QQQQQQQQ", s);
    }
}
