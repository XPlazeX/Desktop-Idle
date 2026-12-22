#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>Checks actual prefab behaviour and containment without Play Mode or physics.</summary>
public static class SoulBehaviourChecks
{
    [MenuItem("Tools/BEC/Run Soul Behaviour Checks")]
    public static void RunChecks()
    {
        Action[] checks =
        {
            TrapFiltersOnlyOutwardVelocity,
            FastSoulsCannotEscape,
            CursorRadiiAndIrritationAreIndependent,
            CursorSpeedCanAccelerateAndStop,
            CursorDeflectionHasBothSigns,
            InertiaAlsoAffectsCursorMotion,
            PureOrbitWorksWithoutWandering,
            CenterAttractionRespectsRadiusAndInertia,
            ArmedStopsAllBehaviourBeforeCallbacks,
            CreationScalePreservesPrefabScale
        };
        foreach (Action check in checks)
        {
            check();
            Debug.Log("Soul behaviour check passed: " + check.Method.Name);
        }
        Debug.Log("Soul behaviour checks passed: " + checks.Length + "/" + checks.Length + ".");
    }

    private static void TrapFiltersOnlyOutwardVelocity()
    {
        using (var f = new Fixture())
        {
            Vector2 outward = f.Trap.FilterVelocity(new Vector3(1f, 0f, 0f), new Vector2(3f, 4f));
            Near(0f, outward.x, "Outward velocity was not stopped at the boundary.");
            Near(4f, outward.y, "Tangential velocity was reduced.");
            Vector2 inward = f.Trap.FilterVelocity(new Vector3(1f, 0f, 0f), new Vector2(-3f, 4f));
            Near(-3f, inward.x, "Inward movement was resisted.");
            Near(4f, inward.y, "Tangential component of inward movement changed.");
            Vector2 central = f.Trap.FilterVelocity(new Vector3(0.1f, 0f, 0f), new Vector2(3f, 4f));
            Near(3f, central.x, "The free inner area resisted movement.");
            Vector2 edge = f.Trap.FilterVelocity(new Vector3(0.9f, 0f, 0f), new Vector2(3f, 4f));
            Require(edge.x > 0f && edge.x < 3f, "Outward resistance did not increase near the edge.");
            Near(4f, edge.y, "Edge resistance affected tangent movement.");
        }
    }

