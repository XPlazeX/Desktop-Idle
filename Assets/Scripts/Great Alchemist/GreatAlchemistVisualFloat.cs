using UnityEngine;

/// <summary>Small visual-only XY drift and Z tilt around the original local pose.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-10)]
public class GreatAlchemistVisualFloat : MonoBehaviour
{
    [Header("Position (local units)")]
    [SerializeField] private Vector2 positionAmplitude = new Vector2(0.04f, 0.07f);
    [Tooltip("Cycles per second for each axis.")]
    [SerializeField] private Vector2 positionFrequency = new Vector2(0.14f, 0.19f);

    [Header("Tilt")]
    [SerializeField, Min(0f)] private float rotationAmplitude = 1.5f;
    [SerializeField, Min(0f)] private float rotationFrequency = 0.12f;
    [SerializeField] private bool useUnscaledTime;

    private Vector3 basePosition;
    private Quaternion baseRotation;
    private Vector3 phase;
    private double startTime;
    private bool hasBasePose;

    private double CurrentTime => useUnscaledTime ? Time.unscaledTimeAsDouble : Time.timeAsDouble;

    private void OnEnable()
    {
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
        phase = new Vector3(Random.Range(0f, Mathf.PI * 2f), Random.Range(0f, Mathf.PI * 2f),
            Random.Range(0f, Mathf.PI * 2f));
        startTime = CurrentTime;
        hasBasePose = true;
    }

    private void LateUpdate()
    {
        double elapsed = CurrentTime - startTime;
        // Ease into a random phase without jumping when the component is enabled.
        float blend = Mathf.SmoothStep(0f, 1f, (float)(elapsed / 0.5d));
        Vector3 offset = new Vector3(
            Wave(elapsed, positionFrequency.x, phase.x) * positionAmplitude.x,
            Wave(elapsed, positionFrequency.y, phase.y) * positionAmplitude.y, 0f);
        float tilt = Wave(elapsed, rotationFrequency, phase.z) * rotationAmplitude;
        transform.localPosition = basePosition + offset * blend;
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, tilt * blend);
    }

    private static float Wave(double time, float frequency, float phaseOffset)
    {
        // Incommensurate frequencies prevent a short, obviously repeating loop.
        // Reduce angles before converting to float to retain precision in long sessions.
        double angle = time * frequency * (System.Math.PI * 2d);
        float first = (float)((angle + phaseOffset) % (System.Math.PI * 2d));
        float second = (float)((angle * 1.61803398875d + phaseOffset * 0.83d) % (System.Math.PI * 2d));
        return Mathf.Sin(first) * 0.65f + Mathf.Cos(second) * 0.35f;
    }

    private void OnDisable()
    {
        if (!hasBasePose) return;
        transform.localPosition = basePosition;
        transform.localRotation = baseRotation;
        hasBasePose = false;
    }
}
