using UnityEngine;

/// <summary>Scene points are separate from their selection policy and behaviours.</summary>
public class GreatAlchemistPoints : MonoBehaviour
{
    [SerializeField] private Transform[] movementPoints = System.Array.Empty<Transform>();
    [SerializeField] private Transform[] servicePoints = System.Array.Empty<Transform>();

    public bool HasMovementPoints => Count(movementPoints) > 0;
    public bool HasServicePoints => Count(servicePoints) > 0;
    public bool TryMovementPoint(out Transform point) => TryPick(movementPoints, out point);
    public bool TryServicePoint(out Transform point) => TryPick(servicePoints, out point);

    private static int Count(Transform[] points)
    {
        int count = 0;
        if (points != null) foreach (Transform point in points) if (point != null) count++;
        return count;
    }

    private static bool TryPick(Transform[] points, out Transform result)
    {
        result = null;
        int count = Count(points);
        if (count == 0) return false;
        int selected = Random.Range(0, count);
        foreach (Transform point in points)
            if (point != null && selected-- == 0) { result = point; return true; }
        return false;
    }
}
