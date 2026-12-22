/// <summary>Immutable calculation output, also used by explosion views and future quests.</summary>
public sealed class CollisionResult
{
    public SoulPair Pair { get; }
    public SoulData ClockwiseSoulData => Pair.ClockwiseSoulData;
    public SoulData CounterClockwiseSoulData => Pair.CounterClockwiseSoulData;
    public float Power { get; }
    public double Reward { get; }

    public CollisionResult(SoulPair pair, float power, double reward)
    {
        Pair = pair;
        Power = power;
        Reward = reward;
    }
}
