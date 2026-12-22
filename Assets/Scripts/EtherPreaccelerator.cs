using System;
using UnityEngine;

public enum PreacceleratorState { Empty, WaitingForSouls, Accelerating, Ready, AligningForTransfer }

/// <summary>A one-pair buffer. Starts on demand, then refills after every handoff.</summary>
public class EtherPreaccelerator : MonoBehaviour
{
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private SoulReactor soulReactor;
    [SerializeField] private SoulRingPoint transferExitPoint = SoulRingPoint.Lower;
    [SerializeField, Min(1f)] private float startSpeed = 30f;
    [SerializeField, Min(1f)] private float topSpeed = 420f;

    private Action<SoulPair> _receiver;
    private float _preparationDuration;
    private float _lastTimeToReady;
    private bool _refillEnabled;
    private bool _requestedFromReactor;
    private float _transferDegreesRemaining;
    private float _transferTargetPhase;

    public PreacceleratorState State { get; private set; }
    public SoulPair CurrentPair { get; private set; }
    public bool HasPendingRequest => _receiver != null;
    public float OrbitPhase { get; private set; }
    public float StartAngularSpeed => Mathf.Max(1f, startSpeed);
    public float AngularSpeed => Mathf.Max(1f, startSpeed + (topSpeed - startSpeed) * PreparationProgress);
    public SoulRingPoint TransferExitPoint => transferExitPoint;
    public bool TransferUsesUpperExit { get; private set; }
    public float TimeToReady => Mathf.Max(0f, _lastTimeToReady);
    public float PreparationProgress => CurrentPair == null ? 0f :
        (_preparationDuration <= 0f ? 1f : Mathf.Clamp01(1f - _lastTimeToReady / _preparationDuration));

    public event Action<SoulPair> SoulsLoaded;
    public event Action<SoulPair> SoulsTransferred;
    public event Action<PreacceleratorState> StateChanged;

    public void Configure(Upgrades upgradeSource, SoulReactor reactor)
    {
        if (upgradeSource == null) throw new ArgumentNullException(nameof(upgradeSource));
        if (reactor == null) throw new ArgumentNullException(nameof(reactor));
        upgrades = upgradeSource;
        soulReactor = reactor;
    }

    private void Update() => Tick(Time.deltaTime);

    public void ConfigureOrbit(float initialSpeed, float readySpeed)
    {
        startSpeed = Mathf.Max(1f, initialSpeed);
        topSpeed = Mathf.Max(1f, readySpeed);
    }

    public void ConfigureTransferExit(SoulRingPoint exitPoint) => transferExitPoint = exitPoint;

    public bool RequestSouls(Action<SoulPair> receiver)
    {
        if (receiver == null) throw new ArgumentNullException(nameof(receiver));
        if (_receiver != null) return _receiver == receiver;
        if (upgrades == null || soulReactor == null) return false;
        _receiver = receiver;
        _refillEnabled = true;
        if (State == PreacceleratorState.Ready) BeginTransferAlignment();
        else RequestRefill();
        return true;
    }

    public bool CancelRequest(Action<SoulPair> receiver)
    {
        if (_receiver != receiver || receiver == null) return false;
        _receiver = null;
        if (State == PreacceleratorState.AligningForTransfer) SetState(PreacceleratorState.Ready);
        return true;
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (CurrentPair == null)
        {
            if (_refillEnabled) RequestRefill();
            return;
        }
        float remainingTime = deltaTime;
        if (State == PreacceleratorState.Accelerating)
        {
            float acceleratingTime = Mathf.Min(remainingTime, _lastTimeToReady);
            float previousSpeed = AngularSpeed;
            _lastTimeToReady = Mathf.Max(0f, _lastTimeToReady - acceleratingTime);
            OrbitPhase = SoulOrbitMath.Wrap(OrbitPhase + (previousSpeed + AngularSpeed) * 0.5f * acceleratingTime);
            remainingTime -= acceleratingTime;
            if (_lastTimeToReady > 0f) return;
            SetState(PreacceleratorState.Ready);
        }
        if (State == PreacceleratorState.Ready && _receiver != null) BeginTransferAlignment();
        if (State == PreacceleratorState.AligningForTransfer)
        {
            float travel = Mathf.Min(_transferDegreesRemaining, AngularSpeed * remainingTime);
            OrbitPhase = SoulOrbitMath.Wrap(OrbitPhase + travel);
            _transferDegreesRemaining -= travel;
            if (_transferDegreesRemaining <= SoulOrbitMath.ArrivalTolerance)
            {
                OrbitPhase = _transferTargetPhase;
                TransferPair();
            }
        }
        else if (State == PreacceleratorState.Ready)
        {
            OrbitPhase = SoulOrbitMath.Wrap(OrbitPhase + AngularSpeed * remainingTime);
        }
    }

    public float CalculateTimeToReady(SoulData clockwise, SoulData counterClockwise)
    {
        if (clockwise == null || counterClockwise == null || upgrades == null) return 0f;
        float meanMass = (Mathf.Max(0f, clockwise.EtherMass) + Mathf.Max(0f, counterClockwise.EtherMass)) * 0.5f;
        return Mathf.Max(0f, upgrades.GetBasePrepareTime()) * meanMass / Mathf.Max(0.0001f, upgrades.GetPrepareSpeed());
    }

    private void ReceivePair(SoulPair pair)
    {
        _requestedFromReactor = false;
        CurrentPair = pair;
        _preparationDuration = CalculateTimeToReady(pair.ClockwiseSoulData, pair.CounterClockwiseSoulData);
        _lastTimeToReady = _preparationDuration;
        OrbitPhase = 0f;
        SetState(PreacceleratorState.Accelerating);
        BecEvents.Raise(SoulsLoaded, pair);
    }

    private void BeginTransferAlignment()
    {
        // Preserve the selected exit for this handoff, even if Inspector settings change in flight.
        TransferUsesUpperExit = transferExitPoint == SoulRingPoint.Upper;
        _transferTargetPhase = TransferUsesUpperExit ? 90f : 270f;
        _transferDegreesRemaining = SoulOrbitMath.DistanceToNext(OrbitPhase, _transferTargetPhase, 360f);
        SetState(PreacceleratorState.AligningForTransfer);
        if (_transferDegreesRemaining == 0f) TransferPair();
    }

    private void TransferPair()
    {
        SoulPair pair = CurrentPair;
        Action<SoulPair> receiver = _receiver;
        CurrentPair = null;
        _receiver = null;
        _lastTimeToReady = 0f;
        SetState(PreacceleratorState.Empty);
        BecEvents.Raise(SoulsTransferred, pair);
        receiver(pair);
        RequestRefill();
    }

    private void RequestRefill()
    {
        if (CurrentPair != null || _requestedFromReactor || soulReactor == null) return;
        _requestedFromReactor = soulReactor.RequestSouls(ReceivePair);
        if (_requestedFromReactor) SetState(PreacceleratorState.WaitingForSouls);
    }

    private void OnDestroy()
    {
        if (soulReactor != null) soulReactor.CancelRequest(ReceivePair);
    }

    private void SetState(PreacceleratorState state)
    {
        if (State == state) return;
        State = state;
        BecEvents.Raise(StateChanged, state);
    }
}
