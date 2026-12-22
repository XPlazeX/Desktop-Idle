using UnityEngine;

/// <summary>Two independent behaviour channels and the shared XY flight motor.</summary>
[DisallowMultipleComponent]
public class GreatAlchemistController : MonoBehaviour
{
    public enum MovementMode { Hold, Drift, FlyTo, Orbit }
    public enum RotationMode { Hold, Direction, LookAt }

    [Header("Alchemist")]
    [SerializeField] private Transform rootTransform;
    [SerializeField] private GreatAlchemistBehaviour initialMovement;
    [SerializeField] private GreatAlchemistBehaviour initialRotation;
    [SerializeField] private GreatAlchemistLaser laser;
    [SerializeField] private GreatAlchemistMessage message;

    [Header("Movement (world units, XY plane)")]
    [SerializeField, Min(0f)] private float maxSpeed = 2f;
    [SerializeField, Min(0.001f)] private float acceleration = 1f;
    [SerializeField, Min(0.001f)] private float brakingAcceleration = 1.5f;
    [SerializeField, Min(0.001f)] private float arrivalDistance = 0.025f;
    [SerializeField, Min(0.001f)] private float orbitCorrection = 2f;

    [Header("Rotation")]
    [SerializeField, Min(0f)] private float rotationSpeed = 90f;
    [Tooltip("Local forward axis of the artwork: 90 = up, 0 = right.")]
    [SerializeField] private float forwardAngle = 90f;
    [SerializeField, Min(0.01f)] private float angleTolerance = 0.5f;

    private GreatAlchemistBehaviour movementBehaviour;
    private GreatAlchemistBehaviour rotationBehaviour;
    private Transform movementTarget;
    private Transform lookTarget;
    private Vector3 targetPosition;
    private Vector3 lookPosition;
    private Vector3 lookDirection;
    private Vector3 driftVelocity;
    private float orbitRadius;
    private float orbitSpeed;
    private bool clockwise;
    private bool started;

    public Transform RootTransform => rootTransform != null ? rootTransform : transform;
    public GreatAlchemistBehaviour ActiveMovement => movementBehaviour;
    public GreatAlchemistBehaviour ActiveRotation => rotationBehaviour;
    public MovementMode MovementState { get; private set; }
    public RotationMode RotationState { get; private set; }
    public Vector3 Velocity { get; private set; }
    public Vector3 CurrentAcceleration { get; private set; }
    public float AngularVelocity { get; private set; }
    public bool HasArrived => MovementState == MovementMode.FlyTo &&
        Planar((movementTarget != null ? movementTarget.position : targetPosition) - RootTransform.position).sqrMagnitude
        <= arrivalDistance * arrivalDistance && Velocity.sqrMagnitude <= 0.0001f;
    public bool HasFinishedTurning
    {
        get
        {
            if (RotationState == RotationMode.Hold) return true;
            Vector3 direction = GetLookDirection();
            if (direction.sqrMagnitude < 0.000001f) return true;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - forwardAngle;
            return Mathf.Abs(Mathf.DeltaAngle(RootTransform.eulerAngles.z, angle)) <= angleTolerance;
        }
    }
    protected GreatAlchemistLaser Laser => laser;
    internal GreatAlchemistLaser ServiceLaser => laser;

    protected virtual void Awake()
    {
        if (rootTransform == null) rootTransform = transform;
        foreach (GreatAlchemistBehaviour behaviour in GetComponentsInChildren<GreatAlchemistBehaviour>(true))
            if (behaviour.GetComponentInParent<GreatAlchemistController>() == this)
                behaviour.enabled = false;
    }

    protected virtual void Start()
    {
        started = true;
        StartInitialBehaviours();
    }

    protected virtual void OnEnable()
    {
        if (started) StartInitialBehaviours();
    }

    private void StartInitialBehaviours()
    {
        ChangeMovementBehaviour(initialMovement);
        ChangeRotationBehaviour(initialRotation);
    }

    protected virtual void Update()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>Override in a scene controller to select states from scene conditions.</summary>
    protected virtual void EvaluateBehaviour() { }

    /// <summary>Protected so derived controllers/checks can use a deterministic timestep.</summary>
    protected void Tick(float deltaTime)
    {
        if (deltaTime <= 0f) return;
        deltaTime = Mathf.Min(deltaTime, 0.5f);
        EvaluateBehaviour();
        TickBehaviour(ref movementBehaviour, deltaTime);
        TickBehaviour(ref rotationBehaviour, deltaTime);

        // Short steps keep acceleration and orbit steering stable after a long frame.
        float remaining = deltaTime;
        Vector3 previousVelocity = Velocity;
        while (remaining > 0f)
        {
            float step = Mathf.Min(remaining, 1f / 60f);
            TickMovement(step);
            TickRotation(step);
            remaining = Mathf.Max(0f, remaining - step);
        }
        CurrentAcceleration = (Velocity - previousVelocity) / deltaTime;
    }

