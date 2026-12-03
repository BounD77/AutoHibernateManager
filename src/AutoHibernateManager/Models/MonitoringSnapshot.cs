namespace AutoHibernateManager.Models;

public sealed record MonitoringSnapshot(
    DateTimeOffset CapturedAt,
    TimeSpan UserIdle,
    bool MediaPlaying,
    bool ExcludedProcessRunning,
    double CpuPercent,
    bool CpuLoadSustained,
    double DiskActivePercent,
    double DiskReadBytesPerSecond,
    double DiskWriteBytesPerSecond,
    bool DiskLoadSustained,
    IReadOnlyList<BlockingReason> MonitoringFailures);
