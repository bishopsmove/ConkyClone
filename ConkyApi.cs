using System;
using System.Collections.Generic;
using System.Globalization;

namespace ConkyClone;

/// <summary>
/// The bridge object Lua draws through. One instance is registered into the
/// Lua state as <c>__c</c>; a small bootstrap (see <see cref="LuaHost"/>) wraps
/// these methods into a clean <c>conky.*</c> table so scripts read like Conky.
///
/// Pen state (color INCLUDING its alpha channel, plus font) is sticky between
/// calls, mirroring how Conky's drawing context carries the current pen — set
/// it once, draw many times.
///
/// Color model:
///   * Hex:     conky.color("#RRGGBB") or conky.color("#AARRGGBB")
///   * Numeric: conky.color(r, g, b) / conky.color(r, g, b, a)  -- all 0..255
///   * Alpha:   conky.alpha(a)                                  -- 0..255, sets
///              just the alpha channel of the current pen
/// Whole-window transparency is a separate knob:
///   * conky.opacity(o)  -- 0..1, multiplies the entire surface (WPF semantics)
/// </summary>
public sealed class ConkyApi
{
    private List<DrawCmd> _frame = new();

    // Pen color as discrete channels so alpha edits never fight string parsing.
    private byte _a = 255, _r = 255, _g = 255, _b = 255;
    private string _font = "Consolas";
    private double _size = 13;

    // Viewport + window opacity are read back by the host after each frame.
    private double _viewW, _viewH;

    internal IReadOnlyList<DrawCmd> Frame => _frame;
    internal double? WindowOpacity { get; private set; }

    internal void SetViewport(double w, double h)
    {
        _viewW = w;
        _viewH = h;
    }

    /// <summary>Start a fresh frame. Called by the host before each render.</summary>
    internal void BeginFrame()
    {
        _frame = new List<DrawCmd>();
        // Pen + window opacity intentionally persist across frames, like Conky.
    }

    private string Pen => $"#{_a:X2}{_r:X2}{_g:X2}{_b:X2}";

    // ---- color / transparency ----------------------------------------------
    public void ColorHex(string hex)
    {
        if (TryParseHex(hex, out var a, out var r, out var g, out var b))
        {
            _a = a; _r = r; _g = g; _b = b;
        }
        else
        {
            // Visible "you typed a bad color" signal.
            _a = 255; _r = 255; _g = 0; _b = 255;
        }
    }

    public void ColorRgb(double r, double g, double b)
    {
        _a = 255; _r = ToByte(r); _g = ToByte(g); _b = ToByte(b);
    }

    public void ColorRgba(double r, double g, double b, double a)
    {
        _r = ToByte(r); _g = ToByte(g); _b = ToByte(b); _a = ToByte(a);
    }

    /// <summary>Set only the alpha channel of the current pen. 0..255.</summary>
    public void Alpha(double a) => _a = ToByte(a);

    /// <summary>Whole-window opacity multiplier. 0..1.</summary>
    public void Opacity(double o) => WindowOpacity = Math.Clamp(o, 0, 1);

    public void Font(string family, double size)
    {
        _font = family;
        _size = size;
    }

    // ---- drawing ------------------------------------------------------------
    public void Text(double x, double y, string s) =>
        _frame.Add(new TextCmd(x, y, s ?? string.Empty, Pen, _font, _size));

    public void Rect(double x, double y, double w, double h) =>
        _frame.Add(new RectCmd(x, y, w, h, Pen, Fill: true, Thickness: 1));

    public void Stroke(double x, double y, double w, double h, double thickness) =>
        _frame.Add(new RectCmd(x, y, w, h, Pen, Fill: false, thickness));

    public void Line(double x1, double y1, double x2, double y2, double thickness) =>
        _frame.Add(new LineCmd(x1, y1, x2, y2, Pen, thickness));

    /// <summary>
    /// Progress bar. <paramref name="pct"/> is 0..100. The filled portion uses
    /// the current pen (alpha included); the track is a faint tint of it.
    /// </summary>
    public void Bar(double x, double y, double w, double h, double pct) =>
        _frame.Add(new BarCmd(x, y, w, h, Math.Clamp(pct, 0, 100) / 100.0, Pen, $"#33{_r:X2}{_g:X2}{_b:X2}"));

    // ---- data ---------------------------------------------------------------
    public double Cpu() => Metrics.CpuPercent;
    public double MemUsed() => Metrics.MemUsedMb;
    public double MemTotal() => Metrics.MemTotalMb;
    public double MemPct() => Metrics.MemTotalMb > 0 ? Metrics.MemUsedMb / Metrics.MemTotalMb * 100.0 : 0;
    public double Uptime() => Metrics.UptimeSeconds;
    public string Host() => Environment.MachineName;
    public string Time(string fmt) =>
        DateTime.Now.ToString(string.IsNullOrEmpty(fmt) ? "HH:mm:ss" : fmt);

    public double Width() => _viewW;
    public double Height() => _viewH;

    // ---- helpers ------------------------------------------------------------
    private static byte ToByte(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

    private static bool TryParseHex(string? hex, out byte a, out byte r, out byte g, out byte b)
    {
        a = 255; r = 0; g = 0; b = 0;
        if (string.IsNullOrWhiteSpace(hex)) return false;

        var s = hex.Trim();
        if (s.StartsWith('#')) s = s[1..];

        if (s.Length == 6)
            return Hex2(s, 0, out r) & Hex2(s, 2, out g) & Hex2(s, 4, out b);

        if (s.Length == 8)
            return Hex2(s, 0, out a) & Hex2(s, 2, out r) & Hex2(s, 4, out g) & Hex2(s, 6, out b);

        return false;
    }

    private static bool Hex2(string s, int i, out byte val) =>
        byte.TryParse(s.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val);
}
