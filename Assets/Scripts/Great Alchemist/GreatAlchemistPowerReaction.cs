using UnityEngine;

public class GreatAlchemistPowerReaction : GreatAlchemistBehaviour
{
    private Transform watchPoint;
    private Transform retreatPoint;
    private bool retreat;
    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    internal void Configure(Transform watch, Transform destination, bool shouldRetreat)
    {
        watchPoint = watch;
        retreatPoint = destination;
        retreat = shouldRetreat;
    }

    protected override void StartExecute() => Apply();
    protected override void TickExecute(float deltaTime) => Apply();

    private void Apply()
    {
        if (retreat && retreatPoint != null) MoveTo(retreatPoint.position, retreatPoint);
        else HoldPosition();
        if (watchPoint != null) FacePoint(watchPoint.position, watchPoint);
        else HoldRotation();
    }

    protected override void StopExecute() => HoldRotation();
}
