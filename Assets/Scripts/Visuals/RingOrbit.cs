using UnityEngine;

/// <summary>2D orbit geometry; no physics, colliders, or logical timing.</summary>
public class RingOrbit : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float radius = 1.15f;
    [SerializeField] private Color color = new Color(0.25f, 0.75f, 0.8f, 0.45f);
    [SerializeField, Min(0.001f)] private float lineWidth = 0.025f;
    [SerializeField, Range(24, 256)] private int segments = 96;
    [SerializeField] private bool showTrack = true;
    private LineRenderer _track;
    private Material _material;

    public float Radius => radius;

    public void Configure(float ringRadius, Color ringColor, float width = 0.025f)
    {
        radius = Mathf.Max(0.01f, ringRadius);
        color = ringColor;
        lineWidth = Mathf.Max(0.001f, width);
        if (Application.isPlaying) RefreshTrack();
    }

    public Vector3 PointAtAngle(float degrees, float radiusScale = 1f)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return transform.TransformPoint(new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * (radius * radiusScale));
    }

    public float AngleAtPosition(Vector3 worldPosition)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
    }

    public Vector3 VelocityAtAngle(float degrees, float angularSpeed)
    {
        float radians = degrees * Mathf.Deg2Rad;
        Vector3 localVelocity = new Vector3(-Mathf.Sin(radians), Mathf.Cos(radians), 0f) *
            (radius * angularSpeed * Mathf.Deg2Rad);
        return transform.TransformVector(localVelocity);
    }

    public LineRenderer CreateLine(string lineName, Color lineColor, float width, int sortingOrder)
    {
        if (_material == null) _material = SoulVisualUtility.CreateLineMaterial();
        var child = new GameObject(lineName);
        child.transform.SetParent(transform, false);
        var line = child.AddComponent<LineRenderer>();
        line.sharedMaterial = _material;
        line.useWorldSpace = true;
        line.loop = true;
        line.widthMultiplier = width;
        line.startColor = line.endColor = lineColor;
        line.sortingOrder = sortingOrder;
        line.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        UpdateLine(line);
        return line;
    }

    public void UpdateLine(LineRenderer line, float radiusScale = 1f)
    {
        if (line == null) return;
        int count = Mathf.Clamp(segments, 24, 256);
        line.positionCount = count;
        for (int i = 0; i < count; i++) line.SetPosition(i, PointAtAngle(i * 360f / count, radiusScale));
    }

    private void Awake() => RefreshTrack();
    private void LateUpdate()
    {
        if (_track == null) RefreshTrack();
        _track.enabled = showTrack;
        if (showTrack) UpdateLine(_track);
    }

    private void RefreshTrack()
    {
        if (_track == null) _track = CreateLine("Orbit track", color, lineWidth, 0);
        _track.widthMultiplier = lineWidth;
        _track.startColor = _track.endColor = color;
        _track.enabled = showTrack;
        UpdateLine(_track);
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }
}
