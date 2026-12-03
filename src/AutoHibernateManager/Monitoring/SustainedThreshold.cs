namespace AutoHibernateManager.Monitoring;

public sealed class SustainedThreshold
{
    private readonly int _requiredSamples;
    private int _exceedingSamples;

    public SustainedThreshold(int requiredSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredSamples);
        _requiredSamples = requiredSamples;
    }

    public bool IsExceeded { get; private set; }

    public void AddSample(bool exceedsThreshold)
    {
        _exceedingSamples = exceedsThreshold ? _exceedingSamples + 1 : 0;
        IsExceeded = _exceedingSamples >= _requiredSamples;
    }
}
