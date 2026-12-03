namespace AutoHibernateManager.Models;

public sealed record MonitoringSnapshot(
    DateTimeOffset CapturedAt,
    TimeSpan UserIdle,
    bool MediaPlaying,
    bool ExcludedProcessRunning,
    double CpuPercent,
    double DiskActivePercent,
    double DiskReadBytesPerSecond,
    double DiskWriteBytesPerSecond,
    IReadOnlyList<BlockingReason> MonitoringFailures);
