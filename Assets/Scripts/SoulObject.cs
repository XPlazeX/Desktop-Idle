using UnityEngine;
using DesktopWindowPrototype;

public class SoulObject : MonoBehaviour
{
    public event System.Action SoulArmed;
    public event System.Action Irritated;

    [Header("Free movement (prefab settings)")]
    [SerializeField, Min(0f)] private float wanderingSpeed = 0.25f;
    [SerializeField, Min(0.01f)] private float directionChangeInterval = 1.2f;
    [SerializeField, Min(0f), Tooltip("Response time in seconds for ALL movement, including cursor reactions. 0 = immediate.")]
    private float movementInertia = 0.3f;

    [Header("Center attraction")]
    [SerializeField, Min(0f), Tooltip("Inward desired-speed gain per unit outside the resting radius. 0 disables attraction.")]
    private float centerAttractionStrength = 1.5f;
    [SerializeField, Min(0f), Tooltip("World-space radius around the trap center with no attraction.")]
    private float centerAttractionRadius = 0.1f;

    [Header("Orbit around the trap")]
    [SerializeField, Tooltip("Signed degrees/second. 0 disables the orbital component.")]
    private float orbitAngularSpeed = 30f;
    [SerializeField, Min(0f)] private float orbitRadius = 0.15f;
    [SerializeField, Min(0f), Tooltip("How strongly the soul seeks the preferred orbital radius.")]
    private float orbitRadiusResponse = 2f;

    [Header("Cursor reaction")]
    [SerializeField] private bool reactToCursor = true;
    [SerializeField, Min(0f)] private float cursorSpeedRadius = 1f;
    [SerializeField, Min(0f), Tooltip("Passive speed multiplier at the cursor. 0 = stop, 1 = unchanged, >1 = accelerate.")]
    private float cursorSpeedMultiplier = 2f;
    [SerializeField, Min(0f)] private float cursorDeflectionRadius = 0.45f;
    [SerializeField, Tooltip("Desired speed away from cursor at contact. Positive = repel, negative = attract.")]
    private float cursorDeflectionSpeed = 0.5f;
    [SerializeField, Tooltip("Optional. Camera.main is used when unassigned.")]
    private Camera cursorCamera;

    private bool _armed;
    private Renderer[] _renderers;
    private Texture2D _ownedTexture;
    private Sprite _ownedSprite;
    private SoulTrap _trap;
    private Vector2 _velocity;
    private Vector2 _wanderDirection;
    private float _timeToDirectionChange;
    private Camera _fallbackCamera;
    private Vector3 _appearanceFullScale;
    private bool _appearanceScaleCaptured;

    public bool IsArmed => _armed;
    public bool IsFreeInTrap => !_armed && _trap != null;
    public bool IsIrritated { get; private set; }
    public Vector2 CurrentVelocity { get; private set; }

    // A normalized factor preserves authored prefab scale, including mirrored/nonuniform roots.
    public void SetCreationScale(float progress)
    {
        if (!_appearanceScaleCaptured)
        {
            _appearanceFullScale = transform.localScale;
            _appearanceScaleCaptured = true;
        }
        transform.localScale = _appearanceFullScale * Mathf.Clamp01(progress);
    }

    public void EnterTrap(SoulTrap trap)
    {
        if (_armed || trap == null || _trap == trap) return;
        StopFreeBehaviour();
        _trap = trap;
        transform.position = trap.Center;
        ChooseDirection();
    }

    public void StopFreeBehaviour()
    {
        _trap = null;
        _velocity = Vector2.zero;
        CurrentVelocity = Vector2.zero;
        IsIrritated = false;
    }

    public void Arm()
    {
        if (_armed) return;
        _armed = true;
        StopFreeBehaviour();
        BecEvents.Raise(SoulArmed);
    }

    private void Update()
    {
        if (!IsFreeInTrap) return;
        Vector3? cursor = TryGetCursorPosition(out Vector3 position) ? position : (Vector3?)null;
        TickFreeBehaviour(Time.deltaTime, cursor);
    }

    public void TickFreeBehaviour(float deltaTime, Vector3? cursorPosition = null)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new System.ArgumentOutOfRangeException(nameof(deltaTime));
        if (!IsFreeInTrap || !isActiveAndEnabled || deltaTime == 0f) return;

