using UnityEngine;

/// <summary>Purely visual beam; no damage, raycasts, or gameplay interactions.</summary>
[DisallowMultipleComponent]
public class GreatAlchemistLaser : MonoBehaviour
{
    [SerializeField] private LineRenderer line;
    [SerializeField] private Transform startPoint;
    [SerializeField] private GameObject startFX;
    [SerializeField] private GameObject endFX;
    [SerializeField, Min(0f)] private float activationDistance = 2f;

    private Transform target;
    private Vector3 targetPosition;
    private bool hasTarget;
    private bool followsTransform;

    public bool IsEmitting { get; private set; }
    public float ActivationDistance => activationDistance;

    private void Awake() => SetVisible(false);

    internal void SetTarget(Vector3 point, Transform targetTransform = null)
    {
        target = targetTransform;
        targetPosition = point;
        followsTransform = targetTransform != null;
        hasTarget = true;
    }

    internal void ClearTarget()
    {
        hasTarget = false;
        target = null;
        followsTransform = false;
        SetVisible(false);
    }

    private void LateUpdate()
    {
        if (followsTransform && target == null) { ClearTarget(); return; }
        if (target != null) targetPosition = target.position;
        if (!hasTarget || line == null || startPoint == null ||
            Vector3.Distance(startPoint.position, targetPosition) > activationDistance)
        {
            SetVisible(false);
            return;
        }

        line.useWorldSpace = true;
        line.loop = false;
        line.positionCount = 2;
        line.SetPosition(0, startPoint.position);
        line.SetPosition(1, targetPosition);
        if (startFX != null) startFX.transform.position = startPoint.position;
        if (endFX != null) endFX.transform.position = targetPosition;
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        IsEmitting = visible;
        if (line != null) line.enabled = visible;
        SetFX(startFX, visible);
        SetFX(endFX, visible);
    }

    private void SetFX(GameObject effect, bool visible)
    {
        // Never deactivate the laser host or an ancestor of it.
        if (effect == null || transform.IsChildOf(effect.transform)) return;
        if (effect.activeSelf != visible) effect.SetActive(visible);
    }

    private void OnDisable() => ClearTarget();
}
