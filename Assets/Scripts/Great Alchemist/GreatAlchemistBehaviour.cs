using UnityEngine;

/// <summary>Attach states to active child objects. The controller alone ticks the selected states.</summary>
public abstract class GreatAlchemistBehaviour : MonoBehaviour
{
    public enum BehaviourChannel { Movement, Rotation }

    [SerializeField] private Transform rootTransform;
    [Tooltip("Optional next state in the same channel. Empty means stop this channel.")]
    [SerializeField] private GreatAlchemistBehaviour nextBehaviour;
    [Tooltip("0 = no time limit. Fly/turn states may also finish on arrival.")]
    [SerializeField, Min(0f)] private float duration;
    [SerializeField] private GreatAlchemistToggle[] enableOnStart;
    [SerializeField] private GreatAlchemistToggle[] disableOnStop;

    protected GreatAlchemistController Controller { get; private set; }
    protected Transform RootTransform => rootTransform != null ? rootTransform : Controller.RootTransform;
    protected float ElapsedTime { get; private set; }
    public abstract BehaviourChannel Channel { get; }
    public GreatAlchemistBehaviour NextBehaviour => nextBehaviour;
    public bool IsExecuting { get; private set; }
    public bool IsComplete { get; private set; }

    internal bool CanBind(GreatAlchemistController controller)
    {
        return gameObject.activeInHierarchy && (Controller == null || Controller == controller) &&
            (rootTransform == null || rootTransform == controller.RootTransform);
    }

    internal void BeginExecute(GreatAlchemistController controller)
    {
        Controller = controller;
        ElapsedTime = 0f;
        IsComplete = false;
        IsExecuting = true;
        enabled = true;
        if (enableOnStart != null)
            foreach (GreatAlchemistToggle tool in enableOnStart) SetTool(tool, true);
        StartExecute();
    }

    internal void ExecuteTick(float deltaTime)
    {
        if (!IsExecuting || IsComplete) return;
        ElapsedTime += deltaTime;
        TickExecute(deltaTime);
        if (duration > 0f && ElapsedTime >= duration) Complete();
    }

    internal void EndExecute()
    {
        if (!IsExecuting) return;
        IsExecuting = false;
        StopExecute();
        if (disableOnStop != null)
            foreach (GreatAlchemistToggle tool in disableOnStop) SetTool(tool, false);
        enabled = false;
    }

    protected virtual void StartExecute() { }
    protected virtual void TickExecute(float deltaTime) { }
    protected virtual void StopExecute() { }
    protected virtual void OnDisable()
    {
        if (IsExecuting) EndExecute();
    }
    protected void Complete() => IsComplete = true;
    protected void HoldPosition() => Controller.CommandHold();
    protected void Drift(Vector3? velocity = null) => Controller.CommandDrift(velocity);
    protected void MoveTo(Vector3 point, Transform target = null) => Controller.CommandMove(point, target);
    protected void Orbit(Vector3 center, float radius, float speed, bool clockwise, Transform target = null)
        => Controller.CommandOrbit(center, radius, speed, clockwise, target);
    protected void FaceDirection(Vector3 direction) => Controller.CommandDirection(direction);
    protected void FacePoint(Vector3 point, Transform target = null) => Controller.CommandLookAt(point, target);
    protected void HoldRotation() => Controller.CommandHoldRotation();
    protected void SetLaserTarget(Vector3 point, Transform target = null) => Controller.CommandLaser(point, target);
    protected void ClearLaserTarget() => Controller.CommandClearLaser();
    protected void SetTool(GreatAlchemistToggle tool, bool active) => Controller.CommandTool(tool, active);
    protected void ShowMessage(string text, float seconds = 3f) => Controller.ShowMessage(text, seconds);
}