        _timeToDirectionChange -= deltaTime;
        if (_timeToDirectionChange <= 0f) ChooseDirection();
        Vector3 position = transform.position;
        Vector2 desired = _wanderDirection * Mathf.Max(0f, wanderingSpeed);
        Vector2 offset = (Vector2)(position - _trap.Center);
        float distanceFromCenter = offset.magnitude;
        if (orbitAngularSpeed != 0f)
        {
            Vector2 radial = distanceFromCenter > 0.00001f ? offset / distanceFromCenter : _wanderDirection;
            Vector2 tangent = new Vector2(-radial.y, radial.x);
            float preferredRadius = Mathf.Clamp(orbitRadius, 0f, _trap.Radius);
            desired += tangent * (distanceFromCenter * orbitAngularSpeed * Mathf.Deg2Rad) +
                radial * ((preferredRadius - distanceFromCenter) * Mathf.Max(0f, orbitRadiusResponse));
        }
        float restingRadius = Mathf.Clamp(centerAttractionRadius, 0f, _trap.Radius);
        if (distanceFromCenter > restingRadius && distanceFromCenter > 0.00001f)
            desired -= offset / distanceFromCenter *
                ((distanceFromCenter - restingRadius) * Mathf.Max(0f, centerAttractionStrength));

        Vector2 deflection = Vector2.zero;
        bool inside = false;
        if (reactToCursor && cursorPosition.HasValue)
        {
            Vector2 away = (Vector2)(position - cursorPosition.Value);
            float distance = away.magnitude;
            float speedInfluence = Influence(distance, cursorSpeedRadius);
            float deflectionInfluence = Influence(distance, cursorDeflectionRadius);
            inside = (cursorSpeedRadius > 0f && distance <= cursorSpeedRadius) ||
                (cursorDeflectionRadius > 0f && distance <= cursorDeflectionRadius);
            desired *= Mathf.Lerp(1f, Mathf.Max(0f, cursorSpeedMultiplier), speedInfluence);
            Vector2 awayDirection = distance > 0.00001f ? away / distance :
                (cursorDeflectionSpeed > 0f ? _wanderDirection : Vector2.zero);
            deflection = awayDirection * (cursorDeflectionSpeed * deflectionInfluence);
        }

        bool entered = inside && !IsIrritated;
        IsIrritated = inside;
        if (entered) BecEvents.Raise(Irritated);
        // An irritation handler may arm, disable or remove the soul.
        if (!IsFreeInTrap || !isActiveAndEnabled) return;

        float response = movementInertia <= 0f ? 1f : 1f - Mathf.Exp(-deltaTime / movementInertia);
        _velocity = Vector2.Lerp(_velocity, desired + deflection, response);
        Vector2 allowedVelocity = _trap.FilterVelocity(position, _velocity);
        Vector3 next = _trap.ContainPosition(position + (Vector3)(allowedVelocity * deltaTime));
        transform.position = next;
        CurrentVelocity = (Vector2)(next - position) / deltaTime;
    }

    private void ChooseDirection()
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        _wanderDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        _timeToDirectionChange = Mathf.Max(0.01f, directionChangeInterval);
    }

    private static float Influence(float distance, float radius) =>
        radius <= 0f ? 0f : Mathf.Clamp01(1f - distance / radius);

    private bool TryGetCursorPosition(out Vector3 position)
    {
        position = default;
        if (!reactToCursor || !TransparentWindowController.TryGetCursorPosition(out Vector2 screenPosition))
            return false;
        Camera camera = cursorCamera;
        if (camera == null)
        {
            if (_fallbackCamera == null) _fallbackCamera = Camera.main;
            camera = _fallbackCamera;
        }
        if (camera == null) return false;
        Ray ray = camera.ScreenPointToRay(screenPosition);
        var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, transform.position.z));
        if (!plane.Raycast(ray, out float distance)) return false;
        position = ray.GetPoint(distance);
        return true;
    }

    private void OnDisable()
    {
        _velocity = Vector2.zero;
        CurrentVelocity = Vector2.zero;
        IsIrritated = false;
    }

    // An armed soul deliberately keeps its existing art until that visual is designed.
    public void SetVisible(bool visible)
    {
        if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer visual in _renderers)
            if (visual != null) visual.enabled = visible;
    }

    public void CreateFallbackVisual(Color color)
    {
        if (GetComponentInChildren<Renderer>() != null) return;
        const int size = 32;
        _ownedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Runtime soul preview", filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (size * 0.5f));
            pixels[y * size + x] = new Color(color.r, color.g, color.b,
                color.a * Mathf.Clamp01((size * 0.46f - distance) / 2f));
        }
        _ownedTexture.SetPixels(pixels);
        _ownedTexture.Apply();
        _ownedSprite = Sprite.Create(_ownedTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 80f);
        var visual = gameObject.AddComponent<SpriteRenderer>();
        visual.sprite = _ownedSprite;
        visual.sortingOrder = 10;
        _renderers = null;
    }

    private void OnDestroy()
    {
        if (_ownedSprite != null) Destroy(_ownedSprite);
        if (_ownedTexture != null) Destroy(_ownedTexture);
    }
}
