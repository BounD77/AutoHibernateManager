using AutoHibernateManager.Models;

namespace AutoHibernateManager.Monitoring;

public sealed class ActivityMonitor : IActivityMonitor
{
    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ProcessRefreshInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan IdleRefreshInterval = TimeSpan.FromSeconds(30);
    private readonly UserIdleProvider _idleProvider = new();
    private readonly ProcessExclusionProvider _processProvider = new();
    private readonly MediaSessionMonitor _mediaMonitor = new();
    private readonly IReadOnlySet<string> _excludedProcessNames;
    private readonly MonitoringOptions _options;
    private readonly SustainedThreshold _cpuThreshold;
    private readonly SustainedThreshold _diskThreshold;
    private readonly SustainedThreshold _gpuThreshold;
    private MonitoringSnapshot? _currentSnapshot;
    private int _started;
    private int _idleRefreshRequested;

    public ActivityMonitor(MonitoringOptions options)
    {
        options.Validate();
        _options = options;
        _idleProvider.SystemResumed += OnSystemResumed;
        _cpuThreshold = new SustainedThreshold(options.SustainedSamples);
        _diskThreshold = new SustainedThreshold(options.SustainedSamples);
        _gpuThreshold = new SustainedThreshold(options.SustainedSamples);
        _excludedProcessNames = options.ExcludedProcessNames
            .Select(name => Path.GetFileNameWithoutExtension(name.Trim()))
            .Where(name => name.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public event EventHandler<MonitoringSnapshot>? SnapshotChanged;
    public event EventHandler<Exception>? MonitoringFailed;
    public event EventHandler? SystemResumed;
    public MonitoringSnapshot? CurrentSnapshot => Volatile.Read(ref _currentSnapshot);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("The activity monitor can only be started once.");

        return RunAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        _idleProvider.SystemResumed -= OnSystemResumed;
        _idleProvider.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        PdhCounterSet? counters = null;
        TimeSpan? idle = null;
        bool? excludedProcessRunning = null;
        var lastIdleRead = DateTimeOffset.MinValue;
        var lastProcessRead = DateTimeOffset.MinValue;

        try
        {
            await _mediaMonitor.StartAsync(cancellationToken).ConfigureAwait(false);
            var retrySeconds = 2;
            var freshSamples = 0;
            using var timer = new PeriodicTimer(SampleInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                var now = DateTimeOffset.UtcNow;
                var failures = new List<BlockingReason>();
                if (!_mediaMonitor.IsAvailable)
                    failures.Add(new("media-session-monitor-failed", "Не удалось проверить воспроизведение мультимедиа."));
                IReadOnlyDictionary<string, double> metrics;
                try
                {
                    if (counters is null)
                    {
                        counters = new PdhCounterSet();
                        continue; // Rate counters need a baseline and a later sample.
                    }
                    metrics = counters.Collect();
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    counters?.Dispose();
                    counters = null;
                    freshSamples = 0;
                    _cpuThreshold.AddSample(false);
                    _diskThreshold.AddSample(false);
                    _gpuThreshold.AddSample(false);
                    idle = null;
                    excludedProcessRunning = null;
                    lastIdleRead = lastProcessRead = DateTimeOffset.MinValue;
                    Publish(new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.Zero, false, true,
                        0, false, 0, 0, 0, false,
                        [new("counter-failed", $"{error.Message} Повтор через {retrySeconds} с.")]));
                    MonitoringFailed?.Invoke(this, error);
                    await Task.Delay(TimeSpan.FromSeconds(retrySeconds), cancellationToken).ConfigureAwait(false);
                    retrySeconds = Math.Min(60, retrySeconds * 2);
                    continue;
                }

                if (freshSamples < _options.SustainedSamples)
                    freshSamples++;
                if (freshSamples < _options.SustainedSamples)
                    failures.Add(new("counter-warmup", "Сбор свежих измерений. Гибернация заблокирована."));
                else
                    retrySeconds = 2;

                if (Interlocked.Exchange(ref _idleRefreshRequested, 0) != 0 || idle is null ||
                    idle >= TimeSpan.FromMinutes(_options.IdleMinutes) || now - lastIdleRead >= IdleRefreshInterval)
                {
                    try
                    {
                        idle = _idleProvider.GetIdleTime();
                        lastIdleRead = now;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        idle = null;
                        failures.Add(new("idle-monitor-failed", "Не удалось проверить простой пользователя."));
                        MonitoringFailed?.Invoke(this, exception);
                    }
                }

                if (now - lastProcessRead >= ProcessRefreshInterval)
                {
                    try
                    {
                        excludedProcessRunning = _processProvider.IsExcludedProcessRunning(_excludedProcessNames);
                        lastProcessRead = now;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        failures.Add(new("process-monitor-failed", "Не удалось проверить исключённые приложения."));
                        MonitoringFailed?.Invoke(this, exception);
                    }
                }

                _cpuThreshold.AddSample(metrics["cpu"] >= _options.CpuPercentThreshold);
                _diskThreshold.AddSample(metrics["disk-active"] >= _options.DiskActivePercentThreshold ||
                    metrics["disk-read"] + metrics["disk-write"] >= _options.DiskBytesPerSecondThreshold);
                _gpuThreshold.AddSample(metrics["gpu"] > _options.GpuPercentThreshold);

                Publish(new MonitoringSnapshot(
                    now,
                    idle ?? TimeSpan.Zero,
                    _mediaMonitor.IsPlaying,
                    excludedProcessRunning ?? true,
                    metrics["cpu"],
                    _cpuThreshold.IsExceeded,
                    metrics["disk-active"],
                    metrics["disk-read"],
                    metrics["disk-write"],
                    _diskThreshold.IsExceeded,
                    failures,
                    metrics["gpu"],
                    _gpuThreshold.IsExceeded));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            MonitoringFailed?.Invoke(this, exception);
            Publish(new MonitoringSnapshot(DateTimeOffset.UtcNow, TimeSpan.Zero, false, true,
                0, false, 0, 0, 0, false,
                [new("monitoring-failed",
                    $"Системный мониторинг завершился с ошибкой ({exception.GetType().Name}): {exception.Message}")]));
        }
        finally
        {
            counters?.Dispose();
            _mediaMonitor.Dispose();
        }
    }

    private void Publish(MonitoringSnapshot snapshot)
    {
        Volatile.Write(ref _currentSnapshot, snapshot);
        SnapshotChanged?.Invoke(this, snapshot);
    }

    private void OnSystemResumed(object? sender, EventArgs args)
    {
        Interlocked.Exchange(ref _idleRefreshRequested, 1);
        SystemResumed?.Invoke(this, EventArgs.Empty);
    }
}
