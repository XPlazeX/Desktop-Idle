using System;
using UnityEngine;

/// <summary>A weighted ambient program. Restarting after a reaction selects a fresh action.</summary>
public class GreatAlchemistPassiveBehaviour : GreatAlchemistBehaviour
{
    public enum ActionKind { Idle, Fly, Service, Orbit, Speak, Face }

    [Serializable]
    public class WeightedAction
    {
        public ActionKind action;
        [Min(0f)] public float weight = 1f;
        [Tooltip("Optional fixed target. Otherwise a random point is used.")]
        public Transform target;
        [Min(0f)] public float serviceDistance = 1f;
        [Min(0.01f)] public float orbitRadius = 2f;
        [Min(0f)] public float orbitSpeed = 1f;
        public bool clockwise;
        [Tooltip("Face action: choose a random direction instead of a scene point.")]
        public bool randomDirection;
        public bool drift;
    }

    [SerializeField] private GreatAlchemistPoints points;
    [SerializeField] private Vector2 durationRange = new Vector2(10f, 60f);
    [SerializeField, Range(0f, 1f)] private float messageChance = 0.5f;
    [SerializeField] private GreatAlchemistMessagePool messages = new GreatAlchemistMessagePool();
    [SerializeField] private WeightedAction[] actions =
    {
        new WeightedAction { action = ActionKind.Idle },
        new WeightedAction { action = ActionKind.Fly },
        new WeightedAction { action = ActionKind.Service },
        new WeightedAction { action = ActionKind.Orbit },
        new WeightedAction { action = ActionKind.Speak },
        new WeightedAction { action = ActionKind.Face, randomDirection = true }
    };

    private WeightedAction current;
    private Transform target;
    private Vector3 approachDirection;
    private float remaining;

    public override BehaviourChannel Channel => BehaviourChannel.Movement;
    public ActionKind CurrentAction => current != null ? current.action : ActionKind.Idle;
    public float RemainingActionTime => remaining;
    internal void ConfigurePoints(GreatAlchemistPoints container)
    {
        if (container != null) points = container;
    }

    protected override void StartExecute() => SelectAction();

    protected override void TickExecute(float deltaTime)
    {
        remaining -= deltaTime;
        if (remaining <= 0f) SelectAction();
        if (current == null) return;
        if (NeedsTarget(current) && target == null)
        {
            SelectAction();
            return;
        }
        ApplyAction();
    }

    private bool IsAvailable(WeightedAction action)
    {
        if (action == null) return false;
        if (action.action == ActionKind.Service &&
            (Controller.ServiceLaser == null || !Controller.ServiceLaser.isActiveAndEnabled)) return false;
        if (!NeedsTarget(action)) return true;
        if (action.target != null) return true;
        if (points == null) return false;
        return action.action == ActionKind.Service ? points.HasServicePoints : points.HasMovementPoints;
    }

    private static bool NeedsTarget(WeightedAction action) => action.action == ActionKind.Fly ||
        action.action == ActionKind.Service || action.action == ActionKind.Orbit ||
        (action.action == ActionKind.Face && !action.randomDirection);

    private void SelectAction()
    {
        ClearLaserTarget();
        HoldPosition();
        HoldRotation();
        target = null;
        current = null;
        float minimum = Mathf.Max(0.01f, Mathf.Min(durationRange.x, durationRange.y));
        float maximum = Mathf.Max(minimum, Mathf.Max(durationRange.x, durationRange.y));
        remaining = UnityEngine.Random.Range(minimum, maximum);
        if (actions == null || actions.Length == 0) return;
        var weights = new float[actions.Length];
        for (int i = 0; i < actions.Length; i++) weights[i] = IsAvailable(actions[i]) ? actions[i].weight : 0f;
        int selected = GreatAlchemistBecRules.PickWeighted(weights, UnityEngine.Random.value);
        if (selected < 0) return;
        current = actions[selected];
        target = current.target;
        if (NeedsTarget(current) && target == null)
        {
            if (current.action == ActionKind.Service) points.TryServicePoint(out target);
            else points.TryMovementPoint(out target);
        }
        if (target != null)
        {
            approachDirection = RootTransform.position - target.position;
            approachDirection.z = 0f;
            approachDirection = approachDirection.sqrMagnitude > 0.000001f ? approachDirection.normalized : Vector3.right;
        }
        if (current.action == ActionKind.Speak && UnityEngine.Random.value < messageChance &&
            messages != null && messages.TryNext(out string text)) Controller.QueueMessage(text, messages.Duration);
        if (current.action == ActionKind.Face && current.randomDirection)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            FaceDirection(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
        }
        if (current.action == ActionKind.Idle && current.drift) Drift();
        ApplyAction();
    }

    private void ApplyAction()
    {
        switch (current.action)
        {
            case ActionKind.Fly:
                if (target == null) return;
                MoveTo(target.position, target);
                FacePoint(target.position, target);
                break;
            case ActionKind.Service:
                if (target == null) return;
                MoveTo(target.position + approachDirection * current.serviceDistance);
                FacePoint(target.position, target);
                SetLaserTarget(target.position, target);
                break;
            case ActionKind.Orbit:
                if (target == null) return;
                Orbit(target.position, current.orbitRadius, current.orbitSpeed, current.clockwise, target);
                FacePoint(target.position, target);
                break;
            case ActionKind.Face:
                if (!current.randomDirection && target != null) FacePoint(target.position, target);
                break;
        }
    }

    protected override void StopExecute()
    {
        ClearLaserTarget();
        HoldRotation();
    }
}
