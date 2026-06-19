using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ConkyClone;

/// <summary>
/// Immutable draw primitives produced by the Lua API each frame. Keeping
/// these as plain data (rather than baking WPF objects directly) means the
/// Lua thread never touches the visual tree, and the canvas can resolve
/// DPI / brushes at paint time.
/// </summary>
internal abstract record DrawCmd;

internal sealed record TextCmd(double X, double Y, string Text, string Color, string Font, double Size) : DrawCmd;
internal sealed record RectCmd(double X, double Y, double W, double H, string Color, bool Fill, double Thickness) : DrawCmd;
internal sealed record LineCmd(double X1, double Y1, double X2, double Y2, string Color, double Thickness) : DrawCmd;
/// <summary>Filled progress bar. Frac is 0..1.</summary>
internal sealed record BarCmd(double X, double Y, double W, double H, double Frac, string Color, string BgColor) : DrawCmd;

/// <summary>
/// A transparent surface that paints a list of <see cref="DrawCmd"/> via
/// DrawingContext. Swap in a new command list and call InvalidateVisual().
/// </summary>
internal sealed class ConkyCanvas : FrameworkElement
{
    private IReadOnlyList<DrawCmd> _commands = new List<DrawCmd>();
    private readonly Dictionary<string, Brush> _brushCache = new();

    public void SetCommands(IReadOnlyList<DrawCmd> commands)
    {
        _commands = commands;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var cmd in _commands)
        {
            switch (cmd)
            {
                case TextCmd t:
                    var ft = new FormattedText(
                        t.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface(t.Font), t.Size, Brush(t.Color), dpi);
                    dc.DrawText(ft, new Point(t.X, t.Y));
                    break;

                case RectCmd r:
                    dc.DrawRectangle(
                        r.Fill ? Brush(r.Color) : null,
                        r.Fill ? null : new Pen(Brush(r.Color), r.Thickness),
                        new Rect(r.X, r.Y, r.W, r.H));
                    break;

                case LineCmd l:
                    dc.DrawLine(new Pen(Brush(l.Color), l.Thickness),
                        new Point(l.X1, l.Y1), new Point(l.X2, l.Y2));
                    break;

                case BarCmd b:
                    dc.DrawRectangle(Brush(b.BgColor), null, new Rect(b.X, b.Y, b.W, b.H));
                    dc.DrawRectangle(Brush(b.Color), null, new Rect(b.X, b.Y, b.W * b.Frac, b.H));
                    break;
            }
        }
    }

    private Brush Brush(string color)
    {
        if (_brushCache.TryGetValue(color, out var cached))
            return cached;

        Brush brush;
        try
        {
            brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)!);
            brush.Freeze();
        }
        catch
        {
            brush = Brushes.Magenta; // visible "you typed a bad color" signal
        }

        _brushCache[color] = brush;
        return brush;
    }
}
