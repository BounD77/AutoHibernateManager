using AutoHibernateManager.Hibernate;
using AutoHibernateManager.Models;
using AutoHibernateManager.Monitoring;
using AutoHibernateManager.Settings;

namespace AutoHibernateManager.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly Control _dispatcher = new();
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly SettingsStore _settingsStore = new();
    private readonly bool _monitorOnly;
    private SettingsForm? _settingsForm;
    private MonitoringOptions _options;
    private ActivityMonitor? _monitor;
    private HibernationCoordinator? _coordinator;
    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;
    private AppMode _mode = AppMode.MonitorOnly;
    private string _statusText = "Запуск мониторинга…";

    public TrayApplicationContext(MonitoringOptions options, bool monitorOnly, bool showSettingsAtStartup)
    {
        _options = options;
        _monitorOnly = monitorOnly;
        _ = _dispatcher.Handle;

        var menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem(_statusText) { Enabled = false };
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Открыть", null, (_, _) => ShowSettings(false));
        menu.Items.Add("Настройки", null, (_, _) => ShowSettings(true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, async (_, _) => await ExitAsync());

        var icon = StatusIconFactory.Create(_mode);
        _trayIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "AutoHibernate Manager — запускается",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ShowSettings(false);

        StartMonitoring();
        if (showSettingsAtStartup)
            ShowSettings(true);
    }

    private void StartMonitoring()
    {
        _monitorCancellation = new CancellationTokenSource();
        _monitor = new ActivityMonitor(_options);
        _monitor.SnapshotChanged += OnSnapshotChanged;
        if (!_monitorOnly)
        {
            _coordinator = new HibernationCoordinator(_monitor, _options, new WindowsHibernateTransition());
            _coordinator.StatusChanged += OnCoordinatorStatusChanged;
        }
        _monitorTask = _monitor.StartAsync(_monitorCancellation.Token);
    }

    private void OnSnapshotChanged(object? sender, MonitoringSnapshot snapshot)
    {
        var decision = HibernationDecision.Evaluate(snapshot,
            TimeSpan.FromMinutes(_options.IdleMinutes), _options.CpuPercentThreshold,
            _options.DiskActivePercentThreshold, _options.DiskBytesPerSecondThreshold,
            _options.GpuPercentThreshold);
        var warmingUp = snapshot.MonitoringFailures is [{ Code: "counter-warmup" }];
        var mode = _monitorOnly
            ? AppMode.MonitorOnly
            : snapshot.MonitoringFailures.Count > 0 && !warmingUp
                ? AppMode.Error
                : decision.IsAllowed ? AppMode.Ready : AppMode.Blocked;
        var status = _monitorOnly
            ? "Проверочный режим — переходы питания выключены"
            : snapshot.MonitoringFailures.Count > 0 && !warmingUp
                ? $"Ошибка мониторинга: {string.Join(" ", snapshot.MonitoringFailures.Select(reason => reason.Message))}"
                : warmingUp ? snapshot.MonitoringFailures[0].Message
                : decision.IsAllowed
                    ? "Ожидание: условия выполнены"
                    : $"Ожидание: {string.Join(" ", decision.Reasons.Select(reason => reason.Message))}";
        SetStatus(mode, status);
        _dispatcher.BeginInvoke(() => _settingsForm?.UpdateStatus(mode, status));
    }

    private void OnCoordinatorStatusChanged(object? sender, string status)
    {
        SetStatus(AppMode.Blocked, status);
        _dispatcher.BeginInvoke(() => _settingsForm?.UpdateStatus(AppMode.Blocked, status));
    }

    private void SetStatus(AppMode mode, string status)
    {
        if (mode == _mode && status == _statusText)
            return;
        _mode = mode;
        _statusText = status;
        _dispatcher.BeginInvoke(() =>
        {
            _statusItem.Text = status;
            _trayIcon.Text = status.Length > 63 ? status[..63] : status;
            var nextIcon = StatusIconFactory.Create(mode);
            var previousIcon = _trayIcon.Icon;
            _trayIcon.Icon = nextIcon;
            previousIcon?.Dispose();
            _settingsForm?.UpdateIcon(StatusIconFactory.Create(mode));
        });
    }

    private void ShowSettings(bool focusSettings)
    {
        _settingsForm ??= new SettingsForm(_options, _monitorOnly, SaveSettingsAsync);
        _settingsForm.ShowWithStatus(_mode, _statusText, focusSettings);
    }

    private async Task SaveSettingsAsync(MonitoringOptions options)
    {
        await _settingsStore.SaveAsync(options);
        await StopMonitoringAsync();
        _options = options;
        StartMonitoring();
    }

    private async Task StopMonitoringAsync()
    {
        _monitorCancellation?.Cancel();
        if (_coordinator is not null)
            await _coordinator.DisposeAsync();
        if (_monitorTask is not null)
            await _monitorTask;
        if (_monitor is not null)
            await _monitor.DisposeAsync();
        _monitorCancellation?.Dispose();
        _coordinator = null;
        _monitor = null;
        _monitorTask = null;
        _monitorCancellation = null;
    }

    private async Task ExitAsync()
    {
        await StopMonitoringAsync();
        _settingsForm?.CloseForExit();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _dispatcher.Dispose();
        ExitThread();
    }
}
