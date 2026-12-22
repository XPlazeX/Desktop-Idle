#if UNITY_EDITOR
using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

public static class GreatAlchemistBecChecks
{
    [MenuItem("Tools/BEC/Run Great Alchemist BEC Checks")]
    public static void RunChecks()
    {
        Action[] checks =
        {
            WeightedSelectionAndThresholds,
            RightClickOnly,
            SequentialMessagesSkipEmptyAndLoop,
            QueuedMessagesSurviveReplacement,
            PowerStagesPreemptAndRelease,
            ServiceQueueSurvivesPowerReaction,
            OnlyOwnIncreasedLevelsEnqueueService,
            SoulUnlockFiresOnceAndSelectionDoesNotService,
            StrongestExplosionGroupWins,
            CollisionMilestoneAndFearAreIndependent,
            DisabledControllerUnsubscribes
        };
        foreach (Action check in checks)
        {
            check();
            UnityEngine.Debug.Log("Alchemist BEC check passed: " + check.Method.Name);
        }
        UnityEngine.Debug.Log("Alchemist BEC checks passed: " + checks.Length + "/" + checks.Length);
    }

    private static void WeightedSelectionAndThresholds()
    {
        Require(GreatAlchemistBecRules.PickWeighted(new[] { 0f, 1f, 3f }, 0d) == 1, "Zero-weight action was selected.");
        Require(GreatAlchemistBecRules.PickWeighted(new[] { 0f, 1f, 3f }, 0.25d) == 2, "Weighted interval was incorrect.");
        Require(GreatAlchemistBecRules.PickWeighted(new[] { 1f, 0f, 3f }, 1d) == 2, "Inclusive random endpoint lost its action.");
        Require(GreatAlchemistBecRules.PickWeighted(new[] { 0f, -1f }, 0.5d) == -1, "Disabled actions were selected.");
        Require(GreatAlchemistBecRules.HighestThreshold(new[] { 40f, 10f, 60f, 30f }, 45f) == 0,
            "Inspector order overrode explosion power priority.");
        Require(GreatAlchemistBecRules.PowerStage(60f, 10f, 20f, 40f, 60f) == 4,
            "A frame jumping across multiple power thresholds lost the extreme reaction.");
    }

    private static void RightClickOnly()
    {
        using (var f = new Fixture())
        {
            var click = f.Child("Right click").AddComponent<UIRightClickEvent>();
            int calls = 0;
            click.OnRightClick.AddListener(() => calls++);
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            click.OnPointerClick(pointer);
            pointer.button = PointerEventData.InputButton.Right;
            click.OnPointerClick(pointer);
            click.enabled = false;
            click.OnPointerClick(pointer);
            Require(calls == 1, "UI event fired for a left click or while disabled.");
        }
    }

    private static GreatAlchemistMessagePool Pool(params string[] lines)
    {
        var pool = new GreatAlchemistMessagePool();
        Set(pool, "messages", lines);
        Set(pool, "selection", GreatAlchemistMessagePool.SelectionMode.SequentialLoop);
        return pool;
    }

    private static void SequentialMessagesSkipEmptyAndLoop()
    {
        var pool = Pool("First", " ", "Second");
        Require(pool.TryNext(out string first) && first == "First", "First sequential message was incorrect.");
        Require(pool.TryNext(out string second) && second == "Second", "Empty message was not skipped.");
        Require(pool.TryNext(out string repeated) && repeated == "First", "Sequential messages did not loop.");
        pool.ResetSequence();
        Require(pool.TryNext(out string reset) && reset == "First", "Sequence reset failed.");
    }

    private static void QueuedMessagesSurviveReplacement()
    {
        using (var f = new Fixture())
        {
            GreatAlchemistMessage ui = f.MakeMessages(out TMP_Text text);
            ui.QueueMessage("First", 1f);
            ui.QueueMessage("Second", 1f);
            ui.ShowMessage("Manual", 1f);
            Call(ui, "Tick", 1.1f);
            Require(text.text == "Second", "Manual message discarded a queued reaction.");
            ui.HideMessage();
            Call(ui, "Tick", 2f);
            Require((float)Get(ui, "remaining") == 0f, "Hiding messages left an active queue.");
        }
    }

