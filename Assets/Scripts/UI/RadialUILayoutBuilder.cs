using System;
using UnityEngine;

public class RadialUILayoutBuilder : MonoBehaviour
{
    [SerializeField] private Transform center;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField, Min(0f), Tooltip("Radius in the center transform's local XY plane.")]
    private float placeRadius = 3f;
    [SerializeField, Min(0f)] private float placementDuration = 0.4f;
    [SerializeField, Min(0f)] private float clearDuration = 0.25f;

    private enum AnimationState { Idle, Placing, Clearing }
    private AnimationState _state;
    private RectTransform[] _instances = Array.Empty<RectTransform>();
    private Vector3[] _landingPositions = Array.Empty<Vector3>();
    private Vector3 _startPosition;
    private float _elapsed;
    private float _clearStartAlpha;

    public bool IsClearing => _state == AnimationState.Clearing;
    public bool IsPlacing => _state == AnimationState.Placing;
    public int InstanceCount => _instances.Length;

    private void Awake() => EnsureCanvasGroup();

    /// <summary>
    /// Replaces the previous layout and immediately returns its clones in sector order.
    /// Zero degrees points up; positive angles rotate counterclockwise around center.
    /// Clockwise order starts at the sector's left edge when centerAngle is zero.
    /// All clones belong to canvasGroup; their original local rotation and scale are retained.
    /// </summary>
    public GameObject[] Place(Transform pivot, RectTransform placingRect, int count,
        float centerAngle, float stepAngle, bool clockwiseStart = true)
    {
        if (pivot == null) throw new ArgumentNullException(nameof(pivot));
        if (placingRect == null) throw new ArgumentNullException(nameof(placingRect));
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (float.IsNaN(centerAngle) || float.IsInfinity(centerAngle))
            throw new ArgumentOutOfRangeException(nameof(centerAngle));
        if (stepAngle < 0f || float.IsNaN(stepAngle) || float.IsInfinity(stepAngle))
            throw new ArgumentOutOfRangeException(nameof(stepAngle));

        // Preserve the launch point before removing a previous layout that might contain pivot.
        Vector3 spawnPosition = pivot.position;
        ClearImmediately();
        canvasGroup.alpha = 1f;
        SetInteraction(false);

        Transform parent = canvasGroup.transform;
        Transform layoutCenter = center != null ? center : transform;
        _startPosition = parent.InverseTransformPoint(spawnPosition);
        _instances = new RectTransform[count];
        _landingPositions = new Vector3[count];
        var objects = new GameObject[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = CalculateOffset(i, count, centerAngle, stepAngle, clockwiseStart, placeRadius);
            _landingPositions[i] = parent.InverseTransformPoint(layoutCenter.TransformPoint(offset));
            RectTransform instance = Instantiate(placingRect, parent, false);
            _instances[i] = instance;
            instance.localPosition = _startPosition;
            objects[i] = instance.gameObject;
            instance.gameObject.SetActive(true);
        }

        _elapsed = 0f;
        _state = AnimationState.Placing;
        if (count == 0 || placementDuration <= 0f || !isActiveAndEnabled) FinishPlacement();
        return objects;
    }

    private static Vector3 CalculateOffset(int index, int count, float centerAngle,
        float stepAngle, bool clockwiseStart, float radius)
    {
        float offset = ((count - 1) * 0.5f - index) * stepAngle;
        float angle = (centerAngle + (clockwiseStart ? offset : -offset)) * Mathf.Deg2Rad;
        return new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f) * radius;
    }

    public void Clear()
    {
        EnsureCanvasGroup();
        if (IsClearing) return;
        SetInteraction(false);
        _clearStartAlpha = canvasGroup.alpha;
        _elapsed = 0f;
        _state = AnimationState.Clearing;
        if (_instances.Length == 0 || clearDuration <= 0f || !isActiveAndEnabled) FinishClear();
    }

    /// <summary>Cancels either animation and removes only the clones owned by this builder.</summary>
    public void ClearImmediately()
    {
        EnsureCanvasGroup();
        SetInteraction(false);
        FinishClear();
    }

    private void Update() => Tick(Time.unscaledDeltaTime);

    /// <summary>Advances the animation; also usable by deterministic editor checks.</summary>
    public void Tick(float deltaTime)
    {
        if (_state == AnimationState.Idle) return;
        _elapsed += Mathf.Max(0f, deltaTime);
        float duration = _state == AnimationState.Placing ? placementDuration : clearDuration;
        float t = duration > 0f ? Mathf.Clamp01(_elapsed / duration) : 1f;
        float eased = Mathf.SmoothStep(0f, 1f, t);
        if (_state == AnimationState.Placing)
        {
            for (int i = 0; i < _instances.Length; i++)
                if (_instances[i] != null)
                    _instances[i].localPosition = Vector3.LerpUnclamped(_startPosition, _landingPositions[i], eased);
            if (t >= 1f) FinishPlacement();
        }
        else
        {
            canvasGroup.alpha = Mathf.Lerp(_clearStartAlpha, 0f, eased);
            if (t >= 1f) FinishClear();
        }
    }

    private void FinishPlacement()
    {
        for (int i = 0; i < _instances.Length; i++)
            if (_instances[i] != null) _instances[i].localPosition = _landingPositions[i];
        _state = AnimationState.Idle;
        SetInteraction(true);
    }

    private void FinishClear()
    {
        _state = AnimationState.Idle;
        DestroyInstances();
        canvasGroup.alpha = 0f;
        SetInteraction(false);
    }

    private void DestroyInstances()
    {
        // Destroy is deferred in Play Mode. Hide old clones immediately so the next layout is clean.
        RectTransform[] instances = _instances;
        _instances = Array.Empty<RectTransform>();
        _landingPositions = Array.Empty<Vector3>();
        foreach (RectTransform instance in instances)
        {
            if (instance == null) continue;
            instance.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(instance.gameObject);
            else DestroyImmediate(instance.gameObject);
        }
    }

    private void EnsureCanvasGroup()
    {
        if (canvasGroup != null) return;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void SetInteraction(bool enabled)
    {
        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }

    private void OnDisable()
    {
        // A disabled behaviour cannot finish an animation; do not leave its group locked.
        if (_state == AnimationState.Placing) FinishPlacement();
        else if (_state == AnimationState.Clearing) FinishClear();
    }

    private void OnDestroy() => DestroyInstances();
}
