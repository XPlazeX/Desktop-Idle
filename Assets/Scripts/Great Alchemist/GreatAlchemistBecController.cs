using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Visual observer of one BEC. Power reactions > fear > queued service > passive behaviour.</summary>
public class GreatAlchemistBecController : GreatAlchemistController
{
    public enum Activity { Passive, Servicing, WatchingPower, Fleeing }

    [Serializable]
    public class UpgradePoint
    {
        public StatType upgrade;
        public Transform point;
        [Min(0f)] public float workingDistance = 1f;
        [Min(0.01f)] public float serviceDuration = 4f;
        [TextArea] public string message;
    }

    [Serializable]
    public class SoulPoint
    {
        public SoulData soul;
        public Transform point;
        [Min(0f)] public float workingDistance = 1f;
        [Min(0.01f)] public float serviceDuration = 4f;
    }

    [Serializable]
    public class CollisionMilestone
    {
        [Min(1)] public int collisionCount = 1;
        [TextArea] public string message;
        [Min(0.01f)] public float duration = 4f;
    }

    [Serializable]
    public class ExplosionMessages
    {
        [Tooltip("Collision power / effective power. Only the highest reached nonempty group is used.")]
        [Min(0f)] public float minimumPowerMultiplier = 30f;
        public GreatAlchemistMessagePool messages = new GreatAlchemistMessagePool();
    }

    [Header("Observed BEC")]
    [SerializeField] private BigEtherCollider colliderLogic;
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private SoulProgress soulProgress;
    [SerializeField] private GreatAlchemistPoints points;

    [Header("Child states (created automatically if empty)")]
    [SerializeField] private GreatAlchemistPassiveBehaviour passive;
    [SerializeField] private GreatAlchemistServiceReaction service;
    [SerializeField] private GreatAlchemistPowerReaction powerReaction;
    [SerializeField] private GreatAlchemistFleeReaction flee;

    [Header("Upgrade servicing")]
    [SerializeField] private UpgradePoint[] upgradePoints = Array.Empty<UpgradePoint>();
    [SerializeField, Min(0.01f)] private float serviceMessageDuration = 4f;

    [Header("New soul servicing")]
    [SerializeField] private Transform defaultSoulServicePoint;
    [SerializeField, Min(0f)] private float soulWorkingDistance = 1f;
    [SerializeField, Min(0.01f)] private float soulServiceDuration = 4f;
    [SerializeField] private SoulPoint[] soulPoints = Array.Empty<SoulPoint>();

    [Header("Power / effective power thresholds")]
    [SerializeField, Min(0.01f)] private float watchThreshold = 10f;
    [SerializeField, Min(0.01f)] private float retreatThreshold = 20f;
    [SerializeField, Min(0.01f)] private float shieldThreshold = 40f;
    [SerializeField, Min(0.01f)] private float speakThreshold = 60f;
    [SerializeField] private Transform powerLookPoint;
    [SerializeField] private Transform powerRetreatPoint;
    [SerializeField] private GreatAlchemistToggle shield;
    [SerializeField] private GreatAlchemistMessagePool extremePowerMessages = new GreatAlchemistMessagePool();

    [Header("Collision messages")]
    [SerializeField] private CollisionMilestone[] collisionMilestones = Array.Empty<CollisionMilestone>();
    [SerializeField] private ExplosionMessages[] explosionMessages =
    {
        new ExplosionMessages { minimumPowerMultiplier = 30f },
        new ExplosionMessages { minimumPowerMultiplier = 40f }
    };

    [Header("Fear after a nearby collision")]
    [SerializeField] private Transform explosionPoint;
    [SerializeField, Min(0f)] private float fearDistance = 3f;
    [SerializeField, Range(0f, 1f)] private float fearChance = 0.1f;
    [SerializeField] private Transform fearDestination;
    [SerializeField] private GreatAlchemistMessagePool fearMessages = new GreatAlchemistMessagePool();

    private readonly Queue<GreatAlchemistServiceReaction.Request> serviceQueue =
        new Queue<GreatAlchemistServiceReaction.Request>();
    private BigEtherCollider subscribedCollider;
    private Upgrades subscribedUpgrades;
    private SoulProgress subscribedProgress;
    private bool extremePowerSpoken;
    private bool fearPending;
    private bool shieldActive;

