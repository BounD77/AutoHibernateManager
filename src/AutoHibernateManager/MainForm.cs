namespace AutoHibernateManager;

internal sealed class MainForm : Form
{
    private readonly Label _status;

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
    }
}
