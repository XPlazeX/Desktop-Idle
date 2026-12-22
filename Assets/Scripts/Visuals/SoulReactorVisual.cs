using UnityEngine;

/// <summary>Creates optional presentation objects and follows the reactor's timer.</summary>
public class SoulReactorVisual : MonoBehaviour
{
    [SerializeField] private SoulReactor reactor;
    [SerializeField] private Transform clockwiseTrap;
    [SerializeField] private Transform counterClockwiseTrap;
    [SerializeField] private Transform clockwiseExit;
    [SerializeField] private Transform counterClockwiseExit;
    [SerializeField, Tooltip("Matches entry positions, direction and start speed. Auto-detected from exit anchors when empty.")]
    private PreacceleratorVisual preacceleratorVisual;
    [SerializeField, Range(0.01f, 0.95f)] private float centeringFraction = 0.25f;
    [SerializeField, Tooltip("X: normalized flight time; Y: travel progress. Arrival velocity is matched to the receiving ring.")]
    private AnimationCurve exitTransferProgression = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private Color clockwiseTrapColor = new Color(0.3f, 1f, 0.85f, 0.65f);
    [SerializeField] private Color counterClockwiseTrapColor = new Color(0.6f, 0.65f, 1f, 0.65f);
    [SerializeField] private Color transferringTrapColor = new Color(1f, 0.9f, 0.55f, 1f);
    private SoulReactor _subscribedReactor;
    private SoulPair _pair;
    private Vector3 _clockwiseTransferStart;
    private Vector3 _counterClockwiseTransferStart;
    private ReactorState _lastState;
    private Material _trapMaterial;
    private LineRenderer _clockwiseTrapVisual;
    private LineRenderer _counterClockwiseTrapVisual;
    private SoulTrap _clockwiseBoundary;
    private SoulTrap _counterClockwiseBoundary;

    public void Configure(SoulReactor source, Transform leftTrap, Transform rightTrap, Transform leftExit, Transform rightExit,
        PreacceleratorVisual receivingVisual = null)
    {
        Unsubscribe();
        StopFreeBehaviour();
        reactor = source;
        clockwiseTrap = leftTrap;
        counterClockwiseTrap = rightTrap;
        clockwiseExit = leftExit;
        counterClockwiseExit = rightExit;
        preacceleratorVisual = receivingVisual;
        ResolvePreaccelerator();
        if (isActiveAndEnabled && Application.isPlaying) Subscribe();
    }

    private void OnEnable() => Subscribe();
    private void OnDisable()
    {
        Unsubscribe();
        StopFreeBehaviour();
        if (_clockwiseTrapVisual != null) _clockwiseTrapVisual.enabled = false;
        if (_counterClockwiseTrapVisual != null) _counterClockwiseTrapVisual.enabled = false;
    }
    private void Subscribe()
    {
        if (reactor == null || _subscribedReactor == reactor) return;
        Unsubscribe();
        _subscribedReactor = reactor;
        reactor.PairCreated += OnPairCreated;
        reactor.PairTransferred += OnPairTransferred;
        reactor.StateChanged += OnReactorStateChanged;
        if (reactor.CurrentPair != null) OnPairCreated(reactor.CurrentPair);
    }

    private void Unsubscribe()
    {
        if (_subscribedReactor == null) return;
        _subscribedReactor.PairCreated -= OnPairCreated;
        _subscribedReactor.PairTransferred -= OnPairTransferred;
        _subscribedReactor.StateChanged -= OnReactorStateChanged;
        _subscribedReactor = null;
    }

    private Vector3 Position(Transform anchor, Vector3 offset) => anchor != null ? anchor.position : transform.position + offset;
    private Vector3 LeftTrap => Position(clockwiseTrap, new Vector3(-0.45f, 0f));
    private Vector3 RightTrap => Position(counterClockwiseTrap, new Vector3(0.45f, 0f));
    private bool HasReceivingOrbit => preacceleratorVisual != null && preacceleratorVisual.HasOrbit;
    private Vector3 ClockwiseArrival => HasReceivingOrbit ? preacceleratorVisual.ClockwiseEntryPosition :
        Position(clockwiseExit, Vector3.right * 2f);
    private Vector3 CounterClockwiseArrival => HasReceivingOrbit ? preacceleratorVisual.CounterClockwiseEntryPosition :
        Position(counterClockwiseExit, Vector3.right * 2f);

