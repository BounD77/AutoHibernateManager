using System.Diagnostics;

namespace AutoHibernateManager.Monitoring;

public sealed class ProcessExclusionProvider
{
    public bool IsExcludedProcessRunning(IReadOnlySet<string> excludedProcessNames)
    {
        if (excludedProcessNames.Count == 0)
            return false;

        var activeNames = Process.GetProcesses()
            .Select(process =>
            {
                try { return process.ProcessName; }
                catch (InvalidOperationException) { return null; }
                finally { process.Dispose(); }
            })
            .Where(name => name is not null)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return excludedProcessNames.Overlaps(activeNames);
    }
}
