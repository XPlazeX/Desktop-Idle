using UnityEngine;

// Only views use these handles. Logical stages move SoulPair data independently.
internal static class SoulVisualUtility
{
    public static void EnsureObjects(SoulPair pair, Vector3 clockwisePosition, Vector3 counterClockwisePosition)
    {
        if (pair == null || pair.IsConsumed) return;
        SoulObject clockwise = pair.ClockwiseObject;
        SoulObject counterClockwise = pair.CounterClockwiseObject;
        if (clockwise == null) clockwise = Create(pair.ClockwiseSoulData, clockwisePosition, new Color(0.3f, 1f, 0.85f));
        if (counterClockwise == null) counterClockwise = Create(pair.CounterClockwiseSoulData, counterClockwisePosition, new Color(0.6f, 0.65f, 1f));
        pair.BindVisuals(clockwise, counterClockwise);
        // Cleanup follows batch lifetime even if all motion/explosion views are disabled.
        pair.Consumed -= DestroyObjects;
        pair.Consumed += DestroyObjects;
    }

    private static SoulObject Create(SoulData data, Vector3 position, Color color)
    {
        SoulObject soul;
        if (data != null && data.SoulPrefab != null)
            soul = Object.Instantiate(data.SoulPrefab, position, Quaternion.identity);
        else
            soul = new GameObject("Soul preview").AddComponent<SoulObject>();
        soul.transform.position = position;
        soul.CreateFallbackVisual(color);
        return soul;
    }

    public static void SetVisible(SoulPair pair, bool visible)
    {
        if (pair == null) return;
        if (pair.ClockwiseObject != null) pair.ClockwiseObject.SetVisible(visible);
        if (pair.CounterClockwiseObject != null) pair.CounterClockwiseObject.SetVisible(visible);
    }

    public static void Arm(SoulPair pair)
    {
        if (pair == null) return;
        if (pair.ClockwiseObject != null) pair.ClockwiseObject.Arm();
        if (pair.CounterClockwiseObject != null) pair.CounterClockwiseObject.Arm();
    }

    public static void SetCreationScale(SoulPair pair, float progress)
    {
        if (pair == null) return;
        if (pair.ClockwiseObject != null) pair.ClockwiseObject.SetCreationScale(progress);
        if (pair.CounterClockwiseObject != null) pair.CounterClockwiseObject.SetCreationScale(progress);
    }

    public static void Place(SoulPair pair, Vector3 clockwisePosition, Vector3 counterClockwisePosition)
    {
        if (pair == null) return;
        if (pair.ClockwiseObject != null) pair.ClockwiseObject.transform.position = clockwisePosition;
        if (pair.CounterClockwiseObject != null) pair.CounterClockwiseObject.transform.position = counterClockwisePosition;
    }

    public static void DestroyObjects(SoulPair pair)
    {
        if (pair == null) return;
        pair.Consumed -= DestroyObjects;
        if (pair.ClockwiseObject != null) Object.Destroy(pair.ClockwiseObject.gameObject);
        if (pair.CounterClockwiseObject != null && pair.CounterClockwiseObject != pair.ClockwiseObject)
            Object.Destroy(pair.CounterClockwiseObject.gameObject);
        pair.BindVisuals(null, null);
    }

    public static Material CreateLineMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        return shader != null ? new Material(shader) { name = "Runtime ether line" } : null;
    }
}