    private SoulTrap ResolveBoundary(ref Transform anchor, Vector3 fallbackOffset, string boundaryName)
    {
        if (anchor == null)
        {
            anchor = new GameObject(boundaryName).transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = fallbackOffset;
        }
        SoulTrap boundary = anchor.GetComponent<SoulTrap>();
        return boundary != null ? boundary : anchor.gameObject.AddComponent<SoulTrap>();
    }

    private void ResolveBoundaries()
    {
        if (_clockwiseBoundary == null || _clockwiseBoundary.transform != clockwiseTrap)
            _clockwiseBoundary = ResolveBoundary(ref clockwiseTrap, new Vector3(-0.45f, 0f), "Clockwise Trap");
        if (_counterClockwiseBoundary == null || _counterClockwiseBoundary.transform != counterClockwiseTrap)
            _counterClockwiseBoundary = ResolveBoundary(ref counterClockwiseTrap, new Vector3(0.45f, 0f), "Counterclockwise Trap");
    }

    private void HoldSouls()
    {
        if (_pair == null) return;
        ResolveBoundaries();
        if (_pair.ClockwiseObject != null) _pair.ClockwiseObject.EnterTrap(_clockwiseBoundary);
        if (_pair.CounterClockwiseObject != null) _pair.CounterClockwiseObject.EnterTrap(_counterClockwiseBoundary);
    }

    private void StopFreeBehaviour()
    {
        if (_pair == null) return;
        if (_pair.ClockwiseObject != null) _pair.ClockwiseObject.StopFreeBehaviour();
        if (_pair.CounterClockwiseObject != null) _pair.CounterClockwiseObject.StopFreeBehaviour();
    }

    private void BeginArming()
    {
        if (_pair == null || _lastState == ReactorState.Transferring) return;
        SoulVisualUtility.SetCreationScale(_pair, 1f);
        _clockwiseTransferStart = _pair.ClockwiseObject != null ? _pair.ClockwiseObject.transform.position : LeftTrap;
        _counterClockwiseTransferStart = _pair.CounterClockwiseObject != null ? _pair.CounterClockwiseObject.transform.position : RightTrap;
        SoulVisualUtility.Arm(_pair);
        _lastState = ReactorState.Transferring;
    }

    private void OnReactorStateChanged(ReactorState state)
    {
        if (state == ReactorState.Holding)
        {
            SoulVisualUtility.SetCreationScale(_pair, 1f);
            HoldSouls();
        }
        else if (state == ReactorState.Transferring) BeginArming();
    }

    private void ResolvePreaccelerator()
    {
        if (preacceleratorVisual != null) return;
        if (clockwiseExit != null) preacceleratorVisual = clockwiseExit.GetComponentInParent<PreacceleratorVisual>();
        if (preacceleratorVisual == null && counterClockwiseExit != null)
            preacceleratorVisual = counterClockwiseExit.GetComponentInParent<PreacceleratorVisual>();
    }

    private Vector3 FlightPosition(Vector3 start, Vector3 end, Vector3 arrivalVelocity, float t, float duration)
    {
        return HasReceivingOrbit ? SoulTransferMotion.Evaluate(start, end, arrivalVelocity, duration, t, exitTransferProgression) :
            start + (end - start) * SoulTransferMotion.EvaluateProgress(exitTransferProgression, t);
    }

    private LineRenderer CreateTrapVisual(string visualName)
    {
        if (_trapMaterial == null) _trapMaterial = SoulVisualUtility.CreateLineMaterial();
        var visual = new GameObject(visualName);
        visual.transform.SetParent(transform, false);
        var line = visual.AddComponent<LineRenderer>();
        line.sharedMaterial = _trapMaterial;
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 40;
        line.sortingOrder = 5;
        return line;
    }

    private void UpdateTrapVisuals()
    {
        if (!Application.isPlaying) return;
        ResolveBoundaries();
        if (_clockwiseTrapVisual == null) _clockwiseTrapVisual = CreateTrapVisual("Clockwise trap preview");
        if (_counterClockwiseTrapVisual == null) _counterClockwiseTrapVisual = CreateTrapVisual("Counterclockwise trap preview");
        bool transferring = reactor != null && reactor.State == ReactorState.Transferring;
        float radiusScale = transferring ? 0.86f : 1f;
        UpdateTrapLine(_clockwiseTrapVisual, LeftTrap, clockwiseTrapColor, _clockwiseBoundary.Radius * radiusScale, transferring);
        UpdateTrapLine(_counterClockwiseTrapVisual, RightTrap, counterClockwiseTrapColor, _counterClockwiseBoundary.Radius * radiusScale, transferring);
    }

