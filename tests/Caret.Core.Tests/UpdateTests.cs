using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Caret.Core;
using Xunit;
namespace Caret.Core.Tests;

public class UpdateTests
{
    const string Base = "https://github.com/JamesNMartin/Bracepad/releases/download/v1.2.0/", Repository = "JamesNMartin/Bracepad", Setup = "Bracepad-1.2.0-x64-Setup.exe", Sums = "SHA256SUMS.txt"; static readonly string A = new('a', 64), B = new('B', 64);
    static readonly string[] All = ["Bracepad-1.2.0-arm64-Portable.zip", "Bracepad-1.2.0-arm64-Setup.exe", "Bracepad-1.2.0-x64-Portable.zip", Setup, Sums];
    static string Feed(IEnumerable<string> names, string from = Base, string tag = "v1.2.0") => JsonSerializer.Serialize(new { tag_name = tag, html_url = "https://github.com/page", assets = names.Select(n => new { name = n, browser_download_url = from + n }) });
    static UpdateOffer Read(string json, Architecture a = Architecture.X64) => UpdateOffer.Read(json, a, Repository);

    [Theory, InlineData(Architecture.X64, "x64"), InlineData(Architecture.Arm64, "arm64")]
    public void Takes_the_setup_of_the_architecture(Architecture a, string text)
    {
        var o = Read(Feed(All), a); Assert.Equal((new Version(1, 2, 0), "https://github.com/page"), (o.Version, o.Page)); Assert.Equal(new UpdatePackage($"Bracepad-1.2.0-{text}-Setup.exe", new($"{Base}Bracepad-1.2.0-{text}-Setup.exe"), new(Base + Sums)), o.Package);
    }
    [Fact] public void Other_architectures_have_no_package() => Assert.Null(Read(Feed(All), Architecture.X86).Package);
    [Fact] public void A_missing_file_leaves_only_the_page() { Assert.Null(Read(Feed(All.Where(n => n != Setup))).Package); Assert.Null(Read(Feed(All.Where(n => n != Sums))).Package); Assert.Null(Read(Feed([])).Package); }
    [Fact] public void The_setup_of_another_version_is_not_taken() => Assert.Null(Read(Feed(All, tag: "v1.3.0")).Package);
    [Theory, InlineData("http://example.com/"), InlineData("https://example.com/"), InlineData("https://github.com/someone/Bracepad/releases/download/v1.2.0/"), InlineData("https://github.com/JamesNMartin/Bracepad/releases/download/v1.1.0/")]
    [InlineData("http://github.com/JamesNMartin/Bracepad/releases/download/v1.2.0/"), InlineData("https://github.com@example.com/JamesNMartin/Bracepad/releases/download/v1.2.0/"), InlineData("https://github.com/JamesNMartin/Bracepad/releases/download/v1.2.0/../")]
    public void Files_from_elsewhere_are_not_taken(string from) => Assert.Null(Read(Feed(All, from)).Package);
    [Fact] public void The_case_of_the_owner_does_not_matter() => Assert.NotNull(Read(Feed(All, Base.Replace("JamesNMartin", "jamesnmartin"))).Package);
    [Fact] public void A_feed_of_ones_own_has_only_a_page() => Assert.Null(UpdateOffer.Read(Feed(All), Architecture.X64, null).Package);
    [Theory, InlineData("https://api.github.com/repos/JamesNMartin/Bracepad/releases/latest", Repository), InlineData("https://example.com/repos/JamesNMartin/Bracepad/releases/latest", null), InlineData("https://api.github.com/repos/a/b/c/releases/latest", null), InlineData("", null)]
    public void Reads_the_repository_of_a_feed(string feed, string? want) => Assert.Equal(want, UpdateOffer.RepositoryOf(feed));
    [Fact] public void A_simple_feed_has_only_a_page() { var o = Read("""{"version":"2.0.1","url":"https://example.com/"}"""); Assert.Equal(new UpdateOffer(new(2, 0, 1), "https://example.com/", null), o); }
    [Theory, InlineData("null"), InlineData("{}"), InlineData("[1,null,{}]"), InlineData("""[{"name":5,"browser_download_url":null}]""")]
    public void Odd_assets_leave_only_the_page(string assets) => Assert.Null(Read($$"""{"tag_name":"v1.2.0","html_url":"https://x/","assets":{{assets}}}""").Package);

    [Fact] public void Reads_the_checksum_of_the_exact_name()
    {
        var sums = $"{A}  Bracepad-1.2.0-x64-Portable.zip\n{A}  old-{Setup}\n{B}  {Setup}\n"; Assert.Equal(Convert.FromHexString(B), UpdateOffer.Checksum(sums, Setup)); Assert.Equal(Convert.FromHexString(B), UpdateOffer.Checksum(sums.Replace("\n", "\r\n").Replace("  ", " *"), Setup));
    }
    [Fact] public void An_unclear_checksum_is_none()
    {
        foreach (var sums in new[] { "", $"{A}  other.exe\n", $"{A[1..]}  {Setup}\n", $"{A[1..]}g  {Setup}\n", $"{A}  {Setup}\n{B}  {Setup}\n", $"{A}  {Setup.ToUpperInvariant()}\n", "<html>Not found</html>" }) Assert.Null(UpdateOffer.Checksum(sums, Setup));
    }
    [Fact] public void Compares_the_whole_file()
    {
        var bytes = Encoding.UTF8.GetBytes("the setup program"); using var file = new MemoryStream(bytes); file.Position = 5; Assert.True(UpdateOffer.Matches(file, SHA256.HashData(bytes))); bytes[3] ^= 1; Assert.False(UpdateOffer.Matches(file, SHA256.HashData("the setup program"u8)));
    }
}