    private static void FastSoulsCannotEscape()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "wanderingSpeed", 100f);
            f.Float(f.Soul, "orbitAngularSpeed", 1000f);
            f.Float(f.Soul, "cursorSpeedMultiplier", 3f);
            f.Float(f.Soul, "cursorDeflectionRadius", 100f);
            f.Float(f.Soul, "cursorDeflectionSpeed", 1000f);
            for (int i = 0; i < 200; i++)
            {
                Vector3 cursor = i % 2 == 0 ? f.Soul.transform.position : new Vector3(2f, -2f, 0f);
                f.Soul.TickFreeBehaviour(0.3f, cursor);
                float distance = ((Vector2)(f.Soul.transform.position - f.Trap.Center)).magnitude;
                Require(!float.IsNaN(distance) && distance <= f.Trap.Radius + 0.00001f,
                    "A fast step or coincident cursor moved the soul outside its trap.");
            }
        }
    }

    private static void CursorRadiiAndIrritationAreIndependent()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "cursorDeflectionRadius", 0.5f);
            f.Float(f.Soul, "cursorDeflectionSpeed", 4f);
            int irritations = 0;
            f.Soul.Irritated += () => irritations++;
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right);
            Require(irritations == 1 && f.Soul.IsIrritated, "Entering the speed zone did not signal irritation.");
            Near(0f, f.Soul.CurrentVelocity.magnitude, "Cursor deflection started outside its own radius.");
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right);
            Require(irritations == 1, "Irritated fired every frame while inside the same zone.");
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right * 0.25f);
            Require(f.Soul.CurrentVelocity.x < 0f && irritations == 1,
                "The smaller deflection zone was not independent from irritation detection.");
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right * 10f);
            Require(!f.Soul.IsIrritated, "Leaving both zones did not clear irritation.");
            f.Soul.TickFreeBehaviour(0.01f, f.Soul.transform.position + Vector3.right);
            Require(irritations == 2, "Re-entering a cursor zone did not signal irritation again.");
        }
    }

    private static void CursorSpeedCanAccelerateAndStop()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "wanderingSpeed", 2f);
            f.Soul.TickFreeBehaviour(0.01f);
            Near(2f, f.Soul.CurrentVelocity.magnitude, "Passive speed was incorrect.");
            f.Soul.transform.position = f.Trap.Center;
            f.Float(f.Soul, "cursorSpeedMultiplier", 3f);
            f.Soul.TickFreeBehaviour(0.01f, f.Trap.Center + Vector3.right);
            Near(4f, f.Soul.CurrentVelocity.magnitude, "Cursor distance did not interpolate the passive speed multiplier.");
            f.Float(f.Soul, "cursorSpeedMultiplier", 0f);
            f.Soul.TickFreeBehaviour(0.01f, f.Soul.transform.position);
            Near(0f, f.Soul.CurrentVelocity.magnitude, "A zero multiplier at the cursor did not stop passive movement.");
        }
    }

    private static void CursorDeflectionHasBothSigns()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "cursorDeflectionRadius", 2f);
            f.Float(f.Soul, "cursorDeflectionSpeed", 4f);
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right);
            Near(-2f, f.Soul.CurrentVelocity.x, "Positive deflection did not repel the soul.");
            f.Soul.transform.position = f.Trap.Center;
            f.Float(f.Soul, "cursorDeflectionSpeed", -4f);
            f.Soul.TickFreeBehaviour(0.01f, Vector3.right);
            Near(2f, f.Soul.CurrentVelocity.x, "Negative deflection did not attract the soul.");
            f.Soul.transform.position = f.Trap.Center;
            f.Soul.TickFreeBehaviour(0.01f, f.Trap.Center);
            Near(0f, f.Soul.CurrentVelocity.magnitude, "Attraction pushed the soul away after reaching the cursor.");
        }
    }

    private static void InertiaAlsoAffectsCursorMotion()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "movementInertia", 1f);
            f.Float(f.Soul, "wanderingSpeed", 1f);
            f.Float(f.Soul, "cursorSpeedMultiplier", 3f);
            float response = 1f - Mathf.Exp(-0.1f);
            f.Soul.TickFreeBehaviour(0.1f, f.Trap.Center);
            Near(3f * response, f.Soul.CurrentVelocity.magnitude, "Cursor acceleration bypassed common inertia.");
            f.Soul.StopFreeBehaviour();
            f.Soul.EnterTrap(f.Trap);
            f.Float(f.Soul, "wanderingSpeed", 0f);
            f.Float(f.Soul, "cursorDeflectionRadius", 2f);
            f.Float(f.Soul, "cursorDeflectionSpeed", 2f);
            f.Soul.TickFreeBehaviour(0.1f, Vector3.right);
            Near(-response, f.Soul.CurrentVelocity.x, "Cursor deflection bypassed common inertia.");
        }
    }

    private static void PureOrbitWorksWithoutWandering()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "orbitAngularSpeed", 90f);
            f.Float(f.Soul, "orbitRadius", 0.4f);
            f.Float(f.Soul, "orbitRadiusResponse", 4f);
            f.Float(f.Soul, "movementInertia", 0.1f);
            for (int i = 0; i < 400; i++) f.Soul.TickFreeBehaviour(0.01f);
            Vector3 first = f.Soul.transform.position;
            for (int i = 0; i < 200; i++) f.Soul.TickFreeBehaviour(0.01f);
            float radius = Vector3.Distance(f.Soul.transform.position, f.Trap.Center);
            Require(radius > 0.1f && radius < 0.8f, "Orbit-only behaviour stayed at the center or ran into the boundary.");
            Require(Vector3.Distance(first, f.Soul.transform.position) > 0.2f,
                "Orbit-only behaviour did not continue rotating around the center.");
        }
    }

    private static void CenterAttractionRespectsRadiusAndInertia()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "centerAttractionStrength", 2f);
            f.Float(f.Soul, "centerAttractionRadius", 0.2f);
            f.Soul.transform.position = new Vector3(0.8f, 0f, 0f);
            f.Soul.TickFreeBehaviour(0.1f);
            Require(f.Soul.CurrentVelocity.x < 0f && f.Soul.transform.position.x < 0.8f,
                "Attraction did not draw an otherwise stationary soul toward the center.");
            f.Soul.transform.position = new Vector3(0.1f, 0f, 0f);
            f.Soul.TickFreeBehaviour(0.1f);
            Near(0f, f.Soul.CurrentVelocity.magnitude, "Attraction continued inside the resting radius.");

            f.Soul.StopFreeBehaviour();
            f.Soul.EnterTrap(f.Trap);
            f.Float(f.Soul, "movementInertia", 1f);
            f.Soul.transform.position = new Vector3(0.8f, 0f, 0f);
            f.Soul.TickFreeBehaviour(0.1f);
            Require(f.Soul.CurrentVelocity.x < 0f && f.Soul.CurrentVelocity.magnitude < 0.2f,
                "Center attraction bypassed common movement inertia.");

            f.Float(f.Soul, "centerAttractionStrength", 0f);
            f.Float(f.Soul, "movementInertia", 0f);
            f.Soul.TickFreeBehaviour(0.1f);
            Near(0f, f.Soul.CurrentVelocity.magnitude, "Zero attraction strength did not disable the pull.");
        }
    }

    private static void ArmedStopsAllBehaviourBeforeCallbacks()
    {
        using (var f = new Fixture())
        {
            f.Float(f.Soul, "wanderingSpeed", 1f);
            int irritations = 0;
            int arms = 0;
            bool observerSawStopped = false;
            f.Soul.Irritated += () => irritations++;
            f.Soul.TickFreeBehaviour(0.01f, f.Trap.Center);
            f.Soul.SoulArmed += () =>
            {
                arms++;
                observerSawStopped = !f.Soul.IsFreeInTrap && !f.Soul.IsIrritated && f.Soul.CurrentVelocity == Vector2.zero;
            };
            f.Soul.Arm();
            f.Soul.Arm();
            Vector3 before = f.Soul.transform.position;
            f.Soul.TickFreeBehaviour(1f, before);
            f.Soul.EnterTrap(f.Trap);
            Require(arms == 1 && observerSawStopped && !f.Soul.IsFreeInTrap,
                "Arming did not atomically and permanently stop free behaviour.");
            Require(irritations == 1 && f.Soul.transform.position == before,
                "An armed soul still moved or reacted to the cursor.");
        }
    }

    private static void CreationScalePreservesPrefabScale()
    {
        using (var f = new Fixture())
        {
            f.Soul.StopFreeBehaviour();
            var original = new Vector3(2f, -3f, 0.5f);
            f.Soul.transform.localScale = original;
            f.Soul.SetCreationScale(0f);
            Require(f.Soul.transform.localScale == Vector3.zero, "New souls did not start at zero scale.");
            f.Soul.SetCreationScale(0.5f);
            Require(f.Soul.transform.localScale == original * 0.5f, "Partial growth lost the prefab's original scale.");
            f.Soul.SetCreationScale(0.25f);
            f.Soul.SetCreationScale(1f);
            Require(f.Soul.transform.localScale == original && !f.Soul.IsFreeInTrap,
                "Growth recaptured an intermediate scale or enabled free behaviour prematurely.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(float expected, float actual, string message) =>
        Require(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < 0.0001f, message);

    private sealed class Fixture : IDisposable
    {
        private readonly GameObject trapObject = new GameObject("Trap behaviour check") { hideFlags = HideFlags.HideAndDontSave };
        private readonly GameObject soulObject = new GameObject("Soul behaviour check") { hideFlags = HideFlags.HideAndDontSave };
        public readonly SoulTrap Trap;
        public readonly SoulObject Soul;

        public Fixture()
        {
            Trap = trapObject.AddComponent<SoulTrap>();
            Soul = soulObject.AddComponent<SoulObject>();
            Float(Trap, "radius", 1f);
            Float(Soul, "wanderingSpeed", 0f);
            Float(Soul, "orbitAngularSpeed", 0f);
            Float(Soul, "movementInertia", 0f);
            Float(Soul, "centerAttractionStrength", 0f);
            Float(Soul, "directionChangeInterval", 100f);
            Float(Soul, "cursorSpeedRadius", 2f);
            Float(Soul, "cursorSpeedMultiplier", 1f);
            Float(Soul, "cursorDeflectionRadius", 0f);
            Float(Soul, "cursorDeflectionSpeed", 0f);
            Soul.EnterTrap(Trap);
        }

        public void Float(UnityEngine.Object target, string property, float value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty field = serialized.FindProperty(property);
            Require(field != null, "Missing behaviour setting: " + property);
            field.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(soulObject);
            UnityEngine.Object.DestroyImmediate(trapObject);
        }
    }
}
#endif
