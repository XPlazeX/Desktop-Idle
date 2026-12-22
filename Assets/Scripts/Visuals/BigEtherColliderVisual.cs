using UnityEngine;
using UnityEngine.Serialization;

public class BigEtherColliderVisual : MonoBehaviour
{
    [SerializeField] private BigEtherCollider colliderLogic;
    [SerializeField] private RingOrbit ring;
    [SerializeField, FormerlySerializedAs("entryCollisionPoint"), InspectorName("Верхняя точка кольца")]
    private Transform upperPoint;
    [SerializeField, InspectorName("Нижняя точка кольца")]
    private Transform lowerPoint;
    [SerializeField] private Color clockwiseTrailColor = new Color(0.3f, 1f, 0.85f, 0.9f);
    [SerializeField] private Color counterClockwiseTrailColor = new Color(0.6f, 0.65f, 1f, 0.9f);
    private BigEtherCollider _subscribedCollider;
    private SoulPair _pair;
    private LineRenderer _clockwiseTrail;
    private LineRenderer _counterClockwiseTrail;

    public Vector3 EntryPosition => PointPosition(colliderLogic != null ? colliderLogic.EntryPoint : SoulRingPoint.Upper);
    public Vector3 CollisionPosition => PointPosition(colliderLogic != null ? colliderLogic.CollisionPoint : SoulRingPoint.Upper);
    public Vector3 ResolvedCollisionPosition => PointPosition(colliderLogic != null ? colliderLogic.ActiveCollisionPoint : SoulRingPoint.Upper);
    private Vector3 ActiveEntryPosition => PointPosition(colliderLogic != null ? colliderLogic.ActiveEntryPoint : SoulRingPoint.Upper);
    private float EntryAngle => ring.AngleAtPosition(ActiveEntryPosition);

    public Vector3 PointPosition(SoulRingPoint point)
    {
        Transform marker = point == SoulRingPoint.Upper ? upperPoint : lowerPoint;
        if (marker != null) return marker.position;
        if (ring == null) return transform.position;
        Transform opposite = point == SoulRingPoint.Upper ? lowerPoint : upperPoint;
        float angle = opposite != null ? ring.AngleAtPosition(opposite.position) + 180f :
            (point == SoulRingPoint.Upper ? 90f : 270f);
        return ring.PointAtAngle(angle);
    }

    public void Configure(BigEtherCollider source, RingOrbit orbit, Transform upper = null, Transform lower = null)
    {
        Unsubscribe();
        colliderLogic = source;
        ring = orbit;
        upperPoint = upper;
        lowerPoint = lower;
        if (Application.isPlaying && isActiveAndEnabled) Subscribe();
    }

    private void OnEnable() => Subscribe();
    private void OnDisable()
    {
        Unsubscribe();
        ShowTrails(false);
        SoulVisualUtility.SetVisible(_pair, true);
    }

    private void Subscribe()
    {
        if (colliderLogic == null || _subscribedCollider == colliderLogic) return;
        Unsubscribe();
        _subscribedCollider = colliderLogic;
        colliderLogic.SoulsLoaded += OnSoulsLoaded;
        colliderLogic.CollisionOccurred += OnCollision;
        colliderLogic.CollisionPointReached += OnCollisionPointReached;
        if (colliderLogic.CurrentPair != null) OnSoulsLoaded(colliderLogic.CurrentPair);
    }

    private void Unsubscribe()
    {
        if (_subscribedCollider == null) return;
        _subscribedCollider.SoulsLoaded -= OnSoulsLoaded;
        _subscribedCollider.CollisionOccurred -= OnCollision;
        _subscribedCollider.CollisionPointReached -= OnCollisionPointReached;
        _subscribedCollider = null;
    }

    private void OnSoulsLoaded(SoulPair pair)
    {
        _pair = pair;
        if (ring == null) return;
        // Both souls teleport to the same entry; no interpolated flight between rings.
        SoulVisualUtility.EnsureObjects(pair, ActiveEntryPosition, ActiveEntryPosition);
        SoulVisualUtility.Place(pair, ActiveEntryPosition, ActiveEntryPosition);
        SoulVisualUtility.Arm(pair);
        SoulVisualUtility.SetVisible(pair, true);
        ShowTrails(false);
    }

    private void OnCollisionPointReached(SoulPair pair)
    {
        SoulVisualUtility.Place(pair, ResolvedCollisionPosition, ResolvedCollisionPosition);
        ShowTrails(false);
    }

    private void OnCollision(CollisionResult result)
    {
        SoulVisualUtility.DestroyObjects(result.Pair);
        if (_pair != result.Pair) return;
        _pair = null;
        ShowTrails(false);
    }

    private void EnsureTrails()
    {
        if (ring == null) return;
        if (_clockwiseTrail == null) _clockwiseTrail = ring.CreateLine("Clockwise fast soul", clockwiseTrailColor, 0.1f, 0);
        if (_counterClockwiseTrail == null) _counterClockwiseTrail = ring.CreateLine("Counterclockwise fast soul", counterClockwiseTrailColor, 0.1f, 0);
    }

    private void ShowTrails(bool show)
    {
        if (show) EnsureTrails();
        if (_clockwiseTrail != null) _clockwiseTrail.enabled = show;
        if (_counterClockwiseTrail != null) _counterClockwiseTrail.enabled = show;
    }

    private void LateUpdate()
    {
        if (colliderLogic == null || ring == null) return;
        if (_subscribedCollider != colliderLogic) Subscribe();
        if (colliderLogic.CurrentPair == null)
        {
            ShowTrails(false);
            return;
        }
        if (_pair != colliderLogic.CurrentPair) OnSoulsLoaded(colliderLogic.CurrentPair);
        float phase = colliderLogic.OrbitPhase;
        SoulVisualUtility.Place(_pair,
            ring.PointAtAngle(EntryAngle - phase), ring.PointAtAngle(EntryAngle + phase));
        bool fullSpeed = colliderLogic.UsesLineRenderer;
        ShowTrails(fullSpeed);
        SoulVisualUtility.SetVisible(_pair, !fullSpeed);
        if (fullSpeed)
        {
            ring.UpdateLine(_clockwiseTrail, 0.985f);
            ring.UpdateLine(_counterClockwiseTrail, 1.015f);
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (colliderLogic != null && colliderLogic.CurrentPair == _pair) SoulVisualUtility.DestroyObjects(_pair);
        if (_clockwiseTrail != null) Destroy(_clockwiseTrail.gameObject);
        if (_counterClockwiseTrail != null) Destroy(_counterClockwiseTrail.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(EntryPosition, 0.12f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(CollisionPosition, 0.16f);
    }
}
