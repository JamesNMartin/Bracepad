using System.Text;
using System.Text.Json;
using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

/// <summary>Runs Notepad++'s own test fixtures against Bracepad's implementations.</summary>
public class ParityTests
{
    static readonly string Base = AppContext.BaseDirectory;
    static readonly LanguageCatalog Langs = new(Path.Combine(Base, "Data"));
    static string Norm(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static IEnumerable<object[]> FunctionListCases()
    {
        foreach (var f in Directory.GetFiles(Path.Combine(Base, "fixtures", "FunctionList"), "*.expected.result", SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(Path.Combine(Base, "fixtures", "FunctionList"), f)];
    }

    [Theory, MemberData(nameof(FunctionListCases))]
    public void FunctionListMatchesNotepadPlusPlus(string rel)
    {
        var expected = Path.Combine(Base, "fixtures", "FunctionList", rel); var src = expected[..^".expected.result".Length];
        var dir = rel.Split('\\', '/')[0]; var cat = new FunctionListCatalog(Path.Combine(Base, "Data", "functionList"));
        FunctionListParser? p = dir.StartsWith("udl-") ? cat.For(Langs.Normal, dir[4..]) : cat.For(Langs.ByName(dir == "javascript" ? "javascript.js" : dir)!, null);
        Assert.NotNull(p);
        var t = Encodings.Decode(File.ReadAllBytes(src)); var root = p!.Parse(Encoding.UTF8.GetString(t.Utf8));
        using var j = JsonDocument.Parse(File.ReadAllBytes(expected));
        string[] Leaves(JsonElement e) => e.TryGetProperty("leaves", out var l) ? [.. l.EnumerateArray().Select(x => Norm(x.GetString()!))] : [];
        Assert.Equal(Leaves(j.RootElement), root.Where(n => !n.IsClass).Select(n => Norm(n.Name)));
        var classes = j.RootElement.TryGetProperty("nodes", out var ns) ? ns.EnumerateArray().Select(n => (Norm(n.GetProperty("name").GetString()!), string.Join("|", Leaves(n)))).ToArray() : [];
        Assert.Equal(classes, root.Where(n => n.IsClass).Select(n => (Norm(n.Name), string.Join("|", n.Children.Select(c => Norm(c.Name))))).ToArray());
    }

    [Theory, InlineData("verifyUrlDetection_1a"), InlineData("verifyUrlDetection_1b")]
    public void UrlDetectionMatchesNotepadPlusPlus(string file)
    {
        var lines = File.ReadAllText(Path.Combine(Base, "fixtures", "Url", file)).Split('\n').Select(l => l.TrimEnd('\r')).ToArray(); var bad = new List<string>(); int n = 0;
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (!(lines[i].StartsWith("u ") && lines[i].EndsWith(" u") && lines[i + 1].StartsWith("m "))) continue;
            var text = lines[i][2..^2]; var mask = lines[i + 1][2..^2]; n++;
            var got = new string('0', text.Length).ToCharArray();
            foreach (var h in UrlScanner.Find(lines[i])) for (int k = h.Start; k < h.End; k++) if (k - 2 >= 0 && k - 2 < got.Length) got[k - 2] = '1';
            if (new string(got) != mask) bad.Add($"{text}\n want {mask}\n got  {new string(got)}");
        }
        Assert.True(n > 0); Assert.True(bad.Count == 0, $"{bad.Count}/{n} differ:\n" + string.Join("\n", bad));
    }
}
