using UnityEngine;

public class GreatAlchemistOrbitBehaviour : GreatAlchemistBehaviour
{
    [SerializeField] private Transform center;
    [SerializeField] private Vector3 centerPosition;
    [SerializeField, Min(0.01f)] private float radius = 2f;
    [Tooltip("Linear speed, limited by the shared speed and acceleration settings.")]
    [SerializeField, Min(0f)] private float speed = 1f;
    [SerializeField] private bool clockwise;

    public override BehaviourChannel Channel => BehaviourChannel.Movement;

    protected override void StartExecute() => Orbit(centerPosition, radius, speed, clockwise, center);
}
