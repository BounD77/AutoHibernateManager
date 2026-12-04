using AutoHibernateManager.Monitoring;
using Xunit;

namespace AutoHibernateManager.Tests;

public sealed class WindowsMonitoringProviderTests
{
    [Fact]
    public async Task PdhProviderReadsCpuAndPhysicalDiskCountersOnLocalizedWindows()
    {
        using var counters = new PdhCounterSet(includeGpu: false);
        await Task.Delay(TimeSpan.FromSeconds(1));

        var values = counters.Collect();

        Assert.Equal(4, values.Count);
        Assert.All(values.Values, value => Assert.True(double.IsFinite(value)));
        Assert.Contains("cpu", values.Keys);
        Assert.Contains("disk-active", values.Keys);
        Assert.Contains("disk-read", values.Keys);
        Assert.Contains("disk-write", values.Keys);
    }

    [Fact]
    public void IdleProviderReturnsNonNegativeDuration()
    {
        var idle = new UserIdleProvider().GetIdleTime();

        Assert.True(idle >= TimeSpan.Zero);
    }
}
