using UnityEngine;

public class GreatAlchemistFaceBehaviour : GreatAlchemistBehaviour
{
    public enum Facing { WorldDirection, WorldPoint, Target }

    [SerializeField] private Facing facing = Facing.WorldDirection;
    [SerializeField] private Vector2 direction = Vector2.up;
    [SerializeField] private Vector3 worldPoint;
    [SerializeField] private Transform target;
    [Tooltip("Disable to keep looking at a target while moving.")]
    [SerializeField] private bool finishWhenAligned;

    public override BehaviourChannel Channel => BehaviourChannel.Rotation;

    protected override void StartExecute()
    {
        switch (facing)
        {
            case Facing.WorldDirection: FaceDirection(direction); break;
            case Facing.WorldPoint: FacePoint(worldPoint); break;
            case Facing.Target:
                if (target != null) FacePoint(target.position, target);
                else { HoldRotation(); Complete(); }
                break;
        }
    }

    protected override void TickExecute(float deltaTime)
    {
        if (facing == Facing.Target && target == null) { HoldRotation(); Complete(); }
        else if (finishWhenAligned && Controller.HasFinishedTurning) Complete();
    }
}
