using AutoHibernateManager.Models;
using AutoHibernateManager.Settings;

namespace AutoHibernateManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var options = new SettingsStore().LoadAsync().GetAwaiter().GetResult();
        Application.Run(new MainForm(options));
    }
}
