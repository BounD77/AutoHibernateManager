using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AutoHibernateManager.Monitoring;

public sealed class PdhCounterSet : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private IntPtr _query;
    private readonly Dictionary<string, IntPtr> _counters = new(StringComparer.Ordinal);

    public PdhCounterSet()
    {
        Check(PdhOpenQuery(null, IntPtr.Zero, out _query));
        Add("cpu", "\\Processor(_Total)\\% Processor Time");
        Add("disk-active", "\\PhysicalDisk(_Total)\\% Disk Time");
        Add("disk-read", "\\PhysicalDisk(_Total)\\Disk Read Bytes/sec");
        Add("disk-write", "\\PhysicalDisk(_Total)\\Disk Write Bytes/sec");
        Check(PdhCollectQueryData(_query));
    }

    public IReadOnlyDictionary<string, double> Collect()
    {
        Check(PdhCollectQueryData(_query));
        var values = new Dictionary<string, double>(_counters.Count, StringComparer.Ordinal);
        foreach (var (name, counter) in _counters)
        {
            Check(PdhGetFormattedCounterValue(counter, PdhFmtDouble, out _, out var value));
            if (value.CStatus > 1)
                throw new InvalidOperationException($"PDH counter '{name}' has no valid sample (0x{value.CStatus:X8}).");
            values.Add(name, value.DoubleValue);
        }
        return values;
    }

    public void Dispose()
    {
        foreach (var counter in _counters.Values)
            PdhRemoveCounter(counter);
        _counters.Clear();
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    private void Add(string name, string path)
    {
        Check(PdhAddEnglishCounter(_query, path, IntPtr.Zero, out var counter));
        _counters.Add(name, counter);
    }

    private static void Check(uint status)
    {
        if (status != 0)
            throw new Win32Exception(unchecked((int)status), $"PDH operation failed: 0x{status:X8}.");
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct CounterValue
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double DoubleValue;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out CounterValue value);
    [DllImport("pdh.dll")]
    private static extern uint PdhRemoveCounter(IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
