using AutoHibernateManager.Models;

namespace AutoHibernateManager.Monitoring;

public sealed record HibernationDecision(bool IsAllowed, IReadOnlyList<BlockingReason> Reasons)
{
    public static HibernationDecision Evaluate(MonitoringSnapshot? snapshot, TimeSpan idleRequired,
        double maxCpuPercent, double maxDiskActivePercent, double maxDiskBytesPerSecond,
        double maxGpuPercent = 10)
    {
        var reasons = new List<BlockingReason>();
        if (snapshot is null)
            reasons.Add(new("monitoring-unavailable", "Нет данных мониторинга."));
        else
        {
            if (DateTimeOffset.UtcNow - snapshot.CapturedAt > TimeSpan.FromSeconds(5))
                reasons.Add(new("monitoring-stale", "Данные мониторинга устарели."));
            reasons.AddRange(snapshot.MonitoringFailures);
            if (snapshot.UserIdle < idleRequired)
                reasons.Add(new("user-active", "Пользователь недавно работал за компьютером."));
            if (snapshot.MediaPlaying)
                reasons.Add(new("media-playing", "Воспроизводится мультимедиа."));
            if (snapshot.ExcludedProcessRunning)
                reasons.Add(new("excluded-process", "Работает исключённое приложение."));
            if (snapshot.CpuLoadSustained && snapshot.CpuPercent > maxCpuPercent)
                reasons.Add(new("cpu-load", "Высокая нагрузка на процессор."));
            if (snapshot.DiskLoadSustained &&
                (snapshot.DiskActivePercent > maxDiskActivePercent ||
                 snapshot.DiskReadBytesPerSecond + snapshot.DiskWriteBytesPerSecond > maxDiskBytesPerSecond))
                reasons.Add(new("disk-load", "Высокая активность диска."));
            if (snapshot.GpuLoadSustained && snapshot.GpuPercent > maxGpuPercent)
                reasons.Add(new("gpu-load", "Высокая нагрузка на GPU."));
        }

        return new(reasons.Count == 0, reasons);
    }
}