    private void TickBehaviour(ref GreatAlchemistBehaviour active, float deltaTime)
    {
        GreatAlchemistBehaviour current = active;
        if (current == null)
        {
            if (!ReferenceEquals(current, null)) ChangeBehaviour(current.Channel, null);
            return;
        }
        if (!current.isActiveAndEnabled)
        {
            ChangeBehaviour(current.Channel, null);
            return;
        }
        current.ExecuteTick(deltaTime);
        if (active != current || !current.IsComplete) return;
        if (!ChangeBehaviour(current.Channel, current.NextBehaviour)) ChangeBehaviour(current.Channel, null);
    }

    protected bool ChangeMovementBehaviour(GreatAlchemistBehaviour next)
    {
        return ChangeBehaviour(GreatAlchemistBehaviour.BehaviourChannel.Movement, next);
    }

    protected bool ChangeRotationBehaviour(GreatAlchemistBehaviour next)
    {
        return ChangeBehaviour(GreatAlchemistBehaviour.BehaviourChannel.Rotation, next);
    }

    private bool ChangeBehaviour(GreatAlchemistBehaviour.BehaviourChannel channel, GreatAlchemistBehaviour next)
    {
        if (next != null && (next.Channel != channel || !next.CanBind(this)))
        {
            UnityEngine.Debug.LogWarning("Alchemist state has the wrong channel, root, owner, or an inactive GameObject.", next);
            return false;
        }
        GreatAlchemistBehaviour current = channel == GreatAlchemistBehaviour.BehaviourChannel.Movement
            ? movementBehaviour : rotationBehaviour;
        if (ReferenceEquals(current, next) && (next == null || !next.IsComplete)) return false;
        if (current != null) current.EndExecute();

        if (channel == GreatAlchemistBehaviour.BehaviourChannel.Movement)
        {
            movementBehaviour = next;
            HoldPosition();
        }
        else
        {
            rotationBehaviour = next;
            HoldRotation();
        }
        if (next != null) next.BeginExecute(this);
        return true;
    }

    protected virtual void OnDisable()
    {
        ChangeMovementBehaviour(null);
        ChangeRotationBehaviour(null);
        HoldPosition();
        HoldRotation();
        Velocity = CurrentAcceleration = Vector3.zero;
        AngularVelocity = 0f;
        if (laser != null) laser.ClearTarget();
        HideMessage();
    }

    /// <summary>A new message replaces the old message and restarts its timer.</summary>
    public void ShowMessage(string text, float duration = 3f)
    {
        if (isActiveAndEnabled && message != null) message.ShowMessage(text, duration);
    }

    public void HideMessage()
    {
        if (message != null) message.HideMessage();
    }

    public void QueueMessage(string text, float duration = 3f)
    {
        if (isActiveAndEnabled && message != null) message.QueueMessage(text, duration);
    }

    protected void HoldPosition()
    {
        MovementState = MovementMode.Hold;
        movementTarget = null;
    }

    /// <summary>Zero damping: preserve current world velocity, or steer to a specified drift.</summary>
    protected void Drift(Vector3? desiredVelocity = null)
    {
        MovementState = MovementMode.Drift;
        movementTarget = null;
        driftVelocity = Vector3.ClampMagnitude(Planar(desiredVelocity ?? Velocity), maxSpeed);
    }

    protected void MoveTo(Vector3 position, Transform target = null)
    {
        MovementState = MovementMode.FlyTo;
        targetPosition = position;
        movementTarget = target;
    }

    protected void Orbit(Vector3 center, float radius, float speed, bool orbitClockwise, Transform target = null)
    {
        MovementState = MovementMode.Orbit;
        targetPosition = center;
        movementTarget = target;
        orbitRadius = Mathf.Max(0.01f, radius);
        orbitSpeed = Mathf.Max(0f, speed);
        clockwise = orbitClockwise;
    }

    protected void HoldRotation()
    {
        RotationState = RotationMode.Hold;
        lookTarget = null;
        AngularVelocity = 0f;
    }

    protected void FaceDirection(Vector3 worldDirection)
    {
        lookDirection = Planar(worldDirection);
        lookTarget = null;
        RotationState = RotationMode.Direction;
    }

