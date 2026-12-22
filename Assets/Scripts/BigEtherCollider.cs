using System;
using UnityEngine;

public enum BECState { Waiting, WaitingForSouls, Accelerating, Colliding }

/// <summary>Accumulates power; releasing a sufficiently long loaded hold collides the pair.</summary>
public class BigEtherCollider : MonoBehaviour
{
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private EtherPreaccelerator etherPreaccelerator;
    [SerializeField] private CollisionProcessor collisionProcessor;
    [SerializeField] private AnimationCurve degradateCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
    [SerializeField, Min(0f)] private float minTimeToBang = 0.3f;
    [SerializeField, Min(1f)] private float startSpeed = 180f;
    [SerializeField, Min(1f)] private float topSpeed = 1200f;
    [SerializeField, InspectorName("Точка появления душ")]
    private SoulRingPoint entryPoint = SoulRingPoint.Upper;
    [SerializeField, InspectorName("Точка столкновения")]
    private SoulRingPoint collisionPoint = SoulRingPoint.Upper;

    private bool _actionPressed;
    private float _timeToBang;
    private bool _resolvingCollision;
    private float _collisionDegreesRemaining;
    private float _collisionTargetPhase;

    public BECState State { get; private set; }
    public SoulPair CurrentPair { get; private set; }
    public float CurrentPower { get; private set; }
    public float AccelerationTime { get; private set; }
    public float EffectiveRange => upgrades != null ? Mathf.Max(0.0001f, upgrades.GetEffectiveRange()) : 1f;
    public bool IsActionPressed => _actionPressed;
    public float OrbitPhase { get; private set; }
    public float PowerProgress => Mathf.Clamp01(CurrentPower / EffectiveRange);
    public float AngularSpeed => Mathf.Max(1f, startSpeed + (topSpeed - startSpeed) * PowerProgress);
    public bool UsesLineRenderer => CurrentPair != null && CurrentPower >= EffectiveRange;
    public SoulRingPoint EntryPoint => entryPoint;
    public SoulRingPoint CollisionPoint => collisionPoint;
    public SoulRingPoint ActiveEntryPoint { get; private set; }
    public SoulRingPoint ActiveCollisionPoint { get; private set; }

    public event Action<SoulPair> SoulsLoaded;
    public event Action<CollisionResult> CollisionOccurred;
    public event Action<BECState> StateChanged;
    public event Action<SoulPair> CollisionPointReached;

    public void Configure(Upgrades upgradeSource, EtherPreaccelerator preaccelerator, CollisionProcessor processor)
    {
        if (upgradeSource == null) throw new ArgumentNullException(nameof(upgradeSource));
        if (preaccelerator == null) throw new ArgumentNullException(nameof(preaccelerator));
        if (processor == null) throw new ArgumentNullException(nameof(processor));
        upgrades = upgradeSource;
        etherPreaccelerator = preaccelerator;
        collisionProcessor = processor;
    }

    // Startup deliberately does not request a pair. First player action starts the loop.
    private void Update() => Tick(Time.deltaTime);

    public void ConfigureOrbit(float initialSpeed, float maximumSpeed)
    {
        startSpeed = Mathf.Max(1f, initialSpeed);
        topSpeed = Mathf.Max(1f, maximumSpeed);
    }

    public void ConfigurePoints(SoulRingPoint entry, SoulRingPoint collision)
    {
        entryPoint = entry;
        collisionPoint = collision;
    }

