using UnityEngine;

public class GreatAlchemistFlyBehaviour : GreatAlchemistBehaviour
{
    [SerializeField] private Transform target;
    [Tooltip("World position, used when no Transform is assigned.")]
    [SerializeField] private Vector3 targetPosition;
    [Tooltip("Disable to keep following a moving target after reaching it.")]
    [SerializeField] private bool finishOnArrival = true;

    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    protected override void StartExecute() => MoveTo(targetPosition, target);

    protected override void TickExecute(float deltaTime)
    {
        if (finishOnArrival && Controller.HasArrived) Complete();
    }
}
