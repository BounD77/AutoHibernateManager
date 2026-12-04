using AutoHibernateManager.Models;
using AutoHibernateManager.Monitoring;

namespace AutoHibernateManager.Hibernate;

public sealed class HibernationCoordinator : IAsyncDisposable
{
    private readonly IActivityMonitor _monitor;
    private readonly MonitoringOptions _options;
    private readonly IHibernateTransition _transition;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _taskLock = new();
    private int _transitionInProgress;
    private volatile bool _transitionRequested;
    private long _resumeGeneration;
    private int _stopping;
    private long _nextTransitionAttemptUtcTicks;
    private Task? _activeTask;

    public HibernationCoordinator(IActivityMonitor monitor, MonitoringOptions options, IHibernateTransition transition)
    {
        _monitor = monitor;
        _options = options;
        _transition = transition;
        _monitor.SnapshotChanged += OnSnapshotChanged;
        _monitor.SystemResumed += OnSystemResumed;
    }

    public event EventHandler<string>? StatusChanged;

    public async ValueTask DisposeAsync()
    {
        _monitor.SnapshotChanged -= OnSnapshotChanged;
        _monitor.SystemResumed -= OnSystemResumed;
        Volatile.Write(ref _stopping, 1);
        _cancellation.Cancel();
        Task? activeTask;
        lock (_taskLock)
            activeTask = _activeTask;
        if (activeTask is not null)
            await activeTask.ConfigureAwait(false);
        _cancellation.Dispose();
    }

    private void OnSnapshotChanged(object? sender, MonitoringSnapshot snapshot)
    {
        if (_transitionRequested || Volatile.Read(ref _stopping) != 0 ||
            DateTimeOffset.UtcNow.UtcDateTime.Ticks < Volatile.Read(ref _nextTransitionAttemptUtcTicks) ||
            Volatile.Read(ref _transitionInProgress) != 0)
            return;

        var decision = Evaluate(snapshot);
        if (!decision.IsAllowed || Interlocked.CompareExchange(ref _transitionInProgress, 1, 0) != 0)
            return;

        lock (_taskLock)
            _activeTask = RecheckAndTransitionAsync();
    }

    private async Task RecheckAndTransitionAsync()
    {
        var resumeGeneration = Volatile.Read(ref _resumeGeneration);
        try
        {
            var rechecker = new PreTransitionRechecker(_monitor);
            var decision = await rechecker.RecheckAsync(TimeSpan.FromMinutes(_options.IdleMinutes),
                _options.CpuPercentThreshold, _options.DiskActivePercentThreshold,
                _options.DiskBytesPerSecondThreshold, _options.GpuPercentThreshold,
                TimeSpan.FromSeconds(5), _cancellation.Token)
                .ConfigureAwait(false);
            if (!decision.IsAllowed)
            {
                PublishBlockedReasons(decision);
                return;
            }

            if (resumeGeneration != Volatile.Read(ref _resumeGeneration))
                return;

            if (_transition.RequestHibernate())
            {
                if (resumeGeneration == Volatile.Read(ref _resumeGeneration))
                    _transitionRequested = true;
            }
            else
            {
                Volatile.Write(ref _nextTransitionAttemptUtcTicks, DateTimeOffset.UtcNow.AddMinutes(1).UtcDateTime.Ticks);
                StatusChanged?.Invoke(this, "Windows отказала в переходе в гибернацию.");
            }
        }
        catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Volatile.Write(ref _nextTransitionAttemptUtcTicks, DateTimeOffset.UtcNow.AddMinutes(1).UtcDateTime.Ticks);
            StatusChanged?.Invoke(this, $"Переход не выполнен: {exception.Message}");
        }
        finally
        {
            Volatile.Write(ref _transitionInProgress, 0);
        }
    }

    private HibernationDecision Evaluate(MonitoringSnapshot snapshot) =>
        HibernationDecision.Evaluate(snapshot, TimeSpan.FromMinutes(_options.IdleMinutes),
            _options.CpuPercentThreshold, _options.DiskActivePercentThreshold,
            _options.DiskBytesPerSecondThreshold, _options.GpuPercentThreshold);

    private void PublishBlockedReasons(HibernationDecision decision) =>
        StatusChanged?.Invoke(this, $"Гибернация заблокирована: {string.Join(" ", decision.Reasons.Select(reason => reason.Message))}");

    private void OnSystemResumed(object? sender, EventArgs args)
    {
        Interlocked.Increment(ref _resumeGeneration);
        _transitionRequested = false;
        Volatile.Write(ref _nextTransitionAttemptUtcTicks, 0);
    }
}
