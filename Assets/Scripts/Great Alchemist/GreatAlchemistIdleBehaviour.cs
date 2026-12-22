using UnityEngine;

public class GreatAlchemistIdleBehaviour : GreatAlchemistBehaviour
{
    [SerializeField] private bool drift;
    [SerializeField] private bool preserveVelocity = true;
    [SerializeField] private Vector2 driftVelocity = new Vector2(0.1f, 0f);

    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    protected override void StartExecute()
    {
        if (drift) Drift(preserveVelocity ? (Vector3?)null : (Vector3)driftVelocity);
        else HoldPosition();
    }
}
