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
            0, false, 0, 0, 0, false, [new("disk-counter-unavailable", "Счётчик диска недоступен.")]);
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

    [Fact]
    public void BriefCpuAndDiskSpikesDoNotBlockHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.FromHours(1), false, false,
            95, false, 100, 10_000_000, 10_000_000, false, []);

        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void RecentUserInputBlocksHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2), false, false,
            0, false, 0, 0, 0, false, []);

        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000);

        Assert.False(decision.IsAllowed);
        Assert.Contains(decision.Reasons, reason => reason.Code == "user-active");
    }

    [Fact]
    public void IdleAfterResumeCannotExceedTimeSinceResume()
    {
        var idle = UserIdleProvider.ClampIdleTime(TimeSpan.FromHours(3), TimeSpan.FromSeconds(12));

        Assert.Equal(TimeSpan.FromSeconds(12), idle);
    }

    [Fact]
    public void IdleClampKeepsRecentInputTime()
    {
        var idle = UserIdleProvider.ClampIdleTime(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(12));

        Assert.Equal(TimeSpan.FromSeconds(4), idle);
    }

    [Fact]
    public void SustainedGpuLoadBlocksHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.FromHours(1), false, false,
            0, false, 0, 0, 0, false, [], GpuPercent: 75, GpuLoadSustained: true);

        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000, 10);

        Assert.False(decision.IsAllowed);
        Assert.Contains(decision.Reasons, reason => reason.Code == "gpu-load");
    }

    [Fact]
    public void BriefGpuLoadDoesNotBlockHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.FromHours(1), false, false,
            0, false, 0, 0, 0, false, [], GpuPercent: 75, GpuLoadSustained: false);

        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000, 10);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void StaleMonitoringSnapshotBlocksHibernation()
    {
        var snapshot = new MonitoringSnapshot(DateTimeOffset.UtcNow - TimeSpan.FromSeconds(10),
            TimeSpan.FromHours(1), false, false, 0, false, 0, 0, 0, false, []);

        var decision = HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(30), 20, 10, 1_000_000);

        Assert.False(decision.IsAllowed);
        Assert.Contains(decision.Reasons, reason => reason.Code == "monitoring-stale");
    }
}
