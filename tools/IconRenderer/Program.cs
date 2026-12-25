using System.Runtime.CompilerServices;
using SkiaSharp;
using Svg.Skia;

// Every size is drawn from the vector source, not scaled down from a big picture.
static string Here([CallerFilePath] string p = "") => Path.GetDirectoryName(p)!;
var root = Path.GetFullPath(Path.Combine(Here(), "..", "..")); int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]; var all = new List<(string Name, SKPicture Pic)>();
foreach (var f in Directory.GetFiles(Path.Combine(root, "art", "icons"), "*.svg").Order())
{
    var svg = new SKSvg(); var pic = svg.Load(f) ?? throw new InvalidDataException(f); var name = Path.GetFileNameWithoutExtension(f); all.Add((name, pic)); var pngs = sizes.Select(n => Png(pic, n)).ToList();
    File.WriteAllBytes(Path.ChangeExtension(f, ".png"), Png(pic, 1024)); using var ico = new BinaryWriter(File.Create(Path.ChangeExtension(f, ".ico"))); ico.Write((short)0); ico.Write((short)1); ico.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
    for (int i = 0; i < sizes.Length; i++) { ico.Write((byte)sizes[i]); ico.Write((byte)sizes[i]); ico.Write((short)0); ico.Write((short)1); ico.Write((short)32); ico.Write(pngs[i].Length); ico.Write(at); at += pngs[i].Length; } foreach (var p in pngs) ico.Write(p);
}
// An overview on light and dark, with the small sizes that matter in the taskbar and title bar.
const int W = 300; using var s = SKSurface.Create(new SKImageInfo(W * all.Count, 720)); s.Canvas.Clear(new SKColor(0xF3F3F3)); s.Canvas.DrawRect(0, 360, W * all.Count, 360, new SKPaint { Color = new SKColor(0xFF202020) }); s.Canvas.DrawRect(0, 0, W * all.Count, 360, new SKPaint { Color = new SKColor(0xFFF3F3F3) });
using var font = new SKFont(SKTypeface.FromFamilyName("Segoe UI"), 18);
for (int i = 0; i < all.Count; i++) for (int d = 0; d < 2; d++) { float x = i * W, y = d * 360; Draw(all[i].Pic, x + 50, y + 24, 200); float sx = x + 50; foreach (int n in new[] { 48, 32, 24, 16 }) { using var im = SKImage.FromEncodedData(Png(all[i].Pic, n)); s.Canvas.DrawImage(im, sx, y + 250, SKSamplingOptions.Default); sx += n + 20; } s.Canvas.DrawText(all[i].Name, x + 50, y + 335, SKTextAlign.Left, font, new SKPaint { Color = d == 0 ? SKColors.Black : SKColors.White, IsAntialias = true }); }
File.WriteAllBytes(Path.Combine(root, "art", "icons-overview.png"), s.Snapshot().Encode(SKEncodedImageFormat.Png, 100).ToArray()); Console.WriteLine($"{all.Count} icons rendered.");
void Draw(SKPicture p, float x, float y, float n) { s.Canvas.Save(); s.Canvas.Translate(x, y); s.Canvas.Scale(n / 256); s.Canvas.DrawPicture(p); s.Canvas.Restore(); }
static byte[] Png(SKPicture p, int n) { using var s = SKSurface.Create(new SKImageInfo(n, n, SKColorType.Rgba8888, SKAlphaType.Premul)); s.Canvas.Clear(SKColors.Transparent); s.Canvas.Scale(n / 256f); s.Canvas.DrawPicture(p); return s.Snapshot().Encode(SKEncodedImageFormat.Png, 100).ToArray(); }
