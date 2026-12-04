using AutoHibernateManager.Models;
using AutoHibernateManager.Monitoring;
using AutoHibernateManager.Hibernate;

namespace AutoHibernateManager;

internal sealed class MainForm : Form
{
    private readonly Label _status;
    private readonly ActivityMonitor _monitor;
    private readonly HibernationCoordinator? _coordinator;
    private readonly MonitoringOptions _options;
    private readonly bool _monitorOnly;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly NotifyIcon _trayIcon;
    private string? _lastStatusText;

    public MainForm(MonitoringOptions options, bool monitorOnly = false)
    {
        _options = options;
        _monitorOnly = monitorOnly;
        _monitor = new ActivityMonitor(options);
        if (!monitorOnly)
            _coordinator = new HibernationCoordinator(_monitor, options, new WindowsHibernateTransition());
        Text = monitorOnly ? "AutoHibernate Manager — мониторинг" : "AutoHibernate Manager";
        MinimumSize = new Size(440, 200);
        StartPosition = FormStartPosition.CenterScreen;

        _status = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16),
            Text = monitorOnly
                ? "Режим проверки: мониторинг включён, переходы питания отключены."
                : "Мониторинг ещё не настроен. Гибернация заблокирована."
        };
        Controls.Add(_status);
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Открыть", null, (_, _) => ShowWindow());
        trayMenu.Items.Add("Выход", null, (_, _) => Close());
        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "AutoHibernate Manager",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ShowWindow();
        Shown += StartMonitoring;
        FormClosed += StopMonitoring;
    }

    private async void StartMonitoring(object? sender, EventArgs e)
    {
        _monitor.SnapshotChanged += UpdateStatus;
        if (_coordinator is not null)
            _coordinator.StatusChanged += UpdateCoordinatorStatus;
        try
        {
            await _monitor.StartAsync(_cancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void UpdateStatus(object? sender, MonitoringSnapshot snapshot)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        BeginInvoke(() =>
        {
            var decision = HibernationDecision.Evaluate(snapshot,
                TimeSpan.FromMinutes(_options.IdleMinutes), _options.CpuPercentThreshold,
                _options.DiskActivePercentThreshold, _options.DiskBytesPerSecondThreshold, _options.GpuPercentThreshold);
            var result = decision.IsAllowed
                ? "Мониторинг активен."
                : $"Гибернация заблокирована: {string.Join(" ", decision.Reasons.Select(reason => reason.Message))}";
            var text = _monitorOnly ? $"Проверочный режим (питание отключено): {result}" : result;
            if (text == _lastStatusText)
                return;
            _lastStatusText = text;
            _status.Text = text;
        });
    }

    private void StopMonitoring(object? sender, FormClosedEventArgs e)
    {
        _cancellation.Cancel();
        _cancellation.Dispose();
        _coordinator?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _monitor.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }

    private void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void UpdateCoordinatorStatus(object? sender, string message)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        BeginInvoke(() => _status.Text = message);
    }
}
