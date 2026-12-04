using AutoHibernateManager.Models;

namespace AutoHibernateManager.Monitoring;

public interface IActivityMonitor : IAsyncDisposable
{
    event EventHandler<MonitoringSnapshot>? SnapshotChanged;
    event EventHandler<Exception>? MonitoringFailed;
    event EventHandler? SystemResumed;
    MonitoringSnapshot? CurrentSnapshot { get; }
    Task StartAsync(CancellationToken cancellationToken);
}