    public void SetActionPressed(bool pressed)
    {
        if (_actionPressed == pressed) return;
        _actionPressed = pressed;
        if (pressed)
        {
            _timeToBang = 0f;
            if (State == BECState.Waiting && !_resolvingCollision) RequestNextPair();
        }
        else
        {
            // Releasing while waiting is not queued as a future collision.
            if (State == BECState.Accelerating && _timeToBang >= Mathf.Max(0f, minTimeToBang))
                ReleaseCharge();
            _timeToBang = 0f;
        }
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (State == BECState.WaitingForSouls)
        {
            // Retry a rejected request without creating multiple pending demands.
            if (etherPreaccelerator != null) etherPreaccelerator.RequestSouls(ReceivePair);
            return;
        }
        if (State == BECState.Colliding)
        {
            float travel = Mathf.Min(_collisionDegreesRemaining, AngularSpeed * deltaTime);
            OrbitPhase = SoulOrbitMath.Wrap(OrbitPhase + travel);
            _collisionDegreesRemaining -= travel;
            if (_collisionDegreesRemaining <= SoulOrbitMath.ArrivalTolerance)
            {
                OrbitPhase = _collisionTargetPhase;
                FinishCollision();
            }
            return;
        }
        if (State != BECState.Accelerating || upgrades == null) return;

        float previousSpeed = AngularSpeed;
        AccelerationTime += deltaTime;
        CurrentPower += Mathf.Max(0f, upgrades.GetPassiveProduction()) * deltaTime;
        if (_actionPressed)
        {
            CurrentPower += Mathf.Max(0f, upgrades.GetChargeSpeed()) * CalculateEfficiency() * deltaTime;
            _timeToBang += deltaTime;
        }
        OrbitPhase = SoulOrbitMath.Wrap(OrbitPhase + (previousSpeed + AngularSpeed) * 0.5f * deltaTime);
    }

    public float CalculateEfficiency()
    {
        if (upgrades == null) return 1f;
        float range = Mathf.Max(1f, upgrades.GetDegradateRange());
        float t = Mathf.Clamp(CurrentPower / EffectiveRange, 0f, range);
        if (t <= 1f) return 1f;

        float minimum = Mathf.Clamp01(upgrades.GetDegradatedChargeSpeedMultiplier());
        float normalized = (t - 1f) / Mathf.Max(0.0001f, range - 1f);
        float curve = degradateCurve != null ? degradateCurve.Evaluate(normalized) : 1f - normalized;
        return Mathf.Clamp(minimum + (1f - minimum) * curve, minimum, 1f);
    }

    // Retain the original public spelling for existing callers.
    public float CalculateEffectiency() => CalculateEfficiency();

    public double CalculateReward() => CurrentPair != null && collisionProcessor != null
        ? collisionProcessor.CalculateReward(CurrentPair, CurrentPower) : 0d;

    private void ReceivePair(SoulPair pair)
    {
        CurrentPair = pair;
        CurrentPower = 0f;
        AccelerationTime = 0f;
        _timeToBang = 0f;
        OrbitPhase = 0f;
        ActiveEntryPoint = entryPoint;
        SetState(BECState.Accelerating);
        BecEvents.Raise(SoulsLoaded, pair);
    }

    private void ReleaseCharge()
    {
        if (CurrentPair == null || collisionProcessor == null || _resolvingCollision) return;
        ActiveCollisionPoint = collisionPoint;
        _collisionTargetPhase = ActiveEntryPoint == ActiveCollisionPoint ? 0f : 180f;
        if (UsesLineRenderer)
        {
            OrbitPhase = _collisionTargetPhase;
            FinishCollision();
            return;
        }
        _collisionDegreesRemaining = SoulOrbitMath.DistanceToNext(OrbitPhase, _collisionTargetPhase, 360f);
        SetState(BECState.Colliding);
        if (_collisionDegreesRemaining == 0f)
        {
            OrbitPhase = _collisionTargetPhase;
            FinishCollision();
        }
    }

    private void FinishCollision()
    {
        if (CurrentPair == null || _resolvingCollision) return;
        _resolvingCollision = true;
        SoulPair pair = CurrentPair;
        float power = CurrentPower;
        BecEvents.Raise(CollisionPointReached, pair);
        CurrentPair = null;
        CurrentPower = 0f;
        AccelerationTime = 0f;
        _timeToBang = 0f;
        SetState(BECState.Waiting);
        try
        {
            CollisionResult result = collisionProcessor.ProcessCollision(pair, power);
            BecEvents.Raise(CollisionOccurred, result);
        }
        finally
        {
            _resolvingCollision = false;
            RequestNextPair();
        }
    }

    private void RequestNextPair()
    {
        if (CurrentPair != null) return;
        SetState(BECState.WaitingForSouls);
        if (etherPreaccelerator != null) etherPreaccelerator.RequestSouls(ReceivePair);
    }

    private void OnDestroy()
    {
        if (etherPreaccelerator != null) etherPreaccelerator.CancelRequest(ReceivePair);
    }

    private void SetState(BECState state)
    {
        if (State == state) return;
        State = state;
        BecEvents.Raise(StateChanged, state);
    }
}