    protected void FacePoint(Vector3 position, Transform target = null)
    {
        lookPosition = position;
        lookTarget = target;
        RotationState = RotationMode.LookAt;
    }

    protected void SetLaserTarget(Vector3 position, Transform target = null)
    {
        if (laser != null) laser.SetTarget(position, target);
    }

    protected void ClearLaserTarget()
    {
        if (laser != null) laser.ClearTarget();
    }

    protected void SetTool(GreatAlchemistToggle tool, bool active)
    {
        if (tool == null) return;
        if (active) tool.Enable(); else tool.Disable();
    }

    // Only behaviour components in this assembly use these bridges; scene-facing API stays protected.
    internal void CommandHold() => HoldPosition();
    internal void CommandDrift(Vector3? velocity) => Drift(velocity);
    internal void CommandMove(Vector3 position, Transform target) => MoveTo(position, target);
    internal void CommandOrbit(Vector3 center, float radius, float speed, bool reverse, Transform target)
        => Orbit(center, radius, speed, reverse, target);
    internal void CommandDirection(Vector3 direction) => FaceDirection(direction);
    internal void CommandLookAt(Vector3 point, Transform target) => FacePoint(point, target);
    internal void CommandHoldRotation() => HoldRotation();
    internal void CommandLaser(Vector3 point, Transform target) => SetLaserTarget(point, target);
    internal void CommandClearLaser() => ClearLaserTarget();
    internal void CommandTool(GreatAlchemistToggle tool, bool active) => SetTool(tool, active);

    private void TickMovement(float deltaTime)
    {
        if (movementTarget != null) targetPosition = movementTarget.position;
        Vector3 position = RootTransform.position;
        Vector3 offset = Planar(targetPosition - position);
        Vector3 desiredVelocity = Vector3.zero;
        float changeRate = Mathf.Max(0.001f, brakingAcceleration);

        switch (MovementState)
        {
            case MovementMode.Drift:
                desiredVelocity = driftVelocity;
                changeRate = Mathf.Max(0.001f, acceleration);
                break;
            case MovementMode.FlyTo:
                float distance = offset.magnitude;
                float travel = Mathf.Max(0f, distance - arrivalDistance * 0.5f);
                float brakeStep = changeRate * deltaTime;
                float speed = Mathf.Min(maxSpeed, Mathf.Sqrt(brakeStep * brakeStep + 2f * changeRate * travel) - brakeStep);
                desiredVelocity = distance > 0.00001f ? offset * (speed / distance) : Vector3.zero;
                if (desiredVelocity.magnitude > Velocity.magnitude) changeRate = Mathf.Max(0.001f, acceleration);
                break;
            case MovementMode.Orbit:
                float radius = offset.magnitude;
                Vector3 outward = radius > 0.00001f ? -offset / radius : Vector3.right;
                Vector3 tangent = new Vector3(-outward.y, outward.x, 0f) * (clockwise ? -1f : 1f);
                // Leave acceleration headroom for acquiring the orbit and radial correction.
                float tangentSpeed = Mathf.Min(orbitSpeed, Mathf.Sqrt(Mathf.Max(0.001f, acceleration) * orbitRadius) * 0.8f);
                desiredVelocity = tangent * tangentSpeed + outward * ((orbitRadius - radius) * orbitCorrection);
                changeRate = Mathf.Max(0.001f, acceleration);
                break;
        }

        desiredVelocity = Vector3.ClampMagnitude(desiredVelocity, Mathf.Max(0f, maxSpeed));
        Velocity = Vector3.MoveTowards(Velocity, desiredVelocity, changeRate * deltaTime);
        RootTransform.position = position + Velocity * deltaTime;
    }

    private void TickRotation(float deltaTime)
    {
        if (RotationState == RotationMode.Hold) return;
        if (lookTarget != null) lookPosition = lookTarget.position;
        Vector3 direction = GetLookDirection();
        if (direction.sqrMagnitude < 0.000001f)
        {
            AngularVelocity = 0f;
            return;
        }
        float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - forwardAngle;
        float previous = RootTransform.eulerAngles.z;
        float angle = Mathf.MoveTowardsAngle(previous, targetAngle, rotationSpeed * deltaTime);
        RootTransform.rotation = Quaternion.Euler(0f, 0f, angle);
        AngularVelocity = Mathf.DeltaAngle(previous, angle) / deltaTime;
    }

    private Vector3 GetLookDirection() => RotationState == RotationMode.LookAt
        ? Planar((lookTarget != null ? lookTarget.position : lookPosition) - RootTransform.position) : lookDirection;

    private static Vector3 Planar(Vector3 vector) => new Vector3(vector.x, vector.y, 0f);
}
