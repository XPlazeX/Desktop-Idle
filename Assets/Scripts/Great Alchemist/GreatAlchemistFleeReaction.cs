using UnityEngine;

public class GreatAlchemistFleeReaction : GreatAlchemistBehaviour
{
    [SerializeField, Min(0f)] private float waitAfterArrival = 2f;
    [SerializeField, Min(0f)] private float timeout = 30f;
    private Transform destination;
    private float waiting;
    private float elapsed;
    public bool Finished { get; private set; }
    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    internal void Configure(Transform point)
    {
        destination = point;
        waiting = elapsed = 0f;
        Finished = false;
    }

    protected override void StartExecute() => Apply();

    protected override void TickExecute(float deltaTime)
    {
        if (destination == null) { Finish(); return; }
        elapsed += deltaTime;
        if (Controller.HasArrived) waiting += deltaTime;
        else waiting = 0f;
        if ((Controller.HasArrived && waiting >= waitAfterArrival) || (timeout > 0f && elapsed >= timeout))
        {
            Finish();
            return;
        }
        Apply();
    }

    private void Apply()
    {
        if (destination == null) { Finish(); return; }
        MoveTo(destination.position, destination);
        FacePoint(destination.position, destination);
    }

    private void Finish() { Finished = true; Complete(); }
    protected override void StopExecute() => HoldRotation();
}
