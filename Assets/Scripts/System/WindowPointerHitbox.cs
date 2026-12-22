using System.Collections.Generic;
using UnityEngine;

namespace DesktopWindowPrototype
{
    /// <summary>A cursor-blocking shape in local XY. No renderer, collider or pixel sampling is required.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class WindowPointerHitbox : MonoBehaviour
    {
        public enum Shape { Rectangle, Circle }

        public Shape shape = Shape.Rectangle;
        public Vector2 center;
        [Tooltip("Full rectangle size in local units. Transform scale and rotation also apply.")]
        public Vector2 size = Vector2.one;
        [Min(0f), Tooltip("Circle radius in local units. Nonuniform transform scale produces an ellipse.")]
        public float radius = 0.5f;

        private static readonly HashSet<WindowPointerHitbox> activeHitboxes = new HashSet<WindowPointerHitbox>();

        private void OnEnable() => activeHitboxes.Add(this);
        private void OnDisable() => activeHitboxes.Remove(this);
        private void OnDestroy() => activeHitboxes.Remove(this);

        /// <summary>Screen coordinates use Unity's bottom-left origin, in the supplied camera's pixel space.</summary>
        public static bool ContainsAny(Camera camera, Vector2 screenPosition)
        {
            foreach (WindowPointerHitbox hitbox in activeHitboxes)
                if (hitbox != null && hitbox.ContainsScreenPoint(camera, screenPosition))
                    return true;
            return false;
        }

        public bool ContainsScreenPoint(Camera camera, Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || camera == null ||
                (camera.cullingMask & (1 << gameObject.layer)) == 0 ||
                !camera.pixelRect.Contains(screenPosition))
                return false;

            Ray ray = camera.ScreenPointToRay(screenPosition);
            if (!IntersectsRay(ray, transform.worldToLocalMatrix, shape, center, size, radius, out float distance))
                return false;
            float depth = camera.WorldToViewportPoint(ray.GetPoint(distance)).z;
            return depth >= camera.nearClipPlane && depth <= camera.farClipPlane;
        }

        /// <summary>Pure geometry for a local XY hitbox; distance is measured along the supplied world ray.</summary>
        public static bool IntersectsRay(Ray worldRay, Matrix4x4 worldToLocal, Shape shape,
            Vector2 center, Vector2 size, float radius, out float distance)
        {
            distance = 0f;
            Vector3 origin = worldToLocal.MultiplyPoint3x4(worldRay.origin);
            Vector3 direction = worldToLocal.MultiplyVector(worldRay.direction);
            // Keep the direction unnormalised: t then remains a distance along
            // the original world ray even under nonuniform or negative scale.
            // Compare against the plane normal's length so a large Z scale
            // does not accidentally make a perpendicular ray look parallel.
            Vector3 normal = new Vector3(worldToLocal.m20, worldToLocal.m21, worldToLocal.m22);
            float parallelThreshold = 0.000001f * normal.magnitude * worldRay.direction.magnitude;
            if (normal.sqrMagnitude == 0f || Mathf.Abs(direction.z) <= parallelThreshold)
                return false;
            float t = -origin.z / direction.z;
            if (t < 0f || float.IsNaN(t) || float.IsInfinity(t))
                return false;
            distance = t;
            Vector2 offset = (Vector2)(origin + direction * t) - center;
            if (shape == Shape.Circle)
                return radius > 0f && offset.sqrMagnitude <= radius * radius;
            Vector2 halfSize = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) * 0.5f;
            return halfSize.x > 0f && halfSize.y > 0f &&
                Mathf.Abs(offset.x) <= halfSize.x && Mathf.Abs(offset.y) <= halfSize.y;
        }

        private void OnDrawGizmosSelected()
        {
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 1f, 0.8f, 1f);
            if (shape == Shape.Rectangle)
                Gizmos.DrawWireCube(center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 0f));
            else
            {
                const int segments = 48;
                float r = Mathf.Max(0f, radius);
                Vector3 previous = (Vector3)center + Vector3.right * r;
                for (int i = 1; i <= segments; i++)
                {
                    float angle = i * (2f * Mathf.PI / segments);
                    Vector3 next = (Vector3)center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * r;
                    Gizmos.DrawLine(previous, next);
                    previous = next;
                }
            }
            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }
    }
}
