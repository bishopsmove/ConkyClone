using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using static ConkyClone.NativeMethods;

namespace ConkyClone;

public partial class MainWindow : Window
{
    // ---- knobs --------------------------------------------------------------

    /// <summary>
    /// true  = reparent into the desktop's WorkerW: sits on the wallpaper,
    ///         behind icons, survives Win+D. May composite opaque on some
    ///         GPUs/builds (see DesktopPinner remarks).
    /// false = stay a floating, fully-transparent, click-through window pinned
    ///         to the bottom of the z-order. Works everywhere; Win+D hides it.
    /// </summary>
    private const bool PinToDesktop = true;

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    // ---- state --------------------------------------------------------------
    private readonly ConkyCanvas _canvas = new();
    private LuaHost? _lua;
    private DispatcherTimer? _timer;
    private IntPtr _hwnd;

    public MainWindow()
    {
        InitializeComponent();
        Content = _canvas;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        // Click-through + no focus stealing + no taskbar/alt-tab entry.
        long ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        ex |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex));
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        // Cover the primary screen so Lua can use absolute coordinates.
        // (Multi-monitor / per-monitor DPI spanning is left as an exercise —
        //  the cleanest path is one window per screen.)
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        if (PinToDesktop)
        {
            if (!DesktopPinner.TryPin(_hwnd))
                SendToBottom(); // pin failed — degrade gracefully
        }
        // else
        // {
        //     SendToBottom();
        // }

        var scriptPath = Path.Combine(AppContext.BaseDirectory, "conky.lua");
        _lua = new LuaHost(scriptPath);
        _lua.SetViewport(Width, Height); // so conky.width()/height() are valid frame 1

        Metrics.Sample(); // prime CPU deltas so the first frame isn't 0%

        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += OnTick;
        _timer.Start();

        OnTick(this, EventArgs.Empty); // paint immediately
    }

    private void OnTick(object? sender, EventArgs e)
    {
        Metrics.Sample();
        var commands = _lua!.Render();
        _canvas.SetCommands(commands);

        // Let the script drive whole-window transparency via conky.opacity().
        if (_lua.WindowOpacity is double o)
            Opacity = o;
    }

    private void SendToBottom() =>
        SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    private void OnClosed(object? sender, EventArgs e)
    {
        _timer?.Stop();
        _lua?.Dispose();
    }
}
