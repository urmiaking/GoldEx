namespace GoldEx.Client.Components.Services;

/// <summary>Tracks user edits and invalidates quotes for a previous rate selection.</summary>
public sealed class LiveRateOverride
{
    public bool IsManual { get; private set; }
    public int Revision { get; private set; }

    public void SetManual() => IsManual = true;

    public void Reset()
    {
        IsManual = false;
        Revision++;
    }

    public bool CanApply(int revision) => !IsManual && Revision == revision;
}
