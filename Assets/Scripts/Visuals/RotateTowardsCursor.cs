using DesktopWindowPrototype;
using UnityEngine;

/// <summary>Turns a 2D object towards the shared cursor using only world Z rotation.</summary>
[DisallowMultipleComponent]
public sealed class RotateTowardsCursor : MonoBehaviour
{
    [Min(0f), Tooltip("Maximum turning speed in degrees per second.")]
    public float rotationSpeed = 180f;

    [Min(0f), Tooltip("World-space distance from the pivot within which rotation stops.")]
    public float blindRadius = 0.15f;

    [Tooltip("Degrees added to the cursor angle. -90 aims local +Y (up); 0 aims local +X (right).")]
    public float angleOffset = -90f;

    [Tooltip("Optional. Uses Camera.main when unassigned.")]
    public Camera cursorCamera;

    private Camera fallbackCamera;

    private void LateUpdate()
    {
        float step = Mathf.Max(0f, rotationSpeed) * Time.deltaTime;
        if (step <= 0f || !TransparentWindowController.TryGetUnboundedCursorPosition(out Vector2 screenPosition))
            return;

        Camera camera = cursorCamera;
        if (camera == null)
        {
            if (fallbackCamera == null) fallbackCamera = Camera.main;
            camera = fallbackCamera;
        }
        if (camera == null) return;

        // Project beyond the camera viewport too, so the object can track the desktop cursor.
        // Ray/plane intersection works for both orthographic and perspective cameras.
        Vector3 pivot = transform.position;
        var plane = new Plane(Vector3.forward, pivot);
        Ray ray = camera.ScreenPointToRay(screenPosition);
        if (!plane.Raycast(ray, out float distance)) return;

        Vector2 direction = ray.GetPoint(distance) - pivot;
        float radius = Mathf.Max(0f, blindRadius);
        // Even with a zero blind radius, an undefined direction must not change the angle.
        if (direction.sqrMagnitude <= Mathf.Max(radius * radius, 0.0000000001f)) return;

        float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + angleOffset;
        float nextAngle = Mathf.MoveTowardsAngle(transform.eulerAngles.z, targetAngle, step);
        // Constrain rotation to Z explicitly. From/to axis alignment (transform.up)
        // can choose an X/Y half-turn when the target direction becomes opposite.
        transform.rotation = Quaternion.AngleAxis(nextAngle, Vector3.forward);
    }
}
