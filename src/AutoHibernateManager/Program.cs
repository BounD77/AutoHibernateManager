using AutoHibernateManager.Models;
using AutoHibernateManager.Settings;
using AutoHibernateManager.Tray;

namespace AutoHibernateManager;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instanceMutex = new Mutex(initiallyOwned: true, "Local\\AutoHibernateManager", out var isFirstInstance);
        if (!isFirstInstance)
            return;

        ApplicationConfiguration.Initialize();
        try
        {
            var options = new SettingsStore().LoadAsync().GetAwaiter().GetResult();
            var monitorOnly = args.Contains("--monitor-only", StringComparer.OrdinalIgnoreCase);
            var showSettings = args.Contains("--show-settings", StringComparer.OrdinalIgnoreCase);
            Application.Run(new TrayApplicationContext(options, monitorOnly, showSettings));
        }
        finally
        {
            instanceMutex.ReleaseMutex();
        }
    }
}
