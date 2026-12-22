using System;
using UnityEngine;
using UnityEngine.Serialization;

public enum ReactorState { Empty, Creating, Holding, Transferring, WaitingForSpawn }

/// <summary>Automatically fills two traps and serves one outstanding request.</summary>
public class SoulReactor : MonoBehaviour
{
    [SerializeField] private SoulData clockwiseSoulData;
    [SerializeField] private SoulData counterClockwiseSoulData;
    [SerializeField, Tooltip("Animator on the BEC root. Requests SoulCreationRequest and waits for animation events. When empty, demo creation starts automatically.")]
    private Animator creationAnimator;
    [SerializeField, FormerlySerializedAs("soulCreationAnimationTime"), Min(0f), Tooltip("Seconds to grow spawned souls from zero to their prefab scale.")]
    private float soulGrowthDuration = 0.35f;
    [SerializeField, Min(0f)] private float soulArmTransitionAnimationTime = 0.6f;

    private Action<SoulPair> _receiver;
    private float _elapsed;
    private float _phaseDuration;
    private SoulData _pendingClockwiseData;
    private SoulData _pendingCounterClockwiseData;
    private bool _manualCreationEvents;
    private bool _currentCycleUsesAnimationEvents;

    private const string CreationTrigger = "SoulCreationRequest";

    public ReactorState State { get; private set; }
    public SoulPair CurrentPair { get; private set; }
    public float CreationDuration => Mathf.Max(0f, soulGrowthDuration);
    public float TransferDuration => Mathf.Max(0f, soulArmTransitionAnimationTime);
    public float StateDuration => _phaseDuration;
    public float StateProgress => _phaseDuration <= 0f ? 1f : Mathf.Clamp01(_elapsed / _phaseDuration);
    public bool HasPendingRequest => _receiver != null;
    public bool IsCreationAnimationRunning { get; private set; }

    public event Action<SoulPair> PairCreated;
    public event Action<SoulPair> PairTransferred;
    public event Action<ReactorState> StateChanged;
    public event Action CreationAnimationRequested;

    public void Configure(SoulData clockwise, SoulData counterClockwise,
        float creationDuration = 1f, float transferDuration = 0.6f)
    {
        SetSoulTypes(clockwise, counterClockwise);
        soulGrowthDuration = Mathf.Max(0f, creationDuration);
        soulArmTransitionAnimationTime = Mathf.Max(0f, transferDuration);
    }

    // Null + true also allows deterministic event-driven simulation without an Animator.
    public void ConfigureCreationAnimation(Animator animator, bool useAnimationEvents = true)
    {
        creationAnimator = animator;
        _manualCreationEvents = useAnimationEvents;
    }

    /// <summary>Animation Event: create the selected pair at trap centers and begin scale growth.</summary>
    public void SoulCreationAnimationSpawn()
    {
        // Repeated events cannot replace the pair or spawn into occupied traps.
        if (State != ReactorState.WaitingForSpawn) return;
        CurrentPair = new SoulPair(_pendingClockwiseData, _pendingCounterClockwiseData);
        _pendingClockwiseData = null;
        _pendingCounterClockwiseData = null;
        SetState(ReactorState.Creating, CreationDuration);
        BecEvents.Raise(PairCreated, CurrentPair);
    }

    /// <summary>Animation Event: unlock the next creation request; existing souls keep their state.</summary>
    public void SoulCreationAnimationComplete()
    {
        if (!IsCreationAnimationRunning) return;
        IsCreationAnimationRunning = false;
        // Next Tick may request a new animation. Do not retrigger inside an Animation Event.
    }

    public void SetSoulTypes(SoulData clockwise, SoulData counterClockwise)
    {
        if (clockwise == null) throw new ArgumentNullException(nameof(clockwise));
        if (counterClockwise == null) throw new ArgumentNullException(nameof(counterClockwise));
        clockwiseSoulData = clockwise;
        counterClockwiseSoulData = counterClockwise;
    }

    private void Start() => BeginCreation();
    private void Update() => Tick(Time.deltaTime);

    public bool RequestSouls(Action<SoulPair> receiver)
    {
        if (receiver == null) throw new ArgumentNullException(nameof(receiver));
        if (_receiver != null) return _receiver == receiver;
        _receiver = receiver;
        if (State == ReactorState.Empty) BeginCreation();
        if (State == ReactorState.Holding) BeginTransfer();
        return true;
    }

    public bool CancelRequest(Action<SoulPair> receiver)
    {
        if (_receiver != receiver || receiver == null) return false;
        _receiver = null;
        if (State == ReactorState.Transferring) SetState(ReactorState.Holding, 0f);
        return true;
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (State == ReactorState.Empty && !BeginCreation()) return;
        if (State == ReactorState.WaitingForSpawn) return;

        float remaining = deltaTime;
        // Deliver at most one batch per tick, even with zero durations.
        if (State == ReactorState.Creating)
        {
            if (!AdvanceTimer(ref remaining)) return;
            if (!_currentCycleUsesAnimationEvents) IsCreationAnimationRunning = false;
            SetState(ReactorState.Holding, 0f);
        }
        if (State == ReactorState.Holding)
        {
            if (_receiver == null) return;
            BeginTransfer();
        }
        if (State != ReactorState.Transferring || !AdvanceTimer(ref remaining)) return;

        SoulPair pair = CurrentPair;
        Action<SoulPair> receiver = _receiver;
        CurrentPair = null;
        _receiver = null;
        SetState(ReactorState.Empty, 0f);
        BecEvents.Raise(PairTransferred, pair);
        receiver?.Invoke(pair);
        BeginCreation();
    }

    private bool BeginCreation()
    {
        if (State != ReactorState.Empty || IsCreationAnimationRunning || clockwiseSoulData == null) return false;
        _pendingClockwiseData = clockwiseSoulData;
        _pendingCounterClockwiseData = counterClockwiseSoulData != null ? counterClockwiseSoulData : clockwiseSoulData;
        _currentCycleUsesAnimationEvents = creationAnimator != null || _manualCreationEvents;
        IsCreationAnimationRunning = true;
        SetState(ReactorState.WaitingForSpawn, 0f);
        BecEvents.Raise(CreationAnimationRequested);
        if (_currentCycleUsesAnimationEvents)
        {
            if (creationAnimator != null)
            {
                SoulCreationAnimationEvents receiver = creationAnimator.GetComponent<SoulCreationAnimationEvents>();
                if (receiver == null) receiver = creationAnimator.gameObject.AddComponent<SoulCreationAnimationEvents>();
                receiver.Configure(this);
                creationAnimator.SetTrigger(CreationTrigger);
            }
        }
        else SoulCreationAnimationSpawn();
        return true;
    }

    private void BeginTransfer() => SetState(ReactorState.Transferring, TransferDuration);

    private bool AdvanceTimer(ref float remaining)
    {
        float consumed = Mathf.Min(remaining, Mathf.Max(0f, _phaseDuration - _elapsed));
        _elapsed += consumed;
        remaining -= consumed;
        return _elapsed >= _phaseDuration;
    }

    private void SetState(ReactorState state, float duration)
    {
        State = state;
        _elapsed = 0f;
        _phaseDuration = duration;
        BecEvents.Raise(StateChanged, state);
    }
}