    private void UpdateTrapLine(LineRenderer line, Vector3 center, Color idleColor, float radius, bool transferring)
    {
        line.enabled = true;
        line.widthMultiplier = transferring ? 0.05f : 0.025f;
        line.startColor = line.endColor = transferring ? transferringTrapColor : idleColor;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / line.positionCount;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
        }
    }

    private void OnPairCreated(SoulPair pair)
    {
        _pair = pair;
        SoulVisualUtility.EnsureObjects(pair, LeftTrap, RightTrap);
        if (reactor != null && reactor.State == ReactorState.Creating)
        {
            StopFreeBehaviour();
            SoulVisualUtility.Place(pair, LeftTrap, RightTrap);
            SoulVisualUtility.SetCreationScale(pair, Mathf.SmoothStep(0f, 1f, reactor.StateProgress));
        }
        SoulVisualUtility.SetVisible(pair, true);
        _lastState = ReactorState.Empty;
        if (reactor != null) OnReactorStateChanged(reactor.State);
    }

    private void OnPairTransferred(SoulPair pair)
    {
        ResolvePreaccelerator();
        SoulVisualUtility.SetCreationScale(pair, 1f);
        SoulVisualUtility.Arm(pair);
        SoulVisualUtility.Place(pair, ClockwiseArrival, CounterClockwiseArrival);
        // A transfer never hides or destroys the pair; the receiving stage owns its motion.
        if (_pair == pair) _pair = null;
    }

    private void LateUpdate()
    {
        UpdateTrapVisuals();
        if (reactor == null) return;
        ResolvePreaccelerator();
        if (_subscribedReactor != reactor) Subscribe();
        if (reactor.CurrentPair == null) return;
        if (_pair != reactor.CurrentPair) OnPairCreated(reactor.CurrentPair);
        float progress = Mathf.Clamp01(reactor.StateProgress);
        if (reactor.State == ReactorState.Creating)
        {
            float t = Mathf.SmoothStep(0f, 1f, progress);
            SoulVisualUtility.Place(_pair, LeftTrap, RightTrap);
            SoulVisualUtility.SetCreationScale(_pair, t);
        }
        else if (reactor.State == ReactorState.Holding)
        {
            HoldSouls();
        }
        else if (reactor.State == ReactorState.Transferring)
        {
            BeginArming();
            if (progress < centeringFraction)
            {
                float t = Mathf.SmoothStep(0f, 1f, progress / centeringFraction);
                SoulVisualUtility.Place(_pair, Vector3.Lerp(_clockwiseTransferStart, LeftTrap, t),
                    Vector3.Lerp(_counterClockwiseTransferStart, RightTrap, t));
            }
            else
            {
                float t = (progress - centeringFraction) / (1f - centeringFraction);
                float duration = reactor.StateDuration * (1f - centeringFraction);
                Vector3 clockwiseVelocity = HasReceivingOrbit ? preacceleratorVisual.ClockwiseEntryVelocity : Vector3.zero;
                Vector3 counterClockwiseVelocity = HasReceivingOrbit ? preacceleratorVisual.CounterClockwiseEntryVelocity : Vector3.zero;
                SoulVisualUtility.Place(_pair,
                    FlightPosition(LeftTrap, ClockwiseArrival, clockwiseVelocity, t, duration),
                    FlightPosition(RightTrap, CounterClockwiseArrival, counterClockwiseVelocity, t, duration));
            }
        }
        _lastState = reactor.State;
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (reactor != null && reactor.CurrentPair == _pair) SoulVisualUtility.DestroyObjects(_pair);
        if (_clockwiseTrapVisual != null) Destroy(_clockwiseTrapVisual.gameObject);
        if (_counterClockwiseTrapVisual != null) Destroy(_counterClockwiseTrapVisual.gameObject);
        if (_trapMaterial != null) Destroy(_trapMaterial);
    }
}
