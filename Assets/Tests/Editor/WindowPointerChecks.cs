#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DesktopWindowPrototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Uses actual camera projection and transform matrices, without a Player HWND or physics.</summary>
public static class WindowPointerChecks
{
    [MenuItem("Tools/Transparent Window/Run Pointer Hitbox Checks")]
    public static void RunChecks()
    {
        Action[] checks =
        {
            ValidateGeometry,
            RectangleUsesTransformedLocalCoordinates,
            CircleUsesItsActualRadius,
            CameraMaskAndClippingAreRespected,
            RegistryTracksEnabledObjects,
            DegenerateShapesAndParallelPlanesDoNotHit,
            UIUsesCurrentRaycastSettings
        };
        foreach (Action check in checks)
        {
            check();
            Debug.Log("Window pointer check passed: " + check.Method.Name);
        }
        Debug.Log("Window pointer hitbox checks passed: " + checks.Length + "/" + checks.Length + ".");
    }

    // No GameObject, Camera, native calls or Unity editor state: this subset can
    // also execute in a console harness against the same production method.
    public static void ValidateGeometry()
    {
        var forward = new Ray(new Vector3(0f, 0f, -10f), new Vector3(0f, 0f, 1f));
        Require(Intersects(forward, Matrix4x4.identity, WindowPointerHitbox.Shape.Rectangle,
            Vector2.zero, Vector2.one, 0.5f, out float distance), "Central ray missed an identity rectangle.");
        Near(10f, distance, "Ray intersection distance changed.");

        // Inverse of translation (3, -2, 0), 90-degree Z rotation, scale (-2, .5, 4).
        // Build the affine matrix directly; Unity's TRS and Quaternion.Euler
        // constructors call native functions outside a running Unity process.
        var transformed = new Matrix4x4(
            new Vector4(0f, -2f, 0f, 0f),
            new Vector4(-0.5f, 0f, 0f, 0f),
            new Vector4(0f, 0f, 0.25f, 0f),
            new Vector4(-1f, 6f, 0f, 1f));
        Require(Intersects(new Ray(new Vector3(3.1f, -3.5f, -10f), Vector3.forward), transformed,
            WindowPointerHitbox.Shape.Rectangle, Vector2.zero, new Vector2(2f, 1f), 0f, out distance),
            "Transformed rectangle missed a mirrored interior point.");
        Near(10f, distance, "Local scaling changed world-ray distance.");
        Require(!Intersects(new Ray(new Vector3(3.4f, -3.5f, -10f), Vector3.forward), transformed,
            WindowPointerHitbox.Shape.Rectangle, Vector2.zero, new Vector2(2f, 1f), 0f, out _),
            "Transformed rectangle accepted a point outside its short local axis.");

        // Inverse of a 30-degree X rotation at world Z=2. The ray reaches the
        // tilted plane after Z=2, rather than intersecting a world-XY shortcut.
        const float cos30 = 0.8660254f;
        var tilted = new Matrix4x4(
            new Vector4(1f, 0f, 0f, 0f),
            new Vector4(0f, cos30, -0.5f, 0f),
            new Vector4(0f, 0.5f, cos30, 0f),
            new Vector4(0f, -1f, -2f * cos30, 1f));
        Require(Intersects(new Ray(new Vector3(0f, 0.2f, -10f), Vector3.forward), tilted,
            WindowPointerHitbox.Shape.Rectangle, Vector2.zero, Vector2.one, 0f, out distance),
            "A tilted local XY plane missed an interior ray.");
        Near(12.115470f, distance, "Ray intersected world XY instead of the tilted hitbox plane.");

        var circleRay = new Ray(new Vector3(0.7f, 0f, -1f), Vector3.forward);
        Require(Intersects(circleRay, Matrix4x4.identity, WindowPointerHitbox.Shape.Circle,
            Vector2.zero, Vector2.one, 0.8f, out _), "Circle rejected its interior radius.");
        Require(!Intersects(new Ray(new Vector3(0.7f, 0.7f, -1f), Vector3.forward), Matrix4x4.identity,
            WindowPointerHitbox.Shape.Circle, Vector2.zero, Vector2.one, 0.8f, out _),
            "Circle accepted a corner of its bounding box.");
        Require(!Intersects(forward, Matrix4x4.identity, WindowPointerHitbox.Shape.Circle,
            Vector2.zero, Vector2.one, 0f, out _), "A zero-radius circle produced a hit.");
        Require(!Intersects(forward, Matrix4x4.identity, WindowPointerHitbox.Shape.Rectangle,
            Vector2.zero, new Vector2(0f, 1f), 0f, out _), "A zero-width rectangle produced a hit.");
        Require(!Intersects(new Ray(new Vector3(0f, 0f, 1f), Vector3.forward), Matrix4x4.identity,
            WindowPointerHitbox.Shape.Rectangle, Vector2.zero, Vector2.one, 0f, out _),
            "A plane behind the ray produced a hit.");
        Require(!Intersects(new Ray(new Vector3(0f, 0f, -1f), Vector3.right), Matrix4x4.identity,
            WindowPointerHitbox.Shape.Rectangle, Vector2.zero, Vector2.one, 0f, out _),
            "A parallel ray produced a hit.");
        var hugeScale = Matrix4x4.identity;
        hugeScale.m22 = 0.00000001f;
        Require(Intersects(forward, hugeScale, WindowPointerHitbox.Shape.Rectangle,
            Vector2.zero, Vector2.one, 0f, out _), "A large local Z scale rejected a perpendicular ray.");
        Require(!Intersects(forward, new Matrix4x4(), WindowPointerHitbox.Shape.Rectangle,
            Vector2.zero, Vector2.one, 0f, out _), "A collapsed transform produced a hit.");
    }

