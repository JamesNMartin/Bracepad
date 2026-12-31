using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Caret.Core;

/// <summary>The setup program of a release that fits this computer, and the list with its checksum.</summary>
public sealed record UpdatePackage(string Name, Uri Setup, Uri Sums);

/// <summary>What an update feed offers. Package is null when Bracepad can't install it by itself and only the page helps.</summary>
public sealed partial record UpdateOffer(Version Version, string Page, UpdatePackage? Package)
{
    /// <summary>Reads GitHub's "releases/latest", or {"version":"1.2.0","url":"https://…"}, which never has a package.</summary>
    /// <param name="repository">The GitHub repository whose files may be installed, such as "owner/name". Null for none.</param>
    public static UpdateOffer Read(string json, Architecture architecture, string? repository)
    {
        using var document = JsonDocument.Parse(json); var root = document.RootElement; bool git = root.TryGetProperty("tag_name", out _);
        var version = Version.Parse(root.GetProperty(git ? "tag_name" : "version").GetString()!.TrimStart('v'));
        return new(version, root.GetProperty(git ? "html_url" : "url").GetString()!, Choose(root, version, architecture, repository));
    }

    static UpdatePackage? Choose(JsonElement root, Version version, Architecture architecture, string? repository)
    {
        // The names that package.ps1 and build.yml give the files.
        var arch = architecture switch { Architecture.X64 => "x64", Architecture.Arm64 => "arm64", _ => null };
        if (arch == null || repository == null || !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        var name = $"Bracepad-{version}-{arch}-Setup.exe"; return Find(name) is { } setup && Find("SHA256SUMS.txt") is { } sums ? new(name, setup, sums) : null;

        Uri? Find(string wanted)
        {
            foreach (var asset in assets.EnumerateArray())
                if (asset.ValueKind == JsonValueKind.Object && Text(asset, "name") == wanted)
                {
                    // The setup program and its checksum come from the same place, so it has to be the right one.
                    var right = $"https://github.com/{repository}/releases/download/{Text(root, "tag_name")}/{wanted}"; return right.Equals(Text(asset, "browser_download_url"), StringComparison.OrdinalIgnoreCase) ? new(right) : null;
                }
            return null;
        }
        static string? Text(JsonElement e, string property) => e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    [GeneratedRegex(@"\Ahttps://api\.github\.com/repos/([\w.-]+/[\w.-]+)/releases/latest\z")] private static partial Regex GitHubFeed();
    /// <summary>The repository of a feed on GitHub, or null.</summary>
    public static string? RepositoryOf(string feed) => GitHubFeed().Match(feed) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>The SHA-256 of a file in a list as sha256sum writes it, or null when the list doesn't give exactly one.</summary>
    public static byte[]? Checksum(string sums, string name)
    {
        byte[]? found = null;
        foreach (var line in sums.Split('\n'))
        {
            // 64 digits, a space, then a space or "*", then the name.
            var l = line.TrimEnd('\r'); if (l.Length < 67 || l[64] != ' ' || l[65] is not (' ' or '*') || l[66..] != name) continue;
            if (found != null || !l[..64].All(char.IsAsciiHexDigit)) return null; found = Convert.FromHexString(l.AsSpan(0, 64));
        }
        return found;
    }

    /// <summary>Whether the whole stream, from its start, has this SHA-256.</summary>
    public static bool Matches(Stream file, byte[] checksum) { file.Position = 0; return SHA256.HashData(file).AsSpan().SequenceEqual(checksum); }
}
