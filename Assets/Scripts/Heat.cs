using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Visual heat only: immediate heating, gradual cooling and independent sprite layers.</summary>
[DisallowMultipleComponent]
public class Heat : MonoBehaviour
{
    [Serializable]
    public sealed class HeatLayer
    {
        public SpriteRenderer spriteRenderer;
        [Min(0f)] public float startLayerValue = 2f;
        [Min(0f)] public float topLayerValue = 10f;
        [Tooltip("Color at the layer's normalized progress from 0 to 1.")]
        public Gradient colorProgression = new Gradient();
        [Tooltip("Multiplier of the sprite's original local scale; 1 preserves its authored size.")]
        public AnimationCurve scaleProgression = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [NonSerialized] private SpriteRenderer _scaleRenderer;
        [NonSerialized] private Vector3 _baseScale;

        internal void CacheBaseScale()
        {
            if (spriteRenderer == null || _scaleRenderer == spriteRenderer) return;
            _scaleRenderer = spriteRenderer;
            _baseScale = spriteRenderer.transform.localScale;
        }

        internal void Apply(float relativePower)
        {
            if (spriteRenderer == null) return;
            float t = topLayerValue > startLayerValue
                ? Mathf.InverseLerp(startLayerValue, topLayerValue, relativePower)
                : (relativePower >= startLayerValue ? 1f : 0f);
            if (colorProgression != null) spriteRenderer.color = colorProgression.Evaluate(t);
            float scale = scaleProgression != null ? scaleProgression.Evaluate(t) : t;
            spriteRenderer.transform.localScale = _baseScale * Mathf.Max(0f, scale);
        }
    }

    [SerializeField, Tooltip("Optional. Without a BEC source, feed relative power through SetRelativePower.")]
    private BigEtherCollider colliderLogic;
    [SerializeField, Min(0f), Tooltip("Relative power units lost per second while cooling. Zero holds the current visual heat.")]
    private float coolingSpeed = 1f;
    [SerializeField] private List<HeatLayer> layers = new List<HeatLayer>();

    private float _relativePower;
    public float DisplayedRelativePower { get; private set; }

    public void Configure(BigEtherCollider source) => colliderLogic = source;

    /// <summary>Manual input when Collider Logic is unassigned. Supply CurrentPower / EffectiveRange, without clamping to 1.</summary>
    public void SetRelativePower(float relativePower)
    {
        if (relativePower < 0f || float.IsNaN(relativePower) || float.IsInfinity(relativePower))
            throw new ArgumentOutOfRangeException(nameof(relativePower));
        _relativePower = relativePower;
    }

    private void OnEnable() => ApplyVisuals();
    private void LateUpdate() => Tick(Time.deltaTime);

    /// <summary>Advances only the visual cache; never changes BEC power, rewards or upgrades.</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        float target = colliderLogic != null ? colliderLogic.CurrentPower / colliderLogic.EffectiveRange : _relativePower;
        target = Mathf.Max(0f, target);
        DisplayedRelativePower = target >= DisplayedRelativePower
            ? target
            : Mathf.MoveTowards(DisplayedRelativePower, target, Mathf.Max(0f, coolingSpeed) * deltaTime);
        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        if (layers == null) return;
        // Cache before applying any layer, so scales never compound between frames or enable cycles.
        foreach (HeatLayer layer in layers) layer?.CacheBaseScale();
        foreach (HeatLayer layer in layers) layer?.Apply(DisplayedRelativePower);
    }
}
