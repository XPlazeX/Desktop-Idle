/// <summary>Deterministic angular travel, independent of scene objects and rendering.</summary>
public static class SoulOrbitMath
{
    public const float ArrivalTolerance = 0.0001f;

    public static float Wrap(float degrees)
    {
        float result = degrees % 360f;
        return result < 0f ? result + 360f : result;
    }

    public static float DistanceToNext(float phase, float firstTarget, float period)
    {
        float distance = (firstTarget - phase) % period;
        if (distance < 0f) distance += period;
        return distance < ArrivalTolerance || period - distance < ArrivalTolerance ? 0f : distance;
    }
}