    public Activity CurrentActivity { get; private set; }
    public int CollisionCount { get; private set; }
    public int PendingServices => serviceQueue.Count;
    public float PowerMultiplier { get; private set; }
    public int CurrentPowerStage { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        passive = ResolveState(passive, "Passive");
        service = ResolveState(service, "Service reaction");
        powerReaction = ResolveState(powerReaction, "Power reaction");
        flee = ResolveState(flee, "Fear reaction");
        if (points == null) points = GetComponentInChildren<GreatAlchemistPoints>(true);
        passive.ConfigurePoints(points);
        if (upgrades == null && colliderLogic != null) upgrades = colliderLogic.GetComponent<Upgrades>();
    }

    private T ResolveState<T>(T assigned, string childName) where T : GreatAlchemistBehaviour
    {
        if (assigned != null && assigned.CanBind(this)) return assigned;
        if (assigned != null)
            UnityEngine.Debug.LogWarning("Alchemist state cannot be used. Check its active GameObject, root, and controller owner.", assigned);
        foreach (T candidate in GetComponentsInChildren<T>(true))
            if (candidate.CanBind(this) && candidate.GetComponentInParent<GreatAlchemistController>() == this)
                return candidate;
        var child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        T state = child.AddComponent<T>();
        state.enabled = false;
        return state;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Subscribe();
    }

    protected override void Start()
    {
        base.Start();
        ChangeMovementBehaviour(null);
        ChangeRotationBehaviour(null);
        SetShield(false, true);
    }

    protected override void EvaluateBehaviour()
    {
        Subscribe();
        PowerMultiplier = colliderLogic != null ? colliderLogic.CurrentPower / colliderLogic.EffectiveRange : 0f;
        CurrentPowerStage = GreatAlchemistBecRules.PowerStage(PowerMultiplier, watchThreshold, retreatThreshold,
            shieldThreshold, speakThreshold);
        SetShield(CurrentPowerStage >= 3);
        if (CurrentPowerStage == 0) extremePowerSpoken = false;
        if (CurrentPowerStage >= 4 && !extremePowerSpoken)
        {
            extremePowerSpoken = true;
            Say(extremePowerMessages);
        }
        while (serviceQueue.Count > 0 && serviceQueue.Peek().Finished) serviceQueue.Dequeue();
        if (fearPending && flee.Finished) fearPending = false;

        if (CurrentPowerStage > 0)
        {
            powerReaction.Configure(powerLookPoint != null ? powerLookPoint : colliderLogic.transform,
                powerRetreatPoint, CurrentPowerStage >= 2);
            SelectState(powerReaction, Activity.WatchingPower);
        }
        else if (fearPending) SelectState(flee, Activity.Fleeing);
        else if (serviceQueue.Count > 0)
        {
            if (ActiveMovement != service) service.Configure(serviceQueue.Peek());
            SelectState(service, Activity.Servicing);
        }
        else
        {
            passive.ConfigurePoints(points);
            SelectState(passive, Activity.Passive);
        }
    }

    private void SelectState(GreatAlchemistBehaviour state, Activity activity)
    {
        CurrentActivity = activity;
        // These compound states own direction as well as translation.
        ChangeRotationBehaviour(null);
        ChangeMovementBehaviour(state);
    }

    private void Subscribe()
    {
        if (subscribedCollider != colliderLogic)
        {
            if (subscribedCollider != null) subscribedCollider.CollisionOccurred -= OnCollision;
            subscribedCollider = colliderLogic;
            if (subscribedCollider != null) subscribedCollider.CollisionOccurred += OnCollision;
        }
        if (subscribedUpgrades != upgrades)
        {
            if (subscribedUpgrades != null) subscribedUpgrades.StatLevelIncreased -= OnUpgrade;
            subscribedUpgrades = upgrades;
            if (subscribedUpgrades != null) subscribedUpgrades.StatLevelIncreased += OnUpgrade;
        }
        if (subscribedProgress != soulProgress)
        {
            if (subscribedProgress != null) subscribedProgress.SoulUnlocked -= OnSoulUnlocked;
            subscribedProgress = soulProgress;
            if (subscribedProgress != null) subscribedProgress.SoulUnlocked += OnSoulUnlocked;
        }
    }

