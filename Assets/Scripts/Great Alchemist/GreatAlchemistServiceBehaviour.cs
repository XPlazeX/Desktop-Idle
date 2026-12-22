using UnityEngine;

/// <summary>Approach a work point, then spend time servicing it while the beam is in range.</summary>
public class GreatAlchemistServiceBehaviour : GreatAlchemistBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetPosition;
    [Tooltip("Choose less than the laser activation distance, allowing for its start offset.")]
    [SerializeField, Min(0f)] private float workingDistance = 1f;
    [Tooltip("0 = service indefinitely. Counts only time when the beam is visible.")]
    [SerializeField, Min(0f)] private float serviceDuration = 4f;
    [SerializeField, TextArea] private string serviceMessage;
    [SerializeField, Min(0f)] private float messageDuration = 3f;

    private Vector3 approachDirection;
    private float serviceTime;
    private bool followsTransform;
    private bool messageShown;

    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    protected override void StartExecute()
    {
        serviceTime = 0f;
        messageShown = false;
        followsTransform = target != null;
        Vector3 point = target != null ? target.position : targetPosition;
        approachDirection = RootTransform.position - point;
        approachDirection.z = 0f;
        approachDirection = approachDirection.sqrMagnitude > 0.000001f ? approachDirection.normalized : Vector3.right;
        if (Controller.ServiceLaser == null || !Controller.ServiceLaser.isActiveAndEnabled)
        {
            UnityEngine.Debug.LogWarning("Assign an active GreatAlchemistLaser before using the service state.", this);
            Complete();
            return;
        }
        UpdateTarget(point);
    }

    protected override void TickExecute(float deltaTime)
    {
        if (followsTransform && target == null) { Complete(); return; }
        UpdateTarget(target != null ? target.position : targetPosition);
        if (Controller.ServiceLaser == null || !Controller.ServiceLaser.IsEmitting) return;
        if (!messageShown)
        {
            messageShown = true;
            if (!string.IsNullOrEmpty(serviceMessage)) ShowMessage(serviceMessage, messageDuration);
        }
        serviceTime += deltaTime;
        if (serviceDuration > 0f && serviceTime >= serviceDuration) Complete();
    }

    private void UpdateTarget(Vector3 point)
    {
        MoveTo(point + approachDirection * workingDistance);
        SetLaserTarget(point, target);
    }

    protected override void StopExecute() => ClearLaserTarget();
}
