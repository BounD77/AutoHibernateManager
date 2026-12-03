using System.Runtime.InteropServices;

namespace AutoHibernateManager.Hibernate;

public sealed class WindowsHibernateTransition : IHibernateTransition
{
    public bool RequestHibernate() => SetSuspendState(true, false, false);

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSuspendState(
        [MarshalAs(UnmanagedType.Bool)] bool hibernate,
        [MarshalAs(UnmanagedType.Bool)] bool forceCritical,
        [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);
}
