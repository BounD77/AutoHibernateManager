using AutoHibernateManager.Models;

namespace AutoHibernateManager.Monitoring;

public interface IActivityMonitor : IAsyncDisposable
{
    event EventHandler<MonitoringSnapshot>? SnapshotChanged;
    event EventHandler<Exception>? MonitoringFailed;
    MonitoringSnapshot? CurrentSnapshot { get; }
    Task StartAsync(CancellationToken cancellationToken);
}