    private static bool Intersects(Ray ray, Matrix4x4 matrix, WindowPointerHitbox.Shape shape,
        Vector2 center, Vector2 size, float radius, out float distance)
    {
        return WindowPointerHitbox.IntersectsRay(ray, matrix, shape, center, size, radius, out distance);
    }

    private static void RectangleUsesTransformedLocalCoordinates()
    {
        using (var f = new Fixture())
        {
            f.Parent.position = new Vector3(-0.2f, 0.5f, 1f);
            f.Parent.rotation = Quaternion.Euler(8f, 12f, -13f);
            f.Parent.localScale = new Vector3(1.1f, 0.8f, 1.3f);
            f.Hitbox.transform.localPosition = new Vector3(0.4f, -0.2f, 0f);
            f.Hitbox.transform.localRotation = Quaternion.Euler(20f, -15f, 35f);
            f.Hitbox.transform.localScale = new Vector3(-1.7f, 0.65f, 2f);
            f.Hitbox.center = new Vector2(0.25f, -0.15f);
            f.Hitbox.size = new Vector2(2f, 1f);
            Require(f.HitsOffset(new Vector2(0.8f, 0.35f)), "Transformed rectangle missed an interior point.");
            Require(!f.HitsOffset(new Vector2(1.2f, 0f)), "Rectangle used world axes instead of local width.");
            Require(!f.HitsOffset(new Vector2(0f, 0.65f)), "Rectangle used world axes instead of local height.");
        }
    }

    private static void CircleUsesItsActualRadius()
    {
        using (var f = new Fixture())
        {
            f.Hitbox.shape = WindowPointerHitbox.Shape.Circle;
            f.Hitbox.center = new Vector2(-0.4f, 0.3f);
            f.Hitbox.radius = 0.8f;
            f.Hitbox.transform.localScale = new Vector3(2f, 0.5f, 1f);
            f.Hitbox.transform.localRotation = Quaternion.Euler(15f, -20f, 43f);
            Require(f.HitsOffset(new Vector2(0.7f, 0f)), "Scaled and rotated circle missed an interior point.");
            Require(!f.HitsOffset(new Vector2(0.9f, 0f)), "Circle exceeded its local radius.");
            Require(!f.HitsOffset(new Vector2(0.65f, 0.65f)), "Circle behaved as a bounding rectangle.");
        }
    }

