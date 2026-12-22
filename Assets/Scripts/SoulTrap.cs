using UnityEngine;

/// <summary>A 2D movement boundary. Only outward radial velocity is damped.</summary>
[DisallowMultipleComponent]
public class SoulTrap : MonoBehaviour
{
    [SerializeField, Min(0.001f), Tooltip("World-space radius for the soul's center.")]
    private float radius = 0.28f;
    [SerializeField, Range(0f, 0.99f), Tooltip("Inner fraction of the radius with no outward resistance.")]
    private float freeRadiusFraction = 0.3f;
    [SerializeField, Tooltip("X: inner region to boundary. Y: outward speed multiplier, from 1 to 0.")]
    private AnimationCurve outwardSpeedMultiplier = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    public float Radius => Mathf.Max(0.001f, radius);
    public Vector3 Center => transform.position;

    public Vector2 FilterVelocity(Vector3 position, Vector2 velocity)
    {
        Vector2 offset = (Vector2)(position - Center);
        float distance = offset.magnitude;
        if (distance <= 0.00001f) return velocity;
        Vector2 radial = offset / distance;
        float outward = Vector2.Dot(velocity, radial);
        if (outward <= 0f) return velocity;

        float freeRadius = Radius * Mathf.Clamp(freeRadiusFraction, 0f, 0.99f);
        float multiplier = 1f;
        if (distance >= Radius) multiplier = 0f;
        else if (distance > freeRadius)
        {
            float t = (distance - freeRadius) / (Radius - freeRadius);
            multiplier = outwardSpeedMultiplier != null && outwardSpeedMultiplier.length >= 2
                ? Mathf.Clamp01(outwardSpeedMultiplier.Evaluate(t)) : 1f - t;
        }
        return velocity - radial * (outward * (1f - multiplier));
    }

    public Vector3 ContainPosition(Vector3 position)
    {
        Vector2 offset = (Vector2)(position - Center);
        if (offset.sqrMagnitude <= Radius * Radius) return position;
        Vector2 bounded = (Vector2)Center + offset.normalized * Radius;
        return new Vector3(bounded.x, bounded.y, position.z);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Center, Radius);
        Gizmos.color = new Color(0.3f, 1f, 1f, 0.35f);
        Gizmos.DrawWireSphere(Center, Radius * Mathf.Clamp(freeRadiusFraction, 0f, 0.99f));
    }
}
