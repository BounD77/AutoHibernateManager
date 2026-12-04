using AutoHibernateManager.Models;
using AutoHibernateManager.Tray;

namespace AutoHibernateManager;

internal sealed class SettingsForm : Form
{
    private readonly bool _monitorOnly;
    private readonly Func<MonitoringOptions, Task> _save;
    private readonly NumericUpDown _idleMinutes = NumberInput(1, 1440, 30, 0);
    private readonly NumericUpDown _cpuPercent = NumberInput(0, 100, 20, 1);
    private readonly NumericUpDown _diskActivePercent = NumberInput(0, 100, 10, 1);
    private readonly NumericUpDown _diskBytesPerSecond = NumberInput(0, 1_000_000_000, 1_000_000, 0);
    private readonly NumericUpDown _gpuPercent = NumberInput(0, 100, 10, 1);
    private readonly NumericUpDown _sustainedSamples = NumberInput(1, 60, 3, 0);
    private readonly TextBox _excludedProcesses = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 86 };
    private readonly Label _status = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _saveButton = new() { Text = "Сохранить", AutoSize = true };
    private Icon? _icon;
    private bool _allowClose;

    public SettingsForm(MonitoringOptions options, bool monitorOnly, Func<MonitoringOptions, Task> save)
    {
        _monitorOnly = monitorOnly;
        _save = save;
        Text = "AutoHibernate Manager — Настройки";
        Icon = StatusIconFactory.Create(monitorOnly ? AppMode.MonitorOnly : AppMode.Blocked);
        MinimumSize = new Size(520, 470);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 9,
            AutoScroll = true
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        AddRow(layout, 0, "Простой перед гибернацией, мин", _idleMinutes);
        AddRow(layout, 1, "Порог CPU, %", _cpuPercent);
        AddRow(layout, 2, "Активность диска, %", _diskActivePercent);
        AddRow(layout, 3, "Чтение/запись диска, байт/с", _diskBytesPerSecond);
        AddRow(layout, 4, "Устойчивых измерений", _sustainedSamples);
        AddRow(layout, 5, "Порог GPU, %", _gpuPercent);
        AddRow(layout, 6, "Исключённые процессы, по одному в строке", _excludedProcesses);
        layout.Controls.Add(_status, 0, 7);
        layout.SetColumnSpan(_status, 2);
        layout.Controls.Add(_saveButton, 1, 8);
        _saveButton.Anchor = AnchorStyles.Right;
        Controls.Add(layout);

        _idleMinutes.Value = options.IdleMinutes;
        _cpuPercent.Value = (decimal)options.CpuPercentThreshold;
        _diskActivePercent.Value = (decimal)options.DiskActivePercentThreshold;
        _diskBytesPerSecond.Value = (decimal)options.DiskBytesPerSecondThreshold;
        _gpuPercent.Value = (decimal)options.GpuPercentThreshold;
        _sustainedSamples.Value = options.SustainedSamples;
        _excludedProcesses.Text = string.Join(Environment.NewLine, options.ExcludedProcessNames);
        _saveButton.Click += async (_, _) => await SaveAsync();
        FormClosing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    public void ShowWithStatus(AppMode mode, string status, bool focusSettings)
    {
        UpdateStatus(mode, status);
        if (!Visible)
            Show();
        WindowState = FormWindowState.Normal;
        Activate();
        if (focusSettings)
            _idleMinutes.Focus();
    }

    public void UpdateStatus(AppMode mode, string status)
    {
        _status.Text = _monitorOnly ? $"Проверочный режим: {status}" : status;
        UpdateIcon(StatusIconFactory.Create(mode));
    }

    public void UpdateIcon(Icon icon)
    {
        var previous = _icon;
        _icon = icon;
        Icon = icon;
        previous?.Dispose();
    }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    private async Task SaveAsync()
    {
        try
        {
            var options = new MonitoringOptions
            {
                IdleMinutes = (int)_idleMinutes.Value,
                CpuPercentThreshold = (double)_cpuPercent.Value,
                DiskActivePercentThreshold = (double)_diskActivePercent.Value,
                DiskBytesPerSecondThreshold = (double)_diskBytesPerSecond.Value,
                GpuPercentThreshold = (double)_gpuPercent.Value,
                SustainedSamples = (int)_sustainedSamples.Value,
                ExcludedProcessNames = _excludedProcesses.Lines
                    .Select(name => name.Trim())
                    .Where(name => name.Length > 0)
                    .ToArray()
            };
            options.Validate();
            await _save(options);
            _status.Text = _monitorOnly
                ? "Сохранено. Проверочный режим: питание отключено."
                : "Настройки сохранены и применены.";
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Не удалось сохранить настройки",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static NumericUpDown NumberInput(decimal minimum, decimal maximum, decimal value, int decimals) =>
        new() { Minimum = minimum, Maximum = maximum, Value = value, DecimalPlaces = decimals, Dock = DockStyle.Fill };

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control input)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 7, 8, 7) }, 0, row);
        layout.Controls.Add(input, 1, row);
    }
}
