using AutoHibernateManager.Models;
using AutoHibernateManager.Monitoring;

namespace AutoHibernateManager;

internal sealed class MainForm : Form
{
    private readonly Label _status;
    private readonly ActivityMonitor _monitor = new([]);
    private readonly CancellationTokenSource _cancellation = new();
    private string? _lastStatusText;

    public MainForm()
    {
        Text = "AutoHibernate Manager";
        MinimumSize = new Size(440, 200);
        StartPosition = FormStartPosition.CenterScreen;

        _status = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16),
            Text = "Мониторинг ещё не настроен. Гибернация заблокирована."
        };
        Controls.Add(_status);
        Shown += StartMonitoring;
        FormClosed += StopMonitoring;
    }

    private async void StartMonitoring(object? sender, EventArgs e)
    {
        _monitor.SnapshotChanged += UpdateStatus;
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
                TimeSpan.FromMinutes(30), 20, 10, 1_000_000);
            var text = decision.IsAllowed
                ? "Мониторинг активен."
                : $"Гибернация заблокирована: {string.Join(" ", decision.Reasons.Select(reason => reason.Message))}";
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
        _monitor.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
