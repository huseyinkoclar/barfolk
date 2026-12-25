using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Barfolk;

/// <summary>The speech bubble: a second small window that follows the character.</summary>
public sealed class Bubble : Window
{
    readonly PixelFrame _frame = new();
    nint _hwnd;

    public Bubble()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Left = Top = -10000;
        Content = _frame;
        SourceInitialized += (_, _) => Native.MakeOverlay(_hwnd = new WindowInteropHelper(this).Handle);
        MouseLeftButtonDown += (_, _) => Hide();
    }

    public void Say(string text)
    {
        _frame.Text = text;
        Show();
        UpdateLayout();
    }

    /// <summary>Sit above his head, or below him when he is near the top, always inside the screen.</summary>
    public void Follow(double x, double headY, double feetY, Area screen, double dpi)
    {
        double w = ActualWidth * dpi, h = ActualHeight * dpi;
        var below = headY - h < screen.Top;
        var left = Math.Clamp(x - w / 2, screen.Left + 4, Math.Max(screen.Left + 4, screen.Right - w - 4));
        _frame.PointAt((x - left) / dpi, below);
        Native.Move(_hwnd, left, below ? feetY : headY - h);
    }
}

/// <summary>
/// A pixel-art balloon with stepped corners and a tail. The text is an ordinary Windows font drawn
/// without smoothing: it was hinted for exactly this, so it looks pixelated yet stays easy to read
/// and has every Turkish letter.
/// </summary>
public sealed class PixelFrame : Decorator
{
    const double U = 2; // one "pixel" of the frame
    const double Tail = 4 * U;
    static readonly Brush Ink = Frozen(24, 20, 32), Paper = Frozen(250, 246, 234), Shade = Frozen(214, 204, 184);

    readonly TextBlock _text = new()
    {
        TextWrapping = TextWrapping.Wrap, MaxWidth = 250, FontSize = 13, LineHeight = 18,
        FontFamily = new FontFamily("Verdana"), Foreground = Ink,
    };
    double _tailX = 30;
    bool _below;

    public PixelFrame()
    {
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        TextOptions.SetTextFormattingMode(_text, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(_text, TextRenderingMode.Aliased);
        UseLayoutRounding = true;
        Child = _text;
        PlaceText();
    }

    public string Text { set => _text.Text = value; }

    /// <param name="below">The balloon hangs under him, so the tail goes on top.</param>
    public void PointAt(double x, bool below)
    {
        x = Math.Round(Math.Clamp(x, 8 * U, Math.Max(8 * U, ActualWidth - 8 * U)) / U) * U;
        if (x == _tailX && below == _below) return;
        (_tailX, _below) = (x, below);
        PlaceText();
        InvalidateVisual();
    }

    // Room for the tail is kept on both sides, so the size does not change when it flips.
    void PlaceText() => _text.Margin = new Thickness(12, 7 + Tail, 12, 8 + Tail);

    protected override void OnRender(DrawingContext dc)
    {
        double w = Math.Floor(ActualWidth), top = Tail, h = Math.Floor(ActualHeight) - 2 * Tail;
        void Box(Brush b, double x, double y, double bw, double bh) => dc.DrawRectangle(b, null, new Rect(x, y, bw, bh));

        Box(Ink, 2 * U, top, w - 4 * U, h);
        Box(Ink, U, top + U, w - 2 * U, h - 2 * U);
        Box(Ink, 0, top + 2 * U, w, h - 4 * U);
        Box(Paper, 2 * U, top + U, w - 4 * U, h - 2 * U);
        Box(Paper, U, top + 2 * U, w - 2 * U, h - 4 * U);
        Box(Shade, 2 * U, top + h - 2 * U, w - 4 * U, U);

        // Four steps, each one pixel narrower on both sides; the first cuts through the border.
        for (var i = 0; i < 4; i++)
        {
            var y = _below ? top - i * U : top + h - U + i * U;
            var half = (4 - i) * U;
            Box(Ink, _tailX - half, y, 2 * half, U);
            if (i < 3) Box(i == 0 && !_below ? Shade : Paper, _tailX - half + U, y, 2 * half - 2 * U, U);
        }
    }

    static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
