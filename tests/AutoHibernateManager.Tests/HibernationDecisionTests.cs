using AutoHibernateManager.Models;
using AutoHibernateManager.Monitoring;
using Xunit;

namespace AutoHibernateManager.Tests;

public sealed class HibernationDecisionTests
{
    [Fact]
    public void MissingSnapshotBlocksHibernation()
    {
        var decision = HibernationDecision.Evaluate(null, TimeSpan.FromMinutes(30), 20, 10, 1_000_000);
        Assert.False(decision.IsAllowed);
        Assert.Contains(decision.Reasons, reason => reason.Code == "monitoring-unavailable");
    }

    [Fact]
    public void MonitoringFailureBlocksHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.FromHours(1), false, false,
            0, 0, 0, 0, [new("disk-counter-unavailable", "Счётчик диска недоступен.")]);
        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000);
        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public void DiskThresholdMustRemainExceededAcrossSamples()
    {
        var threshold = new SustainedThreshold(requiredSamples: 3);
        threshold.AddSample(true);
        threshold.AddSample(true);
        Assert.False(threshold.IsExceeded);
        threshold.AddSample(true);
        Assert.True(threshold.IsExceeded);
        threshold.AddSample(false);
        Assert.False(threshold.IsExceeded);
    }
}