    private static void PowerStagesPreemptAndRelease()
    {
        using (var f = new Fixture())
        {
            var shield = f.Child("Shield tool").AddComponent<GreatAlchemistToggle>();
            var visual = f.Child("Shield visual");
            Set(shield, "objects", new[] { visual });
            Set(f.Controller, "shield", shield);
            Set(f.Controller, "powerRetreatPoint", f.Child("Retreat").transform);
            GreatAlchemistMessagePool pool = Pool("Extreme one", "Extreme two");
            Set(f.Controller, "extremePowerMessages", pool);
            f.Initialize();
            f.Tick();
            Require(f.Controller.ActiveMovement is GreatAlchemistPassiveBehaviour, "No initial passive state.");
            f.Power(10f);
            Require(f.Controller.ActiveMovement is GreatAlchemistPowerReaction &&
                f.Controller.MovementState == GreatAlchemistController.MovementMode.Hold, "10x power did not stop passive motion.");
            f.Power(20f);
            Require(f.Controller.MovementState == GreatAlchemistController.MovementMode.FlyTo, "20x power did not move to retreat point.");
            f.Power(40f);
            Require(shield.IsEnabled && visual.activeSelf, "40x power did not enable the shield.");
            f.Power(60f);
            f.Tick();
            Require((int)Get(pool, "nextIndex") == 1, "Extreme phrase was repeated while power remained high.");
            f.Power(0f);
            Require(!visual.activeSelf && f.Controller.ActiveMovement is GreatAlchemistPassiveBehaviour,
                "Power reset did not release the reaction and shield.");
        }
    }

    private static void ServiceQueueSurvivesPowerReaction()
    {
        using (var f = new Fixture())
        {
            Set(f.Controller, "upgradePoints", new[]
            {
                new GreatAlchemistBecController.UpgradePoint { upgrade = StatType.ChargeSpeed, point = f.Child("Work point").transform }
            });
            f.MakeLaser();
            f.Initialize();
            f.Upgrades.SetNextStatLevel(StatType.ChargeSpeed);
            f.Tick();
            Require(f.Controller.ActiveMovement is GreatAlchemistServiceReaction, "Upgrade did not start service.");
            object queue = Get(f.Controller, "serviceQueue");
            object request = queue.GetType().GetMethod("Peek").Invoke(queue, null);
            Set(request, "ServiceTime", 1.25f);
            f.Power(10f);
            Require(f.Controller.ActiveMovement is GreatAlchemistPowerReaction && f.Controller.PendingServices == 1,
                "Power did not preempt service or lost the pending request.");
            f.Power(0f);
            Require(f.Controller.ActiveMovement is GreatAlchemistServiceReaction && (float)Get(request, "ServiceTime") == 1.25f,
                "Service did not resume its saved progress.");
        }
    }

    private static void OnlyOwnIncreasedLevelsEnqueueService()
    {
        using (var f = new Fixture())
        {
            Set(f.Controller, "upgradePoints", new[]
            {
                new GreatAlchemistBecController.UpgradePoint { upgrade = StatType.ChargeSpeed, point = f.Child("Work").transform }
            });
            f.Initialize();
            f.Child("Unrelated Upgrades").AddComponent<Upgrades>().SetNextStatLevel(StatType.ChargeSpeed);
            Require(f.Controller.PendingServices == 0, "Another BEC's upgrades triggered service.");
            f.Upgrades.SetStatLevel(StatType.ChargeSpeed, 2);
            f.Upgrades.SetStatLevel(StatType.ChargeSpeed, 1);
            f.Upgrades.SetStatLevel(StatType.ChargeSpeed, 1);
            Require(f.Controller.PendingServices == 1, "Unchanged or decreased level triggered service.");
        }
    }

    private static void SoulUnlockFiresOnceAndSelectionDoesNotService()
    {
        using (var f = new Fixture())
        {
            SoulData data = ScriptableObject.CreateInstance<SoulData>();
            try
            {
                Set(data, "id", "alchemist_test_soul");
                Set(data, "alchemistUnlockMessage", "New soul unlocked");
                Set(f.Progress, "soulDataList", new[] { data });
                Set(f.Controller, "defaultSoulServicePoint", f.Child("Soul point").transform);
                f.Initialize();
                f.Progress.Configure(new System.Collections.Generic.HashSet<string>());
                Require(f.Controller.PendingServices == 0, "Restoring progress triggered a soul reaction.");
                f.Progress.UnlockSoul(data.Id, false);
                f.Progress.UnlockSoul(data.Id, false);
                f.Progress.SelectSoul(data.Id);
                Require(f.Controller.PendingServices == 1, "Repeated unlock/selection enqueued duplicate soul reactions.");
            }
            finally { UnityEngine.Object.DestroyImmediate(data); }
        }
    }

