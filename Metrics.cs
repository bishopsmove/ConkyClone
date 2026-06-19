using static ConkyClone.NativeMethods;

namespace ConkyClone;

/// <summary>
/// Cheap, locale-independent system metrics with zero NuGet dependencies.
/// CPU comes from GetSystemTimes deltas (no PerformanceCounter priming or
/// category-name lookups), memory from GlobalMemoryStatusEx, uptime from
/// GetTickCount64.
///
/// Call <see cref="Sample"/> once per render tick, then read the properties.
/// For temps / fan speeds / per-GPU load, add LibreHardwareMonitorLib and
/// surface those values the same way.
/// </summary>
internal static class Metrics
{
    private static ulong _prevIdle, _prevKernel, _prevUser;
    private static bool _primed;

    public static double CpuPercent { get; private set; }
    public static double MemUsedMb { get; private set; }
    public static double MemTotalMb { get; private set; }
    public static double UptimeSeconds => GetTickCount64() / 1000.0;

    public static void Sample()
    {
        SampleCpu();
        SampleMemory();
    }

    private static void SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return;

        ulong i = idle.ToUInt64(), k = kernel.ToUInt64(), u = user.ToUInt64();

        if (_primed)
        {
            // Note: on Windows, "kernel" time already includes idle time.
            ulong total = (k - _prevKernel) + (u - _prevUser);
            ulong busy = total - (i - _prevIdle);
            CpuPercent = total > 0 ? busy * 100.0 / total : 0;
        }

        _prevIdle = i;
        _prevKernel = k;
        _prevUser = u;
        _primed = true;
    }

    private static void SampleMemory()
    {
        var m = new MEMORYSTATUSEX();
        if (!GlobalMemoryStatusEx(m)) return;

        MemTotalMb = m.ullTotalPhys / 1024.0 / 1024.0;
        MemUsedMb = (m.ullTotalPhys - m.ullAvailPhys) / 1024.0 / 1024.0;
    }
}
