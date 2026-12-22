using UnityEngine;

/// <summary>Authored travel progression with a nonzero velocity at the receiving ring.</summary>
public static class SoulTransferMotion
{
    public static float EvaluateProgress(AnimationCurve curve, float normalizedTime)
    {
        float t = Mathf.Clamp01(normalizedTime);
        if (curve == null || curve.length < 2) return t;
        float first = curve.Evaluate(0f);
        float range = curve.Evaluate(1f) - first;
        return Mathf.Abs(range) < 0.0001f ? t : (curve.Evaluate(t) - first) / range;
    }

    public static Vector3 Evaluate(Vector3 start, Vector3 end, Vector3 arrivalVelocity,
        float duration, float normalizedTime, AnimationCurve curve)
    {
        float t = Mathf.Clamp01(normalizedTime);
        if (t <= 0f) return start;
        if (t >= 1f || duration <= 0f) return end;

        // Backward derivative works with curves whose post-wrap mode clamps at time 1.
        const float step = 0.01f;
        float endSlope = (3f - 4f * EvaluateProgress(curve, 1f - step) +
            EvaluateProgress(curve, 1f - 2f * step)) / (2f * step);
        Vector3 displacement = end - start;
        Vector3 tangentCorrection = arrivalVelocity * duration - displacement * endSlope;
        // This Hermite term is zero at both ends, has zero start derivative and unit end derivative.
        float landing = t * t * (t - 1f);
        return start + displacement * EvaluateProgress(curve, t) + tangentCorrection * landing;
    }
}