    private void OnUpgrade(StatType stat)
    {
        if (upgradePoints == null) return;
        foreach (UpgradePoint route in upgradePoints)
        {
            if (route == null || route.upgrade != stat || route.point == null) continue;
            EnqueueService(route.point, route.workingDistance, route.serviceDuration, route.message);
            return;
        }
    }

    private void OnSoulUnlocked(SoulData soul)
    {
        if (soul == null) return;
        Transform point = defaultSoulServicePoint;
        float distance = soulWorkingDistance;
        float duration = soulServiceDuration;
        if (soulPoints != null)
            foreach (SoulPoint route in soulPoints)
                if (route != null && route.soul == soul && route.point != null)
                {
                    point = route.point;
                    distance = route.workingDistance;
                    duration = route.serviceDuration;
                    break;
                }
        EnqueueService(point, distance, duration, soul.AlchemistUnlockMessage);
    }

    private void EnqueueService(Transform point, float distance, float duration, string text)
    {
        if (point == null) { QueueMessage(text, serviceMessageDuration); return; }
        serviceQueue.Enqueue(new GreatAlchemistServiceReaction.Request
        {
            Target = point,
            Distance = Mathf.Max(0f, distance),
            Duration = Mathf.Max(0.01f, duration),
            Message = text,
            MessageDuration = serviceMessageDuration
        });
    }

    private void OnCollision(CollisionResult result)
    {
        if (result == null) return;
        CollisionCount++;
        extremePowerSpoken = false;
        SetShield(false);

        Vector3 offset = explosionPoint != null ? RootTransform.position - explosionPoint.position : Vector3.zero;
        offset.z = 0f;
        if (!fearPending && explosionPoint != null && fearDestination != null &&
            offset.sqrMagnitude <= fearDistance * fearDistance && UnityEngine.Random.value < fearChance)
        {
            fearPending = true;
            flee.Configure(fearDestination);
            Say(fearMessages);
        }
        if (collisionMilestones != null)
            foreach (CollisionMilestone milestone in collisionMilestones)
                if (milestone != null && milestone.collisionCount == CollisionCount)
                    QueueMessage(milestone.message, milestone.duration);

        // Resolve all thresholds before choosing a line; inspector order never affects priority.
        if (explosionMessages == null) return;
        var thresholds = new float[explosionMessages.Length];
        for (int i = 0; i < thresholds.Length; i++)
        {
            ExplosionMessages group = explosionMessages[i];
            thresholds[i] = group != null && group.messages != null && group.messages.HasMessages
                ? group.minimumPowerMultiplier : float.NaN;
        }
        float multiplier = colliderLogic != null ? result.Power / colliderLogic.EffectiveRange : 0f;
        int selected = GreatAlchemistBecRules.HighestThreshold(thresholds, multiplier);
        if (selected >= 0) Say(explosionMessages[selected].messages);
    }

    private void Say(GreatAlchemistMessagePool pool)
    {
        if (pool != null && pool.TryNext(out string text)) QueueMessage(text, pool.Duration);
    }

    private void SetShield(bool active, bool force = false)
    {
        if (!force && shieldActive == active) return;
        shieldActive = active;
        SetTool(shield, active);
    }

    protected override void OnDisable()
    {
        if (subscribedCollider != null) subscribedCollider.CollisionOccurred -= OnCollision;
        if (subscribedUpgrades != null) subscribedUpgrades.StatLevelIncreased -= OnUpgrade;
        if (subscribedProgress != null) subscribedProgress.SoulUnlocked -= OnSoulUnlocked;
        subscribedCollider = null;
        subscribedUpgrades = null;
        subscribedProgress = null;
        serviceQueue.Clear();
        fearPending = false;
        extremePowerSpoken = false;
        SetShield(false, true);
        base.OnDisable();
    }

    private void OnValidate()
    {
        watchThreshold = Mathf.Max(0.01f, watchThreshold);
        retreatThreshold = Mathf.Max(watchThreshold, retreatThreshold);
        shieldThreshold = Mathf.Max(retreatThreshold, shieldThreshold);
        speakThreshold = Mathf.Max(shieldThreshold, speakThreshold);
    }
}
