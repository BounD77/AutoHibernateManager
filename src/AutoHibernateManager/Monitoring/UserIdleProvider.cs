using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace AutoHibernateManager.Monitoring;

public sealed class UserIdleProvider
    : IDisposable
{
    private long _lastResumeTickCount = -1;

    public UserIdleProvider() => SystemEvents.PowerModeChanged += OnPowerModeChanged;

    public event EventHandler? SystemResumed;

    public TimeSpan GetIdleTime()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref info))
            throw new InvalidOperationException("GetLastInputInfo failed.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));

        var elapsed = unchecked((uint)Environment.TickCount - info.Time);
        var reportedIdle = TimeSpan.FromMilliseconds(elapsed);
        var resumeTickCount = Volatile.Read(ref _lastResumeTickCount);
        if (resumeTickCount < 0)
            return reportedIdle;

        var sinceResume = TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64 - resumeTickCount));
        return ClampIdleTime(reportedIdle, sinceResume);
    }

    public void Dispose() => SystemEvents.PowerModeChanged -= OnPowerModeChanged;

    public static TimeSpan ClampIdleTime(TimeSpan reportedIdle, TimeSpan timeSinceResume)
    {
        if (reportedIdle < TimeSpan.Zero)
            return TimeSpan.Zero;
        if (timeSinceResume < TimeSpan.Zero || reportedIdle <= timeSinceResume)
            return reportedIdle;
        return timeSinceResume;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode != PowerModes.Resume)
            return;

        Volatile.Write(ref _lastResumeTickCount, Environment.TickCount64);
        SystemResumed?.Invoke(this, EventArgs.Empty);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo plii);
}
