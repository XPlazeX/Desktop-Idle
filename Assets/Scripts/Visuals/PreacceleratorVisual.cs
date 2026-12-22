using UnityEngine;

public class PreacceleratorVisual : MonoBehaviour
{
    [SerializeField] private EtherPreaccelerator accelerator;
    [SerializeField] private RingOrbit ring;
    [SerializeField, Tooltip("Upper crossing point on the ring; lower point must be opposite it.")]
    private Transform upperExitPoint;
    [SerializeField] private Transform lowerExitPoint;
    private EtherPreaccelerator _subscribedAccelerator;
    private SoulPair _pair;
    public Vector3 UpperExitPosition => upperExitPoint != null ? upperExitPoint.position : ring.PointAtAngle(UpperExitAngle);
    public Vector3 LowerExitPosition => lowerExitPoint != null ? lowerExitPoint.position : ring.PointAtAngle(UpperExitAngle + 180f);
    private float UpperExitAngle => upperExitPoint != null ? ring.AngleAtPosition(upperExitPoint.position) :
        (lowerExitPoint != null ? ring.AngleAtPosition(lowerExitPoint.position) + 180f : 90f);
    public Vector3 ClockwiseEntryPosition => ring.PointAtAngle(UpperExitAngle + 90f);
    public Vector3 CounterClockwiseEntryPosition => ring.PointAtAngle(UpperExitAngle - 90f);
    public Vector3 ClockwiseEntryVelocity => ring.VelocityAtAngle(UpperExitAngle + 90f, -accelerator.StartAngularSpeed);
    public Vector3 CounterClockwiseEntryVelocity => ring.VelocityAtAngle(UpperExitAngle - 90f, accelerator.StartAngularSpeed);
    public bool HasOrbit => ring != null && accelerator != null;

    public void Configure(EtherPreaccelerator source, RingOrbit orbit, Transform upperExit = null, Transform lowerExit = null)
    {
        Unsubscribe();
        accelerator = source;
        ring = orbit;
        upperExitPoint = upperExit;
        lowerExitPoint = lowerExit;
        if (Application.isPlaying && isActiveAndEnabled) Subscribe();
    }

    private void OnEnable() => Subscribe();
    private void OnDisable() => Unsubscribe();
    private void Subscribe()
    {
        if (accelerator == null || _subscribedAccelerator == accelerator) return;
        Unsubscribe();
        _subscribedAccelerator = accelerator;
        accelerator.SoulsLoaded += OnSoulsLoaded;
        accelerator.SoulsTransferred += OnSoulsTransferred;
        if (accelerator.CurrentPair != null) OnSoulsLoaded(accelerator.CurrentPair);
    }

    private void Unsubscribe()
    {
        if (_subscribedAccelerator == null) return;
        _subscribedAccelerator.SoulsLoaded -= OnSoulsLoaded;
        _subscribedAccelerator.SoulsTransferred -= OnSoulsTransferred;
        _subscribedAccelerator = null;
    }

    private void OnSoulsLoaded(SoulPair pair)
    {
        _pair = pair;
        if (ring == null) return;
        SoulVisualUtility.EnsureObjects(pair, ClockwiseEntryPosition, CounterClockwiseEntryPosition);
        SoulVisualUtility.Place(pair, ClockwiseEntryPosition, CounterClockwiseEntryPosition);
        SoulVisualUtility.Arm(pair);
        SoulVisualUtility.SetVisible(pair, true);
    }

    private void OnSoulsTransferred(SoulPair pair)
    {
        if (ring != null)
        {
            Vector3 exit = accelerator.TransferUsesUpperExit ? UpperExitPosition : LowerExitPosition;
            SoulVisualUtility.Place(pair, exit, exit);
        }
        if (_pair == pair) _pair = null;
    }

    private void LateUpdate()
    {
        if (accelerator == null || ring == null) return;
        if (_subscribedAccelerator != accelerator) Subscribe();
        if (accelerator.CurrentPair == null) return;
        if (_pair != accelerator.CurrentPair) OnSoulsLoaded(accelerator.CurrentPair);
        float phase = accelerator.OrbitPhase;
        // Phase zero must match the arrival positions; preserve each soul's side.
        SoulVisualUtility.Place(_pair, ring.PointAtAngle(UpperExitAngle + 90f - phase),
            ring.PointAtAngle(UpperExitAngle - 90f + phase));
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (accelerator != null && accelerator.CurrentPair == _pair) SoulVisualUtility.DestroyObjects(_pair);
    }

    private void OnDrawGizmosSelected()
    {
        if (ring == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(UpperExitPosition, 0.1f);
        Gizmos.DrawWireSphere(LowerExitPosition, 0.1f);
    }
}
