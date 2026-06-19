using static ConkyClone.NativeMethods;

namespace ConkyClone;

/// <summary>
/// Pins a window to the desktop so it lives on the wallpaper, behind the
/// desktop icons, and survives "Show Desktop" (Win+D).
///
/// How it works: Progman hosts the wallpaper. Sending it the undocumented
/// 0x052C message asks it to spawn a "WorkerW" window that sits *behind* the
/// icon layer (SHELLDLL_DefView). We find that WorkerW and reparent our
/// window into it.
///
/// CAVEAT worth knowing up front: a WPF window with AllowsTransparency="True"
/// is a layered window, and layered children of WorkerW sometimes composite
/// as opaque black instead of see-through, depending on Windows build / GPU.
/// If you hit that, the robust fallback is to NOT pin (set PinToDesktop=false
/// in MainWindow), which keeps a fully transparent click-through window
/// floating at the bottom of the z-order. It just won't sit behind icons and
/// Win+D will hide it. Pick your tradeoff.
/// </summary>
internal static class DesktopPinner
{
    private const uint WM_SPAWN_WORKERW = 0x052C;
    private const uint SMTO_NORMAL = 0x0000;

    public static bool TryPin(IntPtr ourWindow)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return false;

        // Nudge Progman into creating the wallpaper-hosting WorkerW.
        SendMessageTimeout(progman, WM_SPAWN_WORKERW, IntPtr.Zero, IntPtr.Zero,
            SMTO_NORMAL, 1000, out _);

        IntPtr wallpaperWorkerW = IntPtr.Zero;

        EnumWindows((hwnd, _) =>
        {
            // The WorkerW we want is the sibling that follows the window
            // owning the SHELLDLL_DefView (icon) layer.
            var defView = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                wallpaperWorkerW = FindWindowEx(IntPtr.Zero, hwnd, "WorkerW", null);
                return false; // stop enumerating
            }
            return true;
        }, IntPtr.Zero);

        // On some single-WorkerW configurations, parenting straight to
        // Progman is the right move instead.
        var target = wallpaperWorkerW != IntPtr.Zero ? wallpaperWorkerW : progman;

        return SetParent(ourWindow, target) != IntPtr.Zero;
    }
}
