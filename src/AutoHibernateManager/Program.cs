using AutoHibernateManager.Models;
using AutoHibernateManager.Settings;
using AutoHibernateManager.Tray;

namespace AutoHibernateManager;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var options = new SettingsStore().LoadAsync().GetAwaiter().GetResult();
        var monitorOnly = args.Contains("--monitor-only", StringComparer.OrdinalIgnoreCase);
        var showSettings = args.Contains("--show-settings", StringComparer.OrdinalIgnoreCase);
        Application.Run(new TrayApplicationContext(options, monitorOnly, showSettings));
    }
}
