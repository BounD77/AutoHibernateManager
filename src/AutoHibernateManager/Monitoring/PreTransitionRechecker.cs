using AutoHibernateManager.Models;

namespace AutoHibernateManager.Monitoring;

public sealed class PreTransitionRechecker(IActivityMonitor monitor)
{
    public async Task<HibernationDecision> RecheckAsync(
        TimeSpan idleRequired,
        double maxCpuPercent,
        double maxDiskActivePercent,
        double maxDiskBytesPerSecond,
        double maxGpuPercent,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var completion = new TaskCompletionSource<MonitoringSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnSnapshotChanged(object? sender, MonitoringSnapshot snapshot) => completion.TrySetResult(snapshot);

        monitor.SnapshotChanged += OnSnapshotChanged;
        try
        {
            var snapshot = await completion.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
            return HibernationDecision.Evaluate(snapshot, idleRequired, maxCpuPercent,
                maxDiskActivePercent, maxDiskBytesPerSecond, maxGpuPercent);
        }
        catch (TimeoutException)
        {
            return new HibernationDecision(false,
                [new BlockingReason("recheck-timeout", "Не удалось повторно проверить состояние компьютера вовремя.")]);
        }
        finally
        {
            monitor.SnapshotChanged -= OnSnapshotChanged;
        }
    }
}
