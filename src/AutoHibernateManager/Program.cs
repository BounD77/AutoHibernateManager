using AutoHibernateManager.Models;
using AutoHibernateManager.Settings;

namespace AutoHibernateManager;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var options = new SettingsStore().LoadAsync().GetAwaiter().GetResult();
        var monitorOnly = args.Contains("--monitor-only", StringComparer.OrdinalIgnoreCase);
        Application.Run(new MainForm(options, monitorOnly));
    }
}
