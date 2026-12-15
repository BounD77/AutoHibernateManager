using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AutoHibernateManager.Monitoring;

public sealed class PdhCounterSet : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;
    private IntPtr _query;
    private IntPtr _gpuCounter;
    private IntPtr _gpuBuffer;
    private uint _gpuBufferSize;
    private readonly Dictionary<string, IntPtr> _counters = new(StringComparer.Ordinal);

    public PdhCounterSet(bool includeGpu = true)
    {
        try
        {
            Check(PdhOpenQuery(null, IntPtr.Zero, out _query), "открытие запроса");
            Add("cpu", "\\Processor(_Total)\\% Processor Time");
            Add("disk-active", "\\PhysicalDisk(_Total)\\% Disk Time");
            Add("disk-read", "\\PhysicalDisk(_Total)\\Disk Read Bytes/sec");
            Add("disk-write", "\\PhysicalDisk(_Total)\\Disk Write Bytes/sec");
            if (includeGpu)
                Check(PdhAddEnglishCounter(_query, "\\GPU Engine(*)\\Utilization Percentage", IntPtr.Zero, out _gpuCounter));
            Check(PdhCollectQueryData(_query), "сбор данных");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public IReadOnlyDictionary<string, double> Collect()
    {
        Check(PdhCollectQueryData(_query), "сбор данных");
        var values = new Dictionary<string, double>(_counters.Count, StringComparer.Ordinal);
        foreach (var (name, counter) in _counters)
        {
            Check(PdhGetFormattedCounterValue(counter, PdhFmtDouble, out _, out var value), name);
            if (value.CStatus > 1 || !double.IsFinite(value.DoubleValue))
                throw new InvalidOperationException($"PDH counter '{name}' has no valid sample (0x{value.CStatus:X8}).");
            values.Add(name, value.DoubleValue);
        }
        if (_gpuCounter != IntPtr.Zero)
            values.Add("gpu", CollectGpuPercent());
        return values;
    }

    public void Dispose()
    {
        foreach (var counter in _counters.Values)
            PdhRemoveCounter(counter);
        _counters.Clear();
        if (_gpuCounter != IntPtr.Zero)
        {
            PdhRemoveCounter(_gpuCounter);
            _gpuCounter = IntPtr.Zero;
        }
        if (_gpuBuffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_gpuBuffer);
            _gpuBuffer = IntPtr.Zero;
            _gpuBufferSize = 0;
        }
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    private void Add(string name, string path)
    {
        Check(PdhAddEnglishCounter(_query, path, IntPtr.Zero, out var counter), name);
        _counters.Add(name, counter);
    }

    private double CollectGpuPercent()
    {
        uint status = PdhMoreData;
        uint itemCount = 0;
        for (var attempt = 0; attempt < 4 && status == PdhMoreData; attempt++)
        {
            var bufferSize = _gpuBufferSize;
            status = PdhGetFormattedCounterArray(_gpuCounter, PdhFmtDouble,
                ref bufferSize, out itemCount, _gpuBuffer);
            if (status != PdhMoreData)
                break;

            var requiredSize = bufferSize;
            if (_gpuBuffer != IntPtr.Zero)
            {
                requiredSize = 0;
                var sizeStatus = PdhGetFormattedCounterArray(_gpuCounter, PdhFmtDouble,
                    ref requiredSize, out _, IntPtr.Zero);
                if (sizeStatus == 0)
                {
                    status = 0;
                    itemCount = 0;
                    break;
                }
                if (sizeStatus != PdhMoreData)
                    Check(sizeStatus);
            }

            if (requiredSize == 0)
                throw new InvalidOperationException("GPU Engine counter array returned an empty buffer size.");

            var replacement = Marshal.AllocHGlobal(checked((int)requiredSize));
            Marshal.FreeHGlobal(_gpuBuffer);
            _gpuBuffer = replacement;
            _gpuBufferSize = requiredSize;
        }
        if (status == PdhMoreData)
            throw new InvalidOperationException("GPU Engine counter instances changed repeatedly while reading.");
        Check(status);
        if (itemCount == 0)
            throw new InvalidOperationException("No GPU Engine performance counter instances are available.");

        var itemSize = Marshal.SizeOf<CounterValueItem>();
        var maximum = 0d;
        var hasValidSample = false;
        for (var index = 0; index < itemCount; index++)
        {
            var item = Marshal.PtrToStructure<CounterValueItem>(IntPtr.Add(_gpuBuffer, checked((int)index * itemSize)));
            if (item.Value.CStatus > 1 || !double.IsFinite(item.Value.DoubleValue))
                continue;

            hasValidSample = true;
            maximum = Math.Max(maximum, item.Value.DoubleValue);
        }

        if (!hasValidSample)
            throw new InvalidOperationException("GPU Engine counters returned no valid utilization samples.");
        return maximum;
    }

    private static void Check(uint status, string source = "GPU Engine")
    {
        if (status != 0)
            throw new Win32Exception(unchecked((int)status), $"PDH {source}: 0x{status:X8}.");
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct CounterValue
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double DoubleValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValueItem
    {
        public IntPtr Name;
        public CounterValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out CounterValue value);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize,
        out uint itemCount, IntPtr itemBuffer);
    [DllImport("pdh.dll")]
    private static extern uint PdhRemoveCounter(IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
