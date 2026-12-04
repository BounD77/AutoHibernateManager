namespace AutoHibernateManager.Models;

public sealed record MonitoringOptions
{
    public int IdleMinutes { get; init; } = 30;
    public double CpuPercentThreshold { get; init; } = 20;
    public double DiskActivePercentThreshold { get; init; } = 10;
    public double DiskBytesPerSecondThreshold { get; init; } = 1_000_000;
    public double GpuPercentThreshold { get; init; } = 10;
    public int SustainedSamples { get; init; } = 3;
    public string[] ExcludedProcessNames { get; init; } = [];

    public void Validate()
    {
        if (IdleMinutes is < 1 or > 1440)
            throw new InvalidDataException("IdleMinutes must be between 1 and 1440.");
        if (!double.IsFinite(CpuPercentThreshold) || CpuPercentThreshold is < 0 or > 100)
            throw new InvalidDataException("CpuPercentThreshold must be between 0 and 100.");
        if (!double.IsFinite(DiskActivePercentThreshold) || DiskActivePercentThreshold is < 0 or > 100)
            throw new InvalidDataException("DiskActivePercentThreshold must be between 0 and 100.");
        if (!double.IsFinite(DiskBytesPerSecondThreshold) || DiskBytesPerSecondThreshold < 0)
            throw new InvalidDataException("DiskBytesPerSecondThreshold must be non-negative.");
        if (!double.IsFinite(GpuPercentThreshold) || GpuPercentThreshold is < 0 or > 100)
            throw new InvalidDataException("GpuPercentThreshold must be between 0 and 100.");
        if (SustainedSamples is < 1 or > 60)
            throw new InvalidDataException("SustainedSamples must be between 1 and 60.");
        if (ExcludedProcessNames.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Excluded process names cannot be empty.");
    }
}
