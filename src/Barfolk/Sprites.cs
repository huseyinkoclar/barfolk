using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Barfolk;

/// <param name="Padding">Empty pixel rows under the feet, so any art stands right on the taskbar.</param>
public sealed record Strip(BitmapSource[] Frames, int Padding, Timing Timing)
{
    /// <summary>Plays once from the start, then keeps repeating from LoopFrom.</summary>
    public int FrameAt(double seconds)
    {
        var frame = (int)(seconds * Timing.Fps);
        if (frame < Frames.Length) return frame;
        var from = Math.Clamp(Timing.LoopFrom, 0, Frames.Length - 1);
        var looped = seconds - Frames.Length / Timing.Fps;
        return from + (int)(looped * (Timing.LoopFps ?? Timing.Fps)) % (Frames.Length - from);
    }
}

/// <summary>From sprites.json. LoopFrom set to the last frame means: play once and hold.</summary>
public sealed record Timing(double Fps = 8, int LoopFrom = 0, double? LoopFps = null);

/// <summary>
/// Loads one look from characters/odin/sprites/&lt;look&gt;; what a look doesn't have (the raven) comes from
/// the sprites folder itself. An animation is either a strip of square frames ("walk_east.png")
/// or a folder of numbered PNGs ("walk_east/0.png"). A missing direction is mirrored from the
/// other one, and a missing animation falls back to idle.
/// </summary>
public sealed class Sprites
{
    readonly string _folder, _shared;
    readonly Dictionary<(string, bool), Strip> _strips = [];
    readonly Dictionary<string, Timing> _timings;

    /// <summary>looks.json: folder name -> name in the menu. The first one is the default.</summary>
    public static List<KeyValuePair<string, string>> Looks(string folder) =>
        [.. JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(folder, "looks.json")))!];

    public Sprites(string folder, string look)
    {
        (_shared, _folder) = (folder, Path.Combine(folder, look));
        _timings = JsonSerializer.Deserialize<Dictionary<string, Timing>>(File.ReadAllText(Path.Combine(folder, "sprites.json")))!;
        var idle = Get("idle", true);
        FrameSize = idle.Frames[0].PixelHeight;
        Padding = idle.Padding;
        BodyHeight = FrameSize - Padding - idle.Frames.Min(f => EmptyRows(f, fromTop: true));
    }

    public int FrameSize { get; }
    public int Padding { get; }

    /// <summary>How tall he stands, without the empty canvas around him.</summary>
    public int BodyHeight { get; }

    public Strip Get(string name, bool right)
    {
        if (_strips.TryGetValue((name, right), out var strip)) return strip;
        strip = Load(name, right) ?? Mirror(Load(name, !right))
            ?? (name != "idle" ? Get("idle", right)
                : throw new FileNotFoundException($"idle_east.png is missing from {_folder}"));
        return _strips[(name, right)] = strip;
    }

    Strip? Load(string name, bool right) => Load(_folder, name, right) ?? Load(_shared, name, right);

    Strip? Load(string folder, string name, bool right)
    {
        var path = Path.Combine(folder, $"{name}_{(right ? "east" : "west")}");
        BitmapSource[] frames;
        if (File.Exists(path + ".png"))
        {
            var sheet = Read(path + ".png");
            var size = sheet.PixelHeight;
            frames = Enumerable.Range(0, Math.Max(1, sheet.PixelWidth / size))
                .Select(i => Copy(new CroppedBitmap(sheet, new Int32Rect(i * size, 0, Math.Min(size, sheet.PixelWidth), size))))
                .ToArray();
        }
        else if (Directory.Exists(path))
        {
            frames = Directory.GetFiles(path, "*.png")
                .OrderBy(f => Path.GetFileName(f).Length).ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(Read).ToArray();
            if (frames.Length == 0) return null;
        }
        else return null;
        return new Strip(frames, frames.Min(f => EmptyRows(f)), _timings.GetValueOrDefault(name) ?? new Timing());
    }

    static Strip? Mirror(Strip? strip) => strip is null ? null : strip with
    {
        Frames = strip.Frames.Select(f => Copy(new TransformedBitmap(f, new ScaleTransform(-1, 1)))).ToArray(),
    };

    static BitmapSource Read(string file)
    {
        using var stream = File.OpenRead(file);
        return Copy(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
    }

    static BitmapSource Copy(BitmapSource source)
    {
        var copy = new WriteableBitmap(new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0));
        copy.Freeze();
        return copy;
    }

    static int EmptyRows(BitmapSource frame, bool fromTop = false)
    {
        var stride = frame.PixelWidth * 4;
        var pixels = new byte[stride * frame.PixelHeight];
        frame.CopyPixels(pixels, stride, 0);
        for (var row = 0; row < frame.PixelHeight; row++)
        {
            var y = fromTop ? row : frame.PixelHeight - 1 - row;
            for (var x = 3; x < stride; x += 4)
                if (pixels[y * stride + x] > 0) return row;
        }
        return 0;
    }
}
