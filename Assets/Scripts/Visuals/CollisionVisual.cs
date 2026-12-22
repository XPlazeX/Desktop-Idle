using System.Collections.Generic;
using UnityEngine;

/// <summary>A temporary procedural burst; subscribes only to completed collision results.</summary>
public class CollisionVisual : MonoBehaviour
{
    [SerializeField] private CollisionProcessor processor;
    [SerializeField] private Transform origin;
    [SerializeField] private BigEtherColliderVisual colliderVisual;
    [SerializeField, Min(0.05f)] private float duration = 0.65f;
    [SerializeField, Min(0.1f)] private float maximumRadius = 1.8f;
    [SerializeField] private Color color = new Color(0.7f, 1f, 0.9f, 1f);
    private CollisionProcessor _subscribedProcessor;
    private Material _material;
    private readonly List<Burst> _bursts = new List<Burst>();

    private sealed class Burst
    {
        public LineRenderer Line;
        public float Age;
    }

    public void Configure(CollisionProcessor source, Transform collisionOrigin, BigEtherColliderVisual becVisual = null)
    {
        Unsubscribe();
        processor = source;
        origin = collisionOrigin;
        colliderVisual = becVisual;
        if (Application.isPlaying && isActiveAndEnabled) Subscribe();
    }

    private void OnEnable() => Subscribe();
    private void OnDisable()
    {
        Unsubscribe();
        ClearBursts();
    }

    private void Subscribe()
    {
        if (processor == null || _subscribedProcessor == processor) return;
        Unsubscribe();
        _subscribedProcessor = processor;
        processor.CollisionProcessed += OnCollision;
    }

    private void Unsubscribe()
    {
        if (_subscribedProcessor == null) return;
        _subscribedProcessor.CollisionProcessed -= OnCollision;
        _subscribedProcessor = null;
    }

    private void OnCollision(CollisionResult result)
    {
        // Covers scenes that use the reactor/preaccelerator previews without a BEC view.
        SoulVisualUtility.DestroyObjects(result.Pair);
        if (_material == null) _material = SoulVisualUtility.CreateLineMaterial();
        var burstObject = new GameObject("Collision preview burst");
        burstObject.transform.SetParent(transform, false);
        if (colliderVisual == null) colliderVisual = GetComponent<BigEtherColliderVisual>();
        burstObject.transform.position = colliderVisual != null ? colliderVisual.ResolvedCollisionPosition :
            (origin != null ? origin.position : transform.position);
        var line = burstObject.AddComponent<LineRenderer>();
        line.sharedMaterial = _material;
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = 0.1f;
        line.startColor = line.endColor = color;
        line.sortingOrder = 20;
        line.positionCount = 64;
        for (int i = 0; i < 64; i++)
        {
            float angle = i * Mathf.PI * 2f / 64;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
        }
        burstObject.transform.localScale = Vector3.one * 0.05f;
        _bursts.Add(new Burst { Line = line });
    }

    private void Update()
    {
        if (_subscribedProcessor != processor) Subscribe();
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            Burst burst = _bursts[i];
            burst.Age += Time.deltaTime;
            float t = Mathf.Clamp01(burst.Age / Mathf.Max(0.05f, duration));
            if (burst.Line == null || t >= 1f)
            {
                if (burst.Line != null) Destroy(burst.Line.gameObject);
                _bursts.RemoveAt(i);
                continue;
            }
            burst.Line.transform.localScale = Vector3.one * Mathf.Lerp(0.05f, maximumRadius, 1f - (1f - t) * (1f - t));
            Color faded = color;
            faded.a *= 1f - t;
            burst.Line.startColor = burst.Line.endColor = faded;
            burst.Line.widthMultiplier = Mathf.Lerp(0.1f, 0.01f, t);
        }
    }

    private void ClearBursts()
    {
        foreach (Burst burst in _bursts) if (burst.Line != null) Destroy(burst.Line.gameObject);
        _bursts.Clear();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        ClearBursts();
        if (_material != null) Destroy(_material);
    }
}
