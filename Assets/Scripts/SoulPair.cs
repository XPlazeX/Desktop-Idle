using System;

/// <summary>
/// One production batch. Data is selected once, when creation begins.
/// Optional view handles travel with the batch; simulation never reads them.
/// </summary>
public sealed class SoulPair
{
    public SoulData ClockwiseSoulData { get; }
    public SoulData CounterClockwiseSoulData { get; }
    public SoulObject ClockwiseObject { get; private set; }
    public SoulObject CounterClockwiseObject { get; private set; }
    public bool IsConsumed { get; private set; }
    public event Action<SoulPair> Consumed;

    public SoulPair(SoulData clockwiseSoulData, SoulData counterClockwiseSoulData)
    {
        if (clockwiseSoulData == null) throw new ArgumentNullException(nameof(clockwiseSoulData));
        if (counterClockwiseSoulData == null) throw new ArgumentNullException(nameof(counterClockwiseSoulData));
        ClockwiseSoulData = clockwiseSoulData;
        CounterClockwiseSoulData = counterClockwiseSoulData;
    }

    // Only the visual factory calls this. Headless simulation leaves both null.
    public void BindVisuals(SoulObject clockwiseObject, SoulObject counterClockwiseObject)
    {
        ClockwiseObject = clockwiseObject;
        CounterClockwiseObject = counterClockwiseObject;
    }

    internal bool TryConsume()
    {
        if (IsConsumed) return false;
        IsConsumed = true;
        BecEvents.Raise(Consumed, this);
        return true;
    }
}
