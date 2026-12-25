using System.Collections.Concurrent;
using System.IO.Enumeration;
using System.Text;
namespace Caret.Core;

public sealed record LineHit(int Line, string Text, List<(int Start, int Length)> Ranges, int CharStart);
public sealed record FileHits(string Path, List<LineHit> Lines, int Count, object? Tag = null);

/// <summary>Notepad++ filter syntax: "*.cpp *.h !*.bin !\bin !+\obj*" (space or ; separated).</summary>
public sealed class FileFilter
{
    readonly List<string> _inc = [], _exc = [], _excTop = [], _excDeep = [];
    public FileFilter(string spec)
    {
        foreach (var t in Tokens(spec))
            if (t.StartsWith(@"!+\")) _excDeep.Add(t[3..]); else if (t.StartsWith(@"!\")) _excTop.Add(t[2..]);
            else if (t.StartsWith('!')) _exc.Add(t[1..]); else _inc.Add(t);
        if (_inc.Count == 0) _inc.Add("*");
    }
    static IEnumerable<string> Tokens(string s)
    {
        var sb = new StringBuilder(); bool q = false;
        foreach (char c in s) { if (c == '"') q = !q; else if (!q && c is ' ' or ';') { if (sb.Length > 0) yield return sb.ToString(); sb.Clear(); } else sb.Append(c); }
        if (sb.Length > 0) yield return sb.ToString();
    }
    static bool M(string p, ReadOnlySpan<char> n) => FileSystemName.MatchesSimpleExpression(p == "*.*" ? "*" : p, n, true);
    public bool File(ReadOnlySpan<char> name) { foreach (var e in _exc) if (M(e, name)) return false; foreach (var i in _inc) if (M(i, name)) return true; return false; }
    public bool Folder(ReadOnlySpan<char> name, int depth) { foreach (var e in _excDeep) if (M(e, name)) return false; if (depth == 0) foreach (var e in _excTop) if (M(e, name)) return false; return true; }
}

public static class FileSearch
{
    public static IEnumerable<string> Enumerate(string root, FileFilter filter, bool recurse, bool hidden)
    {
        var stack = new Stack<(string dir, int depth)>(); stack.Push((root, 0));
        while (stack.TryPop(out var d))
        {
            List<FileSystemInfo> items;
            try { items = [.. new DirectoryInfo(d.dir).EnumerateFileSystemInfos()]; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var i in items.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (!hidden && (i.Attributes & FileAttributes.Hidden) != 0) continue;
                if (i is DirectoryInfo) { if (recurse && (i.Attributes & FileAttributes.ReparsePoint) == 0 && filter.Folder(i.Name, d.depth)) stack.Push((i.FullName, d.depth + 1)); }
                else if (filter.File(i.Name)) yield return i.FullName;
            }
        }
    }

    public static FileHits? InText(string path, string text, Searcher s, int from = 0, int to = -1, object? tag = null)
    {
        var lines = new List<LineHit>(); int count = 0, line = 0, ls = 0, scan = 0;
        foreach (var f in s.All(text, from, to < 0 ? text.Length : to))
        {
            while (scan < f.Hit.Start) { char c = text[scan++]; if (c == '\n' || c == '\r' && (scan >= text.Length || text[scan] != '\n')) { line++; ls = scan; } }
            count++;
            int le = text.AsSpan(ls).IndexOfAny('\r', '\n'); le = le < 0 ? text.Length : ls + le;
            int st = Math.Min(f.Hit.Start, le), ln = Math.Min(f.Hit.End, le) - st;
            if (lines.Count > 0 && lines[^1].Line == line) lines[^1].Ranges.Add((st - ls, ln));
            else lines.Add(new(line, text[ls..le], [(st - ls, ln)], ls));
        }
        return count == 0 ? null : new(path, lines, count, tag);
    }

    public static async Task<List<FileHits>> InFilesAsync(IReadOnlyList<string> files, FindOptions o, IProgress<(int done, int total, string file)>? progress, CancellationToken ct, long maxSize = 512L << 20, IReadOnlyDictionary<string, string>? unsaved = null)
    {
        var res = new ConcurrentDictionary<int, FileHits>(); int done = 0;
        await Parallel.ForEachAsync(Enumerable.Range(0, files.Count), new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, async (i, c) =>
        {
            var p = files[i];
            try
            {
                if (unsaved != null && unsaved.TryGetValue(p, out var open)) { if (InText(p, open, new Searcher(o)) is { } u) res[i] = u; }
                else if (new FileInfo(p).Length <= maxSize)
                {
                    var t = Encodings.Decode(await File.ReadAllBytesAsync(p, c));
                    if (InText(p, Encoding.UTF8.GetString(t.Utf8), new Searcher(o)) is { } h) res[i] = h;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            int n = Interlocked.Increment(ref done); if (n % 16 == 0 || n == files.Count) progress?.Report((n, files.Count, p));
        });
        return [.. res.OrderBy(k => k.Key).Select(k => k.Value)];
    }

    public static string ReplaceAll(string text, Searcher s, out int count, int from = 0, int to = -1)
    {
        count = 0; var sb = new StringBuilder(text.Length); int last = 0;
        foreach (var f in s.All(text, from, to < 0 ? text.Length : to)) { sb.Append(text, last, f.Hit.Start - last).Append(s.ReplacementFor(text, f)); last = f.Hit.End; count++; }
        return count == 0 ? text : sb.Append(text, last, text.Length - last).ToString();
    }

    public static async Task<(int files, int hits, List<string> failed)> ReplaceInFilesAsync(IReadOnlyList<string> files, FindOptions o, IProgress<(int done, int total, string file)>? progress, CancellationToken ct)
    {
        int nf = 0, nh = 0; var failed = new List<string>(); var s = new Searcher(o);
        for (int i = 0; i < files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var raw = await File.ReadAllBytesAsync(files[i], ct);
                var t = Encodings.Decode(raw);
                var r = ReplaceAll(Encoding.UTF8.GetString(t.Utf8), s, out int n);
                // Never rewrite a file whose guessed encoding cannot reproduce it, or cannot hold the new text.
                if (n > 0 && (!Encodings.CanEncode(r, t.Encoding) || !Encodings.Encode(t.Utf8, t.Encoding).AsSpan().SequenceEqual(raw))) { failed.Add(files[i]); continue; }
                if (n > 0) { await File.WriteAllBytesAsync(files[i], Encodings.Encode(Encoding.UTF8.GetBytes(r), t.Encoding), ct); nf++; nh += n; }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed.Add(files[i]); }
            progress?.Report((i + 1, files.Count, files[i]));
        }
        return (nf, nh, failed);
    }
}