    private static void CameraMaskAndClippingAreRespected()
    {
        using (var f = new Fixture())
        {
            Vector2 center = f.ScreenPoint(Vector2.zero);
            Require(f.Hitbox.ContainsScreenPoint(f.Camera, center), "Visible rectangle missed the camera centre.");
            f.Camera.cullingMask = 0;
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, center), "A camera-excluded layer blocked the cursor.");
            f.Camera.cullingMask = 1 << f.Hitbox.gameObject.layer;
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, new Vector2(-1f, 300f)), "Hitbox accepted a point outside the viewport.");
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, new Vector2(800f, 300f)), "Hitbox accepted the excluded viewport edge.");
            f.Hitbox.transform.position = new Vector3(0f, 0f, -19.95f);
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, center), "Hitbox before the near clip plane blocked the cursor.");
            f.Hitbox.transform.position = new Vector3(0f, 0f, 85f);
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, center), "Hitbox beyond the far clip plane blocked the cursor.");
            f.Hitbox.transform.position = new Vector3(0f, 0f, -25f);
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, center), "Hitbox behind the camera blocked the cursor.");
        }
    }

    private static void RegistryTracksEnabledObjects()
    {
        using (var f = new Fixture())
        {
            Vector2 point = f.ScreenPoint(Vector2.zero);
            Require(WindowPointerHitbox.ContainsAny(f.Camera, point), "Enabled hitbox was not registered.");
            f.Hitbox.enabled = false;
            Require(!WindowPointerHitbox.ContainsAny(f.Camera, point), "Disabled hitbox remained interactive.");
            f.Hitbox.enabled = true;
            Require(WindowPointerHitbox.ContainsAny(f.Camera, point), "Re-enabled hitbox did not register again.");
            f.Parent.gameObject.SetActive(false);
            Require(!WindowPointerHitbox.ContainsAny(f.Camera, point), "Inactive parent left a hitbox interactive.");
            f.Parent.gameObject.SetActive(true);
            Require(WindowPointerHitbox.ContainsAny(f.Camera, point), "Reactivated hitbox did not register again.");
            UnityEngine.Object.DestroyImmediate(f.Hitbox.gameObject);
            Require(!WindowPointerHitbox.ContainsAny(f.Camera, point), "Destroyed hitbox remained registered.");
        }
    }

    private static void DegenerateShapesAndParallelPlanesDoNotHit()
    {
        using (var f = new Fixture())
        {
            f.Hitbox.size = new Vector2(0f, 1f);
            Require(!f.HitsOffset(Vector2.zero), "A zero-width rectangle blocked the cursor.");
            f.Hitbox.shape = WindowPointerHitbox.Shape.Circle;
            f.Hitbox.radius = 0f;
            Require(!f.HitsOffset(Vector2.zero), "A zero-radius circle blocked the cursor.");
            f.Hitbox.radius = 1f;
            f.Hitbox.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Require(!f.Hitbox.ContainsScreenPoint(f.Camera, new Vector2(400f, 300f)), "A plane parallel to the pointer ray produced a hit.");
            Require(!f.Hitbox.ContainsScreenPoint(null, new Vector2(400f, 300f)), "A missing camera produced a hit.");
        }
    }

    private static void UIUsesCurrentRaycastSettings()
    {
        EventSystem previousEventSystem = EventSystem.current;
        var pausedRaycasters = new List<GraphicRaycaster>();
        var root = new GameObject("Window Pointer UI Checks") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            // EventSystem.RaycastAll sees every active canvas, including the
            // open scene. Restore all of these immediately in the finally block.
            foreach (GraphicRaycaster existing in UnityEngine.Object.FindObjectsByType<GraphicRaycaster>())
                if (existing.isActiveAndEnabled)
                {
                    pausedRaycasters.Add(existing);
                    existing.enabled = false;
                }
            var controller = root.AddComponent<TransparentWindowController>();
            var eventObject = new GameObject("Temporary Event System", typeof(EventSystem));
            eventObject.transform.SetParent(root.transform, false);
            EventSystem.current = eventObject.GetComponent<EventSystem>();
            var canvasObject = new GameObject("Temporary Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var imageObject = new GameObject("Pointer Target", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            imageObject.transform.SetParent(canvasObject.transform, false);
            var image = imageObject.GetComponent<Image>();
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            var group = imageObject.GetComponent<CanvasGroup>();
            Canvas.ForceUpdateCanvases();
            Vector2 point = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Require(controller.IsPointerOverUI(point), "UI Raycast Target did not block the cursor.");
            image.raycastTarget = false;
            Require(!controller.IsPointerOverUI(point), "Decorative UI kept blocking after Raycast Target was disabled.");
            image.raycastTarget = true;
            group.blocksRaycasts = false;
            Require(!controller.IsPointerOverUI(point), "CanvasGroup.blocksRaycasts was ignored.");
            group.blocksRaycasts = true;
            image.enabled = false;
            Require(!controller.IsPointerOverUI(point), "A disabled graphic blocked the cursor.");
            image.enabled = true;
            imageObject.SetActive(false);
            Require(!controller.IsPointerOverUI(point), "An inactive UI object blocked the cursor.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach (GraphicRaycaster raycaster in pausedRaycasters)
                if (raycaster != null) raycaster.enabled = true;
            EventSystem.current = previousEventSystem;
        }
    }

    private sealed class Fixture : IDisposable
    {
        public readonly Camera Camera;
        public readonly WindowPointerHitbox Hitbox;
        public readonly Transform Parent;
        private readonly GameObject root;

        public Fixture()
        {
            // Isolate registry checks from hitboxes already placed in the open
            // scene, without disabling or changing any of the user's objects.
            int usedLayers = 0;
            foreach (WindowPointerHitbox existing in UnityEngine.Object.FindObjectsByType<WindowPointerHitbox>(FindObjectsInactive.Include))
                usedLayers |= 1 << existing.gameObject.layer;
            int layer = 31;
            while (layer >= 0 && (usedLayers & (1 << layer)) != 0) layer--;
            Require(layer >= 0, "Pointer checks need one layer without existing hitboxes for isolation.");

            root = new GameObject("Window Pointer Checks") { hideFlags = HideFlags.HideAndDontSave };
            var cameraObject = new GameObject("Pointer Check Camera");
            cameraObject.transform.SetParent(root.transform, false);
            Camera = cameraObject.AddComponent<Camera>();
            Camera.transform.position = new Vector3(0f, 0f, -20f);
            Camera.orthographic = true;
            Camera.orthographicSize = 6f;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 100f;
            Camera.pixelRect = new Rect(0f, 0f, 800f, 600f);
            Camera.aspect = 4f / 3f;
            Camera.cullingMask = 1 << layer;

            Parent = new GameObject("Hitbox Parent").transform;
            Parent.SetParent(root.transform, false);
            var shape = new GameObject("No Physics Hitbox") { layer = layer };
            shape.transform.SetParent(Parent, false);
            Hitbox = shape.AddComponent<WindowPointerHitbox>();
        }

        public Vector2 ScreenPoint(Vector2 localPoint)
        {
            return Camera.WorldToScreenPoint(Hitbox.transform.TransformPoint(localPoint));
        }

        public bool HitsOffset(Vector2 offset)
        {
            return Hitbox.ContainsScreenPoint(Camera, ScreenPoint(Hitbox.center + offset));
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(root);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(float expected, float actual, string message)
    {
        Require(Mathf.Abs(expected - actual) < 0.00001f, message);
    }
}
#endif
