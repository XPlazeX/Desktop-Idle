using UnityEngine;

/// <summary>Its request survives interruptions, including elapsed service time and the spoken-message flag.</summary>
public class GreatAlchemistServiceReaction : GreatAlchemistBehaviour
{
    internal sealed class Request
    {
        public Transform Target;
        public float Distance;
        public float Duration;
        public string Message;
        public float MessageDuration;
        public float ServiceTime;
        public float ActiveTime;
        public bool MessageShown;
        public bool Finished;
    }

    [SerializeField, Min(0f)] private float timeout = 60f;
    private Request request;
    private Vector3 approachDirection;
    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    internal void Configure(Request next) => request = next;

    protected override void StartExecute()
    {
        if (request == null || request.Target == null) { Finish(); return; }
        if (Controller.ServiceLaser == null || !Controller.ServiceLaser.isActiveAndEnabled)
        {
            UnityEngine.Debug.LogWarning("Alchemist service skipped: assign an active laser to the controller.", this);
            Finish();
            return;
        }
        approachDirection = RootTransform.position - request.Target.position;
        approachDirection.z = 0f;
        approachDirection = approachDirection.sqrMagnitude > 0.000001f ? approachDirection.normalized : Vector3.right;
        ApplyTarget();
    }

    protected override void TickExecute(float deltaTime)
    {
        if (request == null || request.Target == null) { Finish(); return; }
        request.ActiveTime += deltaTime;
        ApplyTarget();
        GreatAlchemistLaser laser = Controller.ServiceLaser;
        if (laser != null && laser.IsEmitting)
        {
            if (!request.MessageShown)
            {
                request.MessageShown = true;
                Controller.QueueMessage(request.Message, request.MessageDuration);
            }
            request.ServiceTime += deltaTime;
        }
        if (request.ServiceTime >= request.Duration || (timeout > 0f && request.ActiveTime >= timeout)) Finish();
    }

    private void ApplyTarget()
    {
        MoveTo(request.Target.position + approachDirection * request.Distance);
        FacePoint(request.Target.position, request.Target);
        SetLaserTarget(request.Target.position, request.Target);
    }

    private void Finish()
    {
        if (request != null)
        {
            // A missing/destroyed work point must not discard a soul-unlock line.
            if (!request.MessageShown) Controller.QueueMessage(request.Message, request.MessageDuration);
            request.MessageShown = true;
            request.Finished = true;
        }
        Complete();
    }

    protected override void StopExecute()
    {
        ClearLaserTarget();
        HoldRotation();
    }
}
