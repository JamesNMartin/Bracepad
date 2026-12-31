using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class FunctionListTests
{
    static readonly string Base = AppContext.BaseDirectory, Rules = Path.Combine(Base, "Data", "functionList");
    static readonly LanguageCatalog Languages = new(Path.Combine(Base, "Data"));
    static string Show(IEnumerable<FunctionNode> nodes) => string.Join(" | ", nodes.Select(n => n.IsClass ? $"{n.Name}({string.Join(", ", n.Children.Select(c => c.Name))})" : n.Name));

    /// <summary>fixtures/functions.txt has a sample for each language, followed by the list it should give.</summary>
    public static TheoryData<string, string, string> Samples()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var part in File.ReadAllText(Path.Combine(Base, "fixtures", "functions.txt")).ReplaceLineEndings("\n").Split("=== ", StringSplitOptions.RemoveEmptyEntries).Where(p => char.IsAsciiLetter(p[0])))
        {
            int line = part.IndexOf('\n'), want = part.LastIndexOf("\n--- "); data.Add(part[..line], part[(line + 1)..(want + 1)], part[(want + 5)..].Trim());
        }
        return data;
    }

    [Fact] public async Task A_slow_search_can_be_stopped()
    {
        var p = new FunctionListCatalog(Rules).For(Languages.ByName("html")!, null)!; using var stop = new CancellationTokenSource(300); var text = string.Concat(Enumerable.Repeat("<a ", 200_000));
        var work = Task.Run(() => p.Parse(text, stop.Token)); Assert.Same(work, await Task.WhenAny(work, Task.Delay(20_000))); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
    }
    [Fact] public void Finds_functions_far_apart()
    {
        // Searches go in pieces of about a thousand characters, and a surrogate pair may lie on the border.
        for (int gap = 1010; gap < 1040; gap++) { var code = string.Concat(Enumerable.Repeat("\U0001F600", gap)) + "\ndef one():\n    pass\n" + new string('\n', 5000) + "def two():\n    pass\n"; Assert.Equal("one | two", Show(new FunctionListCatalog(Rules).For(Languages.ByName("python")!, null)!.Parse(code))); }
    }

    [Theory, MemberData(nameof(Samples))]
    public void FindsWhatIsInTheSample(string language, string code, string want)
    {
        var p = new FunctionListCatalog(Rules).For(Languages.ByName(language)!, null); Assert.NotNull(p); var list = p.Parse(code); Assert.Equal(want, Show(list)); Assert.Equal(want, Show(p.Parse(code.Replace("\n", "\r\n"))));
        foreach (var f in list.Concat(list.SelectMany(n => n.Children)).Where(f => !f.IsClass)) Assert.StartsWith(f.Name.Split(' ')[0], code[f.Position..]);
    }

    [Fact]
    public void EveryRuleHasASampleAndALanguage()
    {
        var samples = Samples().Select(s => (string)((object[])s)[0]).ToHashSet(); var rules = Directory.GetFiles(Rules).Select(f => Path.GetFileNameWithoutExtension(f)!).Where(n => n != "javascript").ToHashSet();
        Assert.Equal(rules.Order(), samples.Order()); foreach (var r in rules) Assert.NotNull(Languages.ByName(r));
    }

    [Fact]
    public void ReadsRulesPeopleBring()
    {
        var d = Directory.CreateTempSubdirectory("bracepad").FullName; try
        {
            File.WriteAllText(Path.Combine(d, "overrideMap.xml"), "<NotepadPlus><functionList><associationMap><association id=\"mine.xml\" langID=\"12\"/><association id=\"mine.xml\" userDefinedLangName=\"My words\"/></associationMap></functionList></NotepadPlus>");
            File.WriteAllText(Path.Combine(d, "mine.xml"), """
                <NotepadPlus><functionList><parser id="x" commentExpr="(?m-s:;.*$)">
                  <classRange mainExpr="^group\s+\w+" openSymbole="begin" closeSymbole="end"><className><nameExpr expr="\s\K\w+"/></className>
                    <function mainExpr="(?x)  # the word
                        ^\s*do\s+  # then the name
                        \w+"><functionName><funcNameExpr expr="\w+$"/></functionName></function></classRange>
                  <function mainExpr="^\s*do\s+\w+::\w+|^\s*do\s+\w+"><functionName><nameExpr expr="\w+$"/></functionName><className><nameExpr expr="\w+(?=::)"/></className></function>
                </parser></functionList></NotepadPlus>
                """);
            var c = new FunctionListCatalog(d, Rules); const string text = "group one\nbegin\n do a\n ; do no\n do b\nend\ndo c\ndo two::d\n";
            Assert.Equal("one(a, b) | c | two(d)", Show(c.For(Languages.Normal, "My words")!.Parse(text))); Assert.Equal("one(a, b) | c | two(d)", Show(c.For(Languages.ByName("batch")!, null)!.Parse(text)));
            Assert.Equal("f", Show(c.For(Languages.ByName("lua")!, null)!.Parse("function f() end"))); Assert.Null(c.For(Languages.Normal, null)); Assert.Null(c.For(Languages.Normal, "Unknown"));
        }
        finally { Directory.Delete(d, true); }
    }

    [Fact]
    public void LongTextsStayFast()
    {
        var code = "class A {\n" + string.Concat(Enumerable.Range(0, 20000).Select(i => $"    public int F{i}(int a) {{ if (a > 0) {{ return {i}; }} return 0; }}\n")) + "}\n"; var w = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(20000, new FunctionListCatalog(Rules).For(Languages.ByName("cs")!, null)!.Parse(code).Single().Children.Count); Assert.True(w.Elapsed.TotalSeconds < 10, w.Elapsed.ToString());
    }
}
