#if UNITY_EDITOR
using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Checks real components without modifying the open scene or entering Play Mode.</summary>
public static class GreatAlchemistChecks
{
    [MenuItem("Tools/BEC/Run Great Alchemist Checks")]
    public static void RunChecks()
    {
        Action[] checks =
        {
            FlightAcceleratesCruisesAndBrakes,
            RetargetingPreservesVelocity,
            RotationAndMovementAreIndependent,
            OrbitAcquiresRadiusWithoutTeleporting,
            StateTransitionsAndDisableCleanUp,
            DestroyedStateStopsItsChannel,
            MovingTargetCannotCompleteFromStaleArrival,
            LaserTracksRangeAndCleansUp,
            ServiceWaitsForLaserAndClearsIt,
            MessagesReplaceAndExpire,
            TypingLayoutMaximumsAreUnbounded,
            VisualToolsSwitchObjects
        };
        foreach (Action check in checks)
        {
            check();
            UnityEngine.Debug.Log("Great Alchemist check passed: " + check.Method.Name);
        }
        UnityEngine.Debug.Log("Great Alchemist checks passed: " + checks.Length + "/" + checks.Length);
    }

    public static void RunBatch()
    {
        try { RunChecks(); EditorApplication.Exit(0); }
        catch (Exception exception) { UnityEngine.Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void FlightAcceleratesCruisesAndBrakes()
    {
        foreach (float dt in new[] { 1f / 120f, 1f / 30f, 0.2f })
        using (var f = new Fixture())
        {
            f.Root.transform.position = new Vector3(0f, 0f, 7f);
            Call(f.Controller, "MoveTo", new Vector3(12f, 0f, -5f), null);
            float peak = 0f;
            for (int i = 0; i < Mathf.CeilToInt(18f / dt); i++)
            {
                Vector3 before = f.Controller.Velocity;
                f.Tick(dt);
                float speed = f.Controller.Velocity.magnitude;
                peak = Mathf.Max(peak, speed);
                Require(speed <= 2.0001f, "Flight exceeded the speed limit.");
                Require((f.Controller.Velocity - before).magnitude <= 1.501f * dt, "Flight bypassed acceleration limits.");
                Require(f.Root.transform.position.x <= 12.03f, "Flight overshot its destination.");
            }
            Require(peak > 1.99f, "Long flight never reached cruise speed.");
            Require(f.Controller.HasArrived && f.Controller.Velocity.magnitude < 0.01f, "Flight failed to brake and arrive.");
            Near(7f, f.Root.transform.position.z, 0.0001f, "XY flight changed depth.");
        }
    }

    private static void RetargetingPreservesVelocity()
    {
        using (var f = new Fixture())
        {
            Call(f.Controller, "MoveTo", Vector3.right * 10f, null);
            f.TickFor(2f);
            Vector3 before = f.Controller.Velocity;
            Call(f.Controller, "MoveTo", Vector3.left * 10f, null);
            Require(f.Controller.Velocity == before, "Changing destination reset momentum.");
            f.Tick(0.1f);
            Require((f.Controller.Velocity - before).magnitude <= 0.151f, "Retargeting caused an instantaneous velocity change.");
            Call(f.Controller, "Drift", (object)null);
            before = f.Controller.Velocity;
            f.TickFor(1f);
            Require((f.Controller.Velocity - before).sqrMagnitude < 0.000001f, "Passive drift lost momentum.");
        }
    }

    private static void RotationAndMovementAreIndependent()
    {
        using (var f = new Fixture())
        {
            var fly = f.Child("Fly").AddComponent<GreatAlchemistFlyBehaviour>();
            Set(fly, "targetPosition", Vector3.right * 10f);
            var face = f.Child("Face").AddComponent<GreatAlchemistFaceBehaviour>();
            Set(face, "direction", Vector2.left);
            Call(f.Controller, "ChangeMovementBehaviour", fly);
            Call(f.Controller, "ChangeRotationBehaviour", face);
            f.TickFor(1.5f);
            Require(f.Controller.ActiveMovement == fly && f.Controller.ActiveRotation == face, "Independent channels displaced each other.");
            Require(f.Root.transform.position.x > 0.5f, "Facing left prevented movement to the right.");
            Near(90f, f.Root.transform.eulerAngles.z, 0.1f, "Rotation did not use the configured local forward axis.");
            Call(f.Controller, "ChangeRotationBehaviour", (object)null);
            Require(f.Controller.ActiveMovement == fly, "Stopping rotation stopped translation.");
        }
    }

    private static void OrbitAcquiresRadiusWithoutTeleporting()
    {
        using (var f = new Fixture())
        {
            f.Root.transform.position = new Vector3(6f, 0f, 3f);
            Call(f.Controller, "Orbit", Vector3.zero, 2f, 1f, false, null);
            Vector3 before = f.Root.transform.position;
            f.Tick(1f / 60f);
            Require(Vector3.Distance(before, f.Root.transform.position) < 0.01f, "Orbit entry teleported the actor.");
            f.TickFor(25f);
            float radius = ((Vector2)f.Root.transform.position).magnitude;
            Near(2f, radius, 0.08f, "Orbit failed to settle at the requested radius.");
            Vector3 offset = f.Root.transform.position;
            Require(offset.x * f.Controller.Velocity.y - offset.y * f.Controller.Velocity.x > 0f,
                "Counterclockwise orbit had the wrong direction.");
            Near(3f, f.Root.transform.position.z, 0.0001f, "Orbit changed depth.");
        }
        using (var f = new Fixture())
        {
            Call(f.Controller, "Orbit", Vector3.zero, 2f, 10f, true, null);
            f.TickFor(25f);
            Vector3 offset = f.Root.transform.position;
            Require(!float.IsNaN(offset.x) && offset.magnitude > 1f, "Starting at the orbit center failed.");
            Require(offset.x * f.Controller.Velocity.y - offset.y * f.Controller.Velocity.x < 0f,
                "Clockwise orbit had the wrong direction.");
        }
    }

    private static void StateTransitionsAndDisableCleanUp()
    {
        using (var f = new Fixture())
        {
            var idle = f.Child("Idle").AddComponent<GreatAlchemistIdleBehaviour>();
            var fly = f.Child("Fly").AddComponent<GreatAlchemistFlyBehaviour>();
            Set(idle, "duration", 0.05f);
            Set(idle, "nextBehaviour", fly);
            Set(fly, "targetPosition", Vector3.right * 5f);
            Call(f.Controller, "ChangeMovementBehaviour", idle);
            f.Tick(0.1f);
            Require(f.Controller.ActiveMovement == fly && fly.IsExecuting && !idle.enabled,
                "Timed transition did not stop the old state and start its successor.");
            Call(f.Controller, "OnDisable");
            Require(f.Controller.ActiveMovement == null && !fly.IsExecuting && !fly.enabled &&
                f.Controller.Velocity == Vector3.zero, "Controller disable left an active state or velocity.");
            Set(idle, "nextBehaviour", idle);
            Call(f.Controller, "ChangeMovementBehaviour", idle);
            f.Tick(0.1f);
            Require(idle.IsExecuting && !idle.IsComplete, "A self-loop failed to restart the state.");
        }
    }

    private static void MovingTargetCannotCompleteFromStaleArrival()
    {
        using (var f = new Fixture())
        {
            Transform target = f.Child("Target").transform;
            var fly = f.Child("Fly").AddComponent<GreatAlchemistFlyBehaviour>();
            Set(fly, "target", target);
            Set(fly, "finishOnArrival", false);
            Call(f.Controller, "ChangeMovementBehaviour", fly);
            f.Tick(0.01f);
            Require(f.Controller.HasArrived, "Coincident target was not reached.");
            target.SetParent(null);
            try
            {
                target.position = Vector3.right * 10f;
                Set(fly, "finishOnArrival", true);
                f.Tick(0.01f);
                Require(f.Controller.ActiveMovement == fly && !f.Controller.HasArrived,
                    "A moving target completed from last frame's arrival flag.");
            }
            finally { UnityEngine.Object.DestroyImmediate(target.gameObject); }
        }
    }

    private static void DestroyedStateStopsItsChannel()
    {
        using (var f = new Fixture())
        {
            var fly = f.Child("Fly").AddComponent<GreatAlchemistFlyBehaviour>();
            Set(fly, "targetPosition", Vector3.right * 10f);
            Call(f.Controller, "ChangeMovementBehaviour", fly);
            f.TickFor(1f);
            UnityEngine.Object.DestroyImmediate(fly.gameObject);
            f.TickFor(3f);
            Require(f.Controller.ActiveMovement == null && f.Controller.MovementState == GreatAlchemistController.MovementMode.Hold &&
                f.Controller.Velocity.magnitude < 0.001f, "Destroyed state left the flight command running.");
        }
    }

    private static GreatAlchemistLaser MakeLaser(Fixture f, out Transform target, out GameObject endFX)
    {
        var laser = f.Child("Laser").AddComponent<GreatAlchemistLaser>();
        var line = laser.gameObject.AddComponent<LineRenderer>();
        var startFX = f.Child("Start FX");
        endFX = f.Child("End FX");
        target = f.Child("Target").transform;
        Set(laser, "line", line);
        Set(laser, "startPoint", f.Root.transform);
        Set(laser, "startFX", startFX);
        Set(laser, "endFX", endFX);
        Set(f.Controller, "laser", laser);
        return laser;
    }

    private static void LaserTracksRangeAndCleansUp()
    {
        using (var f = new Fixture())
        {
            var laser = MakeLaser(f, out Transform target, out GameObject endFX);
            target.position = Vector3.right * 3f;
            Call(f.Controller, "SetLaserTarget", target.position, target);
            Call(laser, "LateUpdate");
            Require(!laser.IsEmitting && !endFX.activeSelf, "Laser lit outside activation range.");
            target.position = Vector3.up;
            Call(laser, "LateUpdate");
            Require(laser.IsEmitting && endFX.activeSelf && endFX.transform.position == target.position,
                "Laser did not track its target and end effect.");
            UnityEngine.Object.DestroyImmediate(target.gameObject);
            Call(laser, "LateUpdate");
            Require(!laser.IsEmitting && !endFX.activeSelf, "Destroyed target left a visible beam.");
        }
    }

    private static void ServiceWaitsForLaserAndClearsIt()
    {
        using (var f = new Fixture())
        {
            var laser = MakeLaser(f, out Transform target, out GameObject endFX);
            target.SetParent(null);
            try
            {
                target.position = Vector3.right * 5f;
                var service = f.Child("Service").AddComponent<GreatAlchemistServiceBehaviour>();
                Set(service, "target", target);
                Set(service, "serviceDuration", 0.1f);
                Call(f.Controller, "ChangeMovementBehaviour", service);
                f.Tick(0.2f);
                Require(f.Controller.ActiveMovement == service, "Service timer ran while the beam was off.");
                for (int i = 0; i < 1000 && f.Controller.ActiveMovement != null; i++)
                {
                    f.Tick(1f / 60f);
                    Call(laser, "LateUpdate");
                }
                Require(f.Controller.ActiveMovement == null && !laser.IsEmitting && !endFX.activeSelf,
                    "Service did not finish and clean up its beam.");
            }
            finally { UnityEngine.Object.DestroyImmediate(target.gameObject); }
        }
    }

    private static void MessagesReplaceAndExpire()
    {
        using (var f = new Fixture())
        {
            var ui = f.Child("Message");
            var group = ui.AddComponent<CanvasGroup>();
            var message = ui.AddComponent<GreatAlchemistMessage>();
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(ui.transform, false);
            var typing = text.gameObject.AddComponent<TypingAnimatedText>();
            Set(typing, "layoutSizeMode", TypingAnimatedText.LayoutSizeMode.DynamicLayoutVerticalSize);
            Set(message, "canvasGroup", group);
            Set(message, "messageText", text);
            Set(message, "printSpeed", 0f);
            Set(f.Controller, "message", message);
            f.Controller.ShowMessage("First", 1f);
            f.Controller.ShowMessage("Second", 5f);
            Require(text.text == "Second" && group.alpha == 1f && !group.blocksRaycasts,
                "Replacing a message failed or blocked pointer input.");
            Require((string)Get(typing, "fullMessage") == "Second" && typing.IsComplete,
                "Alchemist message bypassed the typing component or ignored zero print speed.");
            Near(5f, (float)Get(message, "remaining"), 0.0001f, "Message replacement kept the old timer.");
            Call(message, "Tick", 5.1f);
            Require(group.alpha == 0f && text.text == string.Empty, "Expired message or typing text remained visible.");
            f.Controller.ShowMessage("Third", 1f);
            Call(f.Controller, "OnDisable");
            Require(group.alpha == 0f, "Controller disable left a visible message.");
        }
    }

    private static void TypingLayoutMaximumsAreUnbounded()
    {
        using (var f = new Fixture())
        {
            var typing = f.Child("Typing layout").AddComponent<TypingAnimatedText>();
            ILayoutElement layout = typing;
            Require(float.IsPositiveInfinity(layout.maxWidth) && float.IsPositiveInfinity(layout.maxHeight),
                "Typing animation imposes a layout limit or throws when queried by Unity UI.");
        }
    }

    private static void VisualToolsSwitchObjects()
    {
        using (var f = new Fixture())
        {
            var tool = f.Child("Tool").AddComponent<GreatAlchemistToggle>();
            GameObject shield = f.Child("Shield");
            Set(tool, "objects", new[] { shield });
            tool.Disable();
            Require(!shield.activeSelf && tool.gameObject.activeSelf, "Disabling a visual disabled the tool host.");
            tool.Enable();
            Require(shield.activeSelf && tool.IsEnabled, "Visual tool could not be re-enabled.");
        }
    }

    private static FieldInfo Field(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        throw new MissingFieldException(name);
    }

    private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
    private static object Get(object target, string name) => Field(target, name).GetValue(target);
    private static object Call(object target, string name, params object[] args)
        => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void Near(float expected, float actual, float tolerance, string message)
        => Require(!float.IsNaN(actual) && Mathf.Abs(expected - actual) <= tolerance, message + " Actual: " + actual);

    private sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new GameObject("Alchemist check") { hideFlags = HideFlags.HideAndDontSave };
        public readonly GreatAlchemistController Controller;
        public Fixture() { Controller = Root.AddComponent<GreatAlchemistController>(); }
        public GameObject Child(string name)
        {
            var child = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            child.transform.SetParent(Root.transform, false);
            return child;
        }
        public void Tick(float dt) => Call(Controller, "Tick", dt);
        public void TickFor(float seconds)
        {
            for (int i = 0; i < Mathf.CeilToInt(seconds * 60f); i++) Tick(1f / 60f);
        }
        public void Dispose() { UnityEngine.Object.DestroyImmediate(Root); }
    }
}
#endif