    private static void StrongestExplosionGroupWins()
    {
        using (var f = new Fixture())
        {
            var low = Pool("Low one", "Low two");
            var high = Pool("High one", "High two");
            Set(f.Controller, "explosionMessages", new[]
            {
                new GreatAlchemistBecController.ExplosionMessages { minimumPowerMultiplier = 40f, messages = high },
                new GreatAlchemistBecController.ExplosionMessages { minimumPowerMultiplier = 30f, messages = low }
            });
            f.Initialize();
            f.Collision(45f);
            Require((int)Get(high, "nextIndex") == 1 && (int)Get(low, "nextIndex") == 0,
                "An explosion selected multiple groups or the weaker group.");
        }
    }

    private static void CollisionMilestoneAndFearAreIndependent()
    {
        using (var f = new Fixture())
        {
            GreatAlchemistMessage ui = f.MakeMessages(out TMP_Text text);
            Set(f.Controller, "collisionMilestones", new[]
            {
                new GreatAlchemistBecController.CollisionMilestone { collisionCount = 2, message = "Second collision" }
            });
            Set(f.Controller, "explosionPoint", f.Child("Explosion point").transform);
            Set(f.Controller, "fearDestination", f.Child("Escape point").transform);
            Set(f.Controller, "fearChance", 1f);
            f.Initialize();
            f.Collision(1f);
            f.Tick();
            Require(f.Controller.ActiveMovement is GreatAlchemistFleeReaction, "Nearby guaranteed fear did not start fleeing.");
            f.Collision(1f);
            Require(f.Controller.CollisionCount == 2 && text.text == "Second collision", "Fear suppressed a collision milestone message.");
        }
    }

    private static void DisabledControllerUnsubscribes()
    {
        using (var f = new Fixture())
        {
            Set(f.Controller, "upgradePoints", new[]
            {
                new GreatAlchemistBecController.UpgradePoint { upgrade = StatType.ChargeSpeed, point = f.Child("Work").transform }
            });
            f.Initialize();
            Call(f.Controller, "OnDisable");
            f.Upgrades.SetNextStatLevel(StatType.ChargeSpeed);
            f.Collision(40f);
            Require(f.Controller.PendingServices == 0 && f.Controller.CollisionCount == 0,
                "A disabled controller retained its event subscriptions.");
        }
    }

    private static FieldInfo Field(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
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

    private sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new GameObject("Alchemist BEC check") { hideFlags = HideFlags.HideAndDontSave };
        public readonly GreatAlchemistBecController Controller;
        public readonly BigEtherCollider Collider;
        public readonly Upgrades Upgrades;
        public readonly SoulProgress Progress;
        public Fixture()
        {
            Controller = Root.AddComponent<GreatAlchemistBecController>();
            Collider = Child("BEC").AddComponent<BigEtherCollider>();
            Upgrades = Child("Upgrades").AddComponent<Upgrades>();
            Progress = Child("Progress").AddComponent<SoulProgress>();
            Set(Controller, "colliderLogic", Collider);
            Set(Controller, "upgrades", Upgrades);
            Set(Controller, "soulProgress", Progress);
        }
        public GameObject Child(string name)
        {
            var child = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            child.transform.SetParent(Root.transform, false);
            return child;
        }
        public void Initialize() { Call(Controller, "Awake"); Call(Controller, "OnEnable"); Call(Controller, "Start"); }
        public void Tick() => Call(Controller, "Tick", 1f / 60f);
        public void Power(float ratio) { Set(Collider, "<CurrentPower>k__BackingField", ratio); Tick(); }
        public void Collision(float power)
        {
            // Raise the actual source's observers without running or rewarding gameplay.
            var handlers = (Action<CollisionResult>)Get(Collider, "CollisionOccurred");
            handlers?.Invoke(new CollisionResult(null, power, 0d));
        }
        public void MakeLaser()
        {
            var laser = Child("Laser").AddComponent<GreatAlchemistLaser>();
            Set(Controller, "laser", laser);
        }
        public GreatAlchemistMessage MakeMessages(out TMP_Text text)
        {
            var obj = Child("Message");
            var ui = obj.AddComponent<GreatAlchemistMessage>();
            var group = obj.AddComponent<CanvasGroup>();
            text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(obj.transform, false);
            Set(ui, "canvasGroup", group);
            Set(ui, "messageText", text);
            Set(ui, "printSpeed", 0f);
            Set(Controller, "message", ui);
            return ui;
        }
        public void Dispose()
        {
            Call(Controller, "OnDisable");
            UnityEngine.Object.DestroyImmediate(Root);
        }
    }
}
#endif
