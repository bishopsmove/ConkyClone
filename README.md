# ConkyClone

A Conky-style desktop system monitor for Windows: a transparent, click-through
window drawn on the desktop, with the *config* written in Lua and hot-reloaded
on save. .NET 8 + WPF for the window/rendering, NLua for the scripting layer.

This is a scaffold — the hard interop parts are done and working. Adding new
stats or widgets is meant to be easy.

## Build & run

```powershell
cd ConkyClone
dotnet run
```

First build restores NLua (which brings its native Lua runtime). Then edit
`conky.lua` while it's running — changes appear within a second, no restart.

## What's in here

| File                | Role                                                                 |
|---------------------|----------------------------------------------------------------------|
| `MainWindow.xaml*`  | Transparent borderless window; wires up interop, the 1 Hz timer, Lua |
| `NativeMethods.cs`  | All Win32 P/Invoke (window styles, z-order, WorkerW, GetSystemTimes) |
| `DesktopPinner.cs`  | The WorkerW reparent trick to pin onto the wallpaper                 |
| `Metrics.cs`        | CPU / memory / uptime via P/Invoke — no PerformanceCounter, no deps  |
| `ConkyCanvas.cs`    | `FrameworkElement` that paints a draw-command buffer (Cairo analog)  |
| `ConkyApi.cs`       | The `conky.*` surface Lua draws and reads data through               |
| `LuaHost.cs`        | NLua state, the dot-syntax bootstrap, script load + file watcher     |
| `conky.lua`         | Your config. Start here.                                             |

## The two display modes

`MainWindow.PinToDesktop` toggles how the window sits on screen:

- **true** (default): reparented into the desktop's `WorkerW`. Lives on the
  wallpaper, behind icons, survives Win+D. The catch: a WPF
  `AllowsTransparency` window is layered, and layered children of `WorkerW`
  occasionally composite as opaque black on some GPU/driver/build combos.
- **false**: a floating, fully transparent, click-through window pinned to the
  bottom of the z-order. Works everywhere; Win+D will hide it and it won't sit
  behind icons.

If the pinned mode renders black on your machine, flip it to false.

## Obvious next steps

- **Temps / fans / per-GPU load**: add `LibreHardwareMonitorLib` (commented in
  the `.csproj`), open a `Computer` with the sensors you want, and expose new
  methods on `ConkyApi` (e.g. `conky.cpu_temp()`) plus a one-line entry in the
  `LuaHost` bootstrap table.
- **Multi-monitor**: spawn one window per screen instead of covering only the
  primary; pass the screen's bounds in instead of `PrimaryScreenWidth/Height`.
- **More drawing**: graphs (ring buffer of samples + `conky.line`), images,
  rounded bars — all just new `DrawCmd` records + canvas cases + bootstrap rows.
- **Net / disk**: read counters and surface them the same way as CPU/mem.
```
