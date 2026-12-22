#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Deterministic heat checks on temporary sprites, without Play Mode or scene changes.</summary>
public static class HeatChecks
{
    [MenuItem("Tools/BEC/Run Heat Checks")]
    public static void RunChecks()
    {
        IndependentLayerRangesAndOriginalScales();
        CoolingIsLinearAndNeverFallsBelowActualPower();
        SourceUsesUnclampedRelativePowerWithoutChangingBEC();
        Debug.Log("Heat checks passed: 3/3.");
    }

    private static void IndependentLayerRangesAndOriginalScales()
    {
        using (var f = new Fixture())
        {
            Heat.HeatLayer first = f.Layer(2f, 10f, new Vector3(2f, 3f, 1f));
            Heat.HeatLayer second = f.Layer(5f, 20f, Vector3.one * 4f);
            Heat.HeatLayer third = f.Layer(10f, 30f, Vector3.one * 6f);
            Set(f.Visual, "layers", new List<Heat.HeatLayer> { first, second, third, null, new Heat.HeatLayer() });
            f.Visual.Tick(0f);
            Near(0f, first.spriteRenderer.color.a, "A layer reacted before its lower threshold.");
            f.Visual.SetRelativePower(6f);
            f.Visual.Tick(0f);
            Near(0.5f, first.spriteRenderer.color.a, "The 2..10 layer did not evaluate at 0.5 for relative power 6.");
            Near(1f / 15f, second.spriteRenderer.color.a, "The second layer reused the first layer's progress.");
            Near(0f, third.spriteRenderer.color.a, "The third layer reacted below its threshold.");
            Near(2f, first.spriteRenderer.transform.localScale.x, "Scale curve was not applied relative to the authored scale.");
            Near(3f, first.spriteRenderer.transform.localScale.y, "Nonuniform original scale was lost.");
            f.Visual.Tick(0f);
            Near(2f, first.spriteRenderer.transform.localScale.x, "Scale compounded between updates.");
            f.Visual.SetRelativePower(40f);
            f.Visual.Tick(0f);
            Near(1f, first.spriteRenderer.color.a, "A layer did not clamp at its upper threshold.");
            Near(4f, first.spriteRenderer.transform.localScale.x, "Curve outputs above 1 were incorrectly clamped.");
            Near(12f, third.spriteRenderer.transform.localScale.x, "A higher-range layer did not reach its maximum.");
        }
    }

    private static void CoolingIsLinearAndNeverFallsBelowActualPower()
    {
        using (var f = new Fixture())
        {
            Set(f.Visual, "coolingSpeed", 2f);
            f.Visual.SetRelativePower(10f);
            f.Visual.Tick(0f);
            Near(10f, f.Visual.DisplayedRelativePower, "Heating did not follow actual power immediately.");
            f.Visual.SetRelativePower(0f);
            f.Visual.Tick(1.5f);
            Near(7f, f.Visual.DisplayedRelativePower, "Cooling did not use relative units per second.");
            f.Visual.SetRelativePower(6f);
            f.Visual.Tick(10f);
            Near(6f, f.Visual.DisplayedRelativePower, "Cooling fell below the current actual power.");
            f.Visual.SetRelativePower(20f);
            f.Visual.Tick(0f);
            Near(20f, f.Visual.DisplayedRelativePower, "Reheating was limited by cooling speed.");
            f.Visual.SetRelativePower(0f);
            f.Visual.Tick(1f);
            float oneStep = f.Visual.DisplayedRelativePower;
            f.Visual.SetRelativePower(20f);
            f.Visual.Tick(0f);
            f.Visual.SetRelativePower(0f);
            f.Visual.Tick(0.5f);
            f.Visual.Tick(0.5f);
            Near(oneStep, f.Visual.DisplayedRelativePower, "Cooling depended on frame subdivision.");
            Set(f.Visual, "coolingSpeed", 0f);
            f.Visual.Tick(100f);
            Near(oneStep, f.Visual.DisplayedRelativePower, "Zero cooling speed did not preserve visual heat.");
        }
    }

    private static void SourceUsesUnclampedRelativePowerWithoutChangingBEC()
    {
        using (var f = new Fixture())
        {
            StatsProfile profile = ScriptableObject.CreateInstance<StatsProfile>();
            try
            {
                Set(profile, "baseEffectiveRange", 10f);
                Set(profile, "stepGeneration", 1f);
                Upgrades upgrades = f.Root.AddComponent<Upgrades>();
                upgrades.Configure(profile);
                BigEtherCollider bec = f.Root.AddComponent<BigEtherCollider>();
                Set(bec, "upgrades", upgrades);
                typeof(BigEtherCollider).GetProperty(nameof(BigEtherCollider.CurrentPower)).SetValue(bec, 20f);
                f.Visual.Configure(bec);
                f.Visual.Tick(0f);
                Near(2f, f.Visual.DisplayedRelativePower, "Heat reused PowerProgress, which clamps the ratio to 1.");
                typeof(BigEtherCollider).GetProperty(nameof(BigEtherCollider.CurrentPower)).SetValue(bec, 0f);
                f.Visual.Tick(1f);
                Near(1f, f.Visual.DisplayedRelativePower, "Clearing BEC power instantly cleared its visual heat.");
                Near(0f, bec.CurrentPower, "Heat changed gameplay power while cooling.");
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static void Near(float expected, float actual, string message)
    {
        if (float.IsNaN(actual) || Mathf.Abs(expected - actual) > 0.0001f)
            throw new InvalidOperationException(message + " Expected " + expected + ", received " + actual + ".");
    }

    private sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new GameObject("Heat checks") { hideFlags = HideFlags.HideAndDontSave };
        public readonly Heat Visual;

        public Fixture()
        {
            Root.SetActive(false);
            Visual = Root.AddComponent<Heat>();
        }

        public Heat.HeatLayer Layer(float start, float top, Vector3 originalScale)
        {
            var sprite = new GameObject("Heat layer");
            sprite.transform.SetParent(Root.transform, false);
            sprite.transform.localScale = originalScale;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.red, 0f), new GradientColorKey(Color.yellow, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 1f) });
            return new Heat.HeatLayer
            {
                spriteRenderer = sprite.AddComponent<SpriteRenderer>(),
                startLayerValue = start,
                topLayerValue = top,
                colorProgression = gradient,
                scaleProgression = AnimationCurve.Linear(0f, 0f, 1f, 2f)
            };
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(Root);
    }
}
#endif
