using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace Barfolk;

static class Program
{
    /// <summary>Run with "--log file" to record what he does; nothing is written otherwise.</summary>
    /// <remarks>The install command passes "--start-with-windows", which ticks that item in his menu.</remarks>
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--start-with-windows")) Settings.StartsWithWindows = true;

        using var single = new Mutex(true, @"Local\Barfolk", out var first);
        if (!first) return;

        var at = Array.IndexOf(args, "--log");
        using var log = at >= 0 && at + 1 < args.Length ? new StreamWriter(args[at + 1]) { AutoFlush = true } : null;

        var assets = Path.Combine(AppContext.BaseDirectory, "assets");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new PetWindow(assets, log);

        using var tray = new Forms.NotifyIcon { Text = window.CharacterName, Icon = ToIcon(window.Portrait), ContextMenuStrip = window.Menu, Visible = true };
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) window.Call();
        };

        window.LookChanged += () => (tray.Icon, tray.Text) = (ToIcon(window.Portrait), window.CharacterName);

        window.Show();
        app.Run();
        tray.Visible = false;
    }

    /// <summary>His head and shoulders: all of him would be too small to recognise.</summary>
    static Icon ToIcon(BitmapSource portrait)
    {
        var (w, h) = (portrait.PixelWidth, portrait.PixelHeight);
        var pixels = new int[w * h];
        portrait.CopyPixels(pixels, w * 4, 0);
        var drawn = Enumerable.Range(0, w * h).Where(i => pixels[i] >>> 24 > 0).Select(i => (X: i % w, Y: i / w)).ToList();
        var top = drawn.Min(p => p.Y);
        var head = drawn.Where(p => p.Y < top + 32).ToList();
        var left = Math.Clamp((head.Min(p => p.X) + head.Max(p => p.X)) / 2 - 16, 0, w - 32);

        using var icon = new Bitmap(32, 32);
        for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
                icon.SetPixel(x, y, Color.FromArgb(pixels[(top + y) * w + left + x]));
        return Icon.FromHandle(icon.GetHicon()); // lives as long as the app
    }
}
