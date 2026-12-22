using System;
using System.Collections.Generic;

/// <summary>Selection rules independent of Unity's frame loop, scene objects, and gameplay.</summary>
public static class GreatAlchemistBecRules
{
    public static int PickWeighted(IReadOnlyList<float> weights, double sample)
    {
        if (weights == null || double.IsNaN(sample)) return -1;
        double total = 0d;
        foreach (float weight in weights) if (ValidWeight(weight)) total += weight;
        if (total <= 0d) return -1;
        double cursor = Math.Max(0d, Math.Min(1d, sample)) * total;
        int last = -1;
        for (int i = 0; i < weights.Count; i++)
        {
            if (!ValidWeight(weights[i])) continue;
            last = i;
            if (cursor < weights[i]) return i;
            cursor -= weights[i];
        }
        return last;
    }

    public static int HighestThreshold(IReadOnlyList<float> thresholds, float power)
    {
        if (thresholds == null || float.IsNaN(power)) return -1;
        int result = -1;
        float highest = float.NegativeInfinity;
        for (int i = 0; i < thresholds.Count; i++)
            if (!float.IsNaN(thresholds[i]) && thresholds[i] >= 0f &&
                thresholds[i] <= power && thresholds[i] > highest)
            {
                highest = thresholds[i];
                result = i;
            }
        return result;
    }

    public static int PowerStage(float ratio, float watch, float retreat, float shield, float speak)
    {
        if (float.IsNaN(ratio) || ratio < watch) return 0;
        if (ratio >= speak) return 4;
        if (ratio >= shield) return 3;
        return ratio >= retreat ? 2 : 1;
    }

    private static bool ValidWeight(float value) => value > 0f && !float.IsInfinity(value) && !float.IsNaN(value);
}
