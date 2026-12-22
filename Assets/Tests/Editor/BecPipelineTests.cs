#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Deterministic core checks; no Play Mode, scene assets, rendering or physics required.
/// Also callable with -executeMethod BecPipelineTests.RunChecks in an isolated editor.
/// </summary>
public static class BecPipelineTests
{
    [MenuItem("Tools/BEC/Run Core Checks")]
    public static void RunChecks()
    {
        Action[] checks =
        {
            StartupWaitsForPlayer,
            ReactorSnapshotsBothSoulTypes,
            ReactorAcceptsOnePendingRequest,
            PreacceleratorBuffersAndRefills,
            PreacceleratorUsesMeanEtherMass,
            PreacceleratorWaitsForSelectedCrossing,
            ReleaseWhileWaitingDoesNotCollide,
            WaitingTimeDoesNotCountTowardLoadedHold,
            PowerUsesPassiveActiveAndDegradedAcceleration,
            CollisionHappensOnceAndRequestsNextPair,
            LowPowerCollisionWaitsForEntryAndFreezesPower,
            LineModeDependsOnPowerAndCollidesImmediately,
            BecEntryAndCollisionChoicesAreIndependent,
            TransferCurveUsesRawTime,
            TransferVelocityMatchesArrival,
            PreacceleratorStartsMovingImmediately,
            RewardUsesBothSoulsAndWalletRejectsInvalidSpending,
            ZeroDurationsStillRespectDemand,
            CreationAnimationEventsWaitAndSnapshotRecipe,
            CreationTransferWaitsForAnimationCompletionBeforeRefill,
            EarlyAnimationCompletionDoesNotSkipSpawnOrGrowth,
            ZeroDurationCreationStillRequiresAnimationEvents
        };

        var failures = new List<Exception>();
        foreach (Action check in checks)
        {
            try
            {
                check();
                UnityEngine.Debug.Log("BEC check passed: " + check.Method.Name);
            }
            catch (Exception exception)
            {
                var failure = new InvalidOperationException(check.Method.Name + ": " + exception.Message, exception);
                failures.Add(failure);
                UnityEngine.Debug.LogException(failure);
            }
        }

        if (failures.Count > 0)
            throw new AggregateException("BEC core checks failed: " + failures.Count + "/" + checks.Length, failures);

        UnityEngine.Debug.Log("BEC core checks passed: " + checks.Length + "/" + checks.Length + ".");
    }

    private static void StartupWaitsForPlayer()
    {
        using (var fixture = new Fixture())
        {
            fixture.Step(100);
            Require(fixture.Bec.CurrentPair == null, "BEC loaded souls before the first player action.");
            Require(fixture.Preaccelerator.CurrentPair == null, "Preaccelerator requested souls without demand.");
            Require(fixture.Bec.CurrentPower == 0f, "An empty BEC accumulated power.");
            Require(fixture.Wallet.CollisionCount == 0, "Startup produced a collision.");
            Require(fixture.Reactor.CurrentPair != null, "Reactor did not prepare its trap buffer automatically.");
        }
    }

    private static void ReactorSnapshotsBothSoulTypes()
    {
        using (var fixture = new Fixture())
        {
            SoulData nextClockwise = fixture.CreateSoul("Next clockwise", 8f, 2f);
            SoulData nextCounter = fixture.CreateSoul("Next counterclockwise", 12f, 3f);
            fixture.Reactor.Tick(0.01f);
            SoulPair original = fixture.Reactor.CurrentPair;
            Require(original != null, "Creation did not allocate its pair.");
            fixture.Reactor.SetSoulTypes(nextClockwise, nextCounter);

            SoulPair delivered = null;
            Require(fixture.Reactor.RequestSouls(pair => delivered = pair), "Initial reactor request was rejected.");
            fixture.Until(() => delivered != null);
            Require(ReferenceEquals(original, delivered), "Changing recipe replaced the pair already being created.");
            Require(ReferenceEquals(delivered.ClockwiseSoulData, fixture.Clockwise), "Clockwise data was overwritten.");
            Require(ReferenceEquals(delivered.CounterClockwiseSoulData, fixture.CounterClockwise), "Counterclockwise data was overwritten.");

            fixture.Until(() => fixture.Reactor.CurrentPair != null);
            SoulPair next = fixture.Reactor.CurrentPair;
            Require(ReferenceEquals(next.ClockwiseSoulData, nextClockwise), "New clockwise recipe was not used for the next pair.");
            Require(ReferenceEquals(next.CounterClockwiseSoulData, nextCounter), "New counterclockwise recipe was not used for the next pair.");
        }
    }

    private static void ReactorAcceptsOnePendingRequest()
    {
        using (var fixture = new Fixture())
        {
            int acceptedDeliveries = 0;
            int rejectedDeliveries = 0;
            Action<SoulPair> receiver = pair => acceptedDeliveries++;
            Require(fixture.Reactor.RequestSouls(receiver), "Empty reactor rejected pending demand.");
            Require(fixture.Reactor.RequestSouls(receiver), "Retrying the same reactor request was not idempotent.");
            Require(!fixture.Reactor.RequestSouls(pair => rejectedDeliveries++), "Reactor accepted overlapping requests.");
            fixture.Until(() => acceptedDeliveries > 0);
            fixture.Step(100);
            Require(acceptedDeliveries == 1, "A single reactor request delivered more than one pair.");
            Require(rejectedDeliveries == 0, "Rejected request replaced or retained the accepted callback.");
        }
    }

    private static void PreacceleratorBuffersAndRefills()
    {
        using (var fixture = new Fixture())
        {
            int deliveries = 0;
            int rejectedDeliveries = 0;
            SoulPair first = null;
            Action<SoulPair> receiver = pair => { first = pair; deliveries++; };
            Require(fixture.Preaccelerator.RequestSouls(receiver), "Preaccelerator rejected first demand.");
            Require(fixture.Preaccelerator.RequestSouls(receiver), "Retrying the same preaccelerator request was not idempotent.");
            Require(!fixture.Preaccelerator.RequestSouls(pair => rejectedDeliveries++), "Preaccelerator accepted overlapping requests.");
            fixture.Until(() => first != null);
            fixture.Until(() => fixture.Preaccelerator.CurrentPair != null && fixture.Preaccelerator.PreparationProgress >= 1f);
            SoulPair buffered = fixture.Preaccelerator.CurrentPair;
            fixture.Step(100);
            Require(deliveries == 1 && rejectedDeliveries == 0, "Preaccelerator reused a completed request.");
            Require(ReferenceEquals(buffered, fixture.Preaccelerator.CurrentPair), "Ready buffer changed without a new request.");
            Require(!ReferenceEquals(first, buffered), "Preaccelerator refilled with its previously delivered pair.");

            SoulPair second = null;
            Require(fixture.Preaccelerator.RequestSouls(pair => second = pair), "Ready buffer rejected new demand.");
            fixture.Until(() => second != null);
            Require(ReferenceEquals(buffered, second), "New demand did not receive the prepared buffer.");
        }
    }

    private static void ReleaseWhileWaitingDoesNotCollide()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.SetActionPressed(false);
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            SoulPair pair = fixture.Bec.CurrentPair;
            fixture.Step(30);
            Require(fixture.Wallet.CollisionCount == 0, "Release during loading caused a delayed collision.");
            Require(ReferenceEquals(pair, fixture.Bec.CurrentPair), "Waiting release discarded the loaded pair.");
            Require(fixture.Bec.CurrentPower > 0f, "Loaded pair did not accelerate passively after waiting release.");
        }
    }

    private static void PreacceleratorUsesMeanEtherMass()
    {
        using (var fixture = new Fixture())
        {
            SetFloat(fixture.Clockwise, "etherMass", 2f);
            SetFloat(fixture.CounterClockwise, "etherMass", 6f);
            SoulPair delivered = null;
            Require(fixture.Preaccelerator.RequestSouls(pair => delivered = pair), "Preaccelerator rejected demand.");
            fixture.Reactor.Tick(1f); // Complete reactor work without advancing preparation.
            SoulPair loaded = fixture.Preaccelerator.CurrentPair;
            Require(loaded != null, "Reactor did not deliver the mass test pair.");
            NearlyEqual(0.8d, fixture.Preaccelerator.TimeToReady, "Preparation must use average mass * base time / speed.");
            fixture.Preaccelerator.Tick(0.79f);
            Require(delivered == null, "Pair was delivered before its mass-dependent preparation finished.");
            fixture.Preaccelerator.Tick(0.02f);
            Require(delivered == null && fixture.Preaccelerator.PreparationProgress == 1f,
                "Preparation should finish before the pair travels to its exit crossing.");
            fixture.Preaccelerator.Tick(1f);
            Require(ReferenceEquals(loaded, delivered), "Ready mass test pair did not fulfill the pending demand.");
        }
    }

    private static void PreacceleratorWaitsForSelectedCrossing()
    {
        using (var fixture = new Fixture(0f, 0f, 0f))
        {
            fixture.Preaccelerator.ConfigureOrbit(30f, 360f);
            fixture.Preaccelerator.ConfigureTransferExit(SoulRingPoint.Lower);
            SoulPair delivered = null;
            fixture.Preaccelerator.RequestSouls(pair => delivered = pair);
            fixture.Reactor.Tick(0f);
            fixture.Preaccelerator.Tick(0f);
            Require(delivered == null, "Prepared pair teleported before reaching a crossing.");
            Require(fixture.Preaccelerator.State == PreacceleratorState.AligningForTransfer,
                "Pending transfer did not enter alignment.");
            fixture.Preaccelerator.Tick(0.749f);
            Require(delivered == null, "Pair used the nearer upper crossing instead of the selected lower exit.");
            fixture.Preaccelerator.Tick(0.002f);
            Require(delivered != null && !fixture.Preaccelerator.TransferUsesUpperExit,
                "The selected lower crossing was not used.");
            NearlyEqual(270d, fixture.Preaccelerator.OrbitPhase, "Transfer did not stop exactly at the lower crossing.");

            fixture.Reactor.Tick(0f);
            fixture.Preaccelerator.Tick(0.5f); // Next pair waits at phase 180; lower crossing would be nearer.
            fixture.Preaccelerator.ConfigureTransferExit(SoulRingPoint.Upper);
            SoulPair next = null;
            fixture.Preaccelerator.RequestSouls(pair => next = pair);
            fixture.Preaccelerator.Tick(0.749f);
            Require(next == null, "Upper selection still used the nearer lower crossing.");
            fixture.Preaccelerator.ConfigureTransferExit(SoulRingPoint.Lower); // Current handoff keeps its captured choice.
            fixture.Preaccelerator.Tick(0.002f);
            Require(next != null && fixture.Preaccelerator.TransferUsesUpperExit,
                "Changing settings in flight moved the selected upper exit.");
            NearlyEqual(90d, fixture.Preaccelerator.OrbitPhase, "Transfer did not stop exactly at the upper crossing.");
        }
    }

    private static void LowPowerCollisionWaitsForEntryAndFreezesPower()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.ConfigureOrbit(180f, 180f);
            fixture.Bec.SetActionPressed(true);
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            fixture.Bec.Tick(0.4f);
            SoulPair pair = fixture.Bec.CurrentPair;
            float releasedPower = fixture.Bec.CurrentPower;
            float travelTime = SoulOrbitMath.DistanceToNext(fixture.Bec.OrbitPhase, 0f, 360f) / 180f;
            int arrivals = 0;
            fixture.Bec.CollisionPointReached += reached =>
            {
                Require(ReferenceEquals(reached, pair), "Wrong pair arrived at the collision point.");
                NearlyEqual(0d, fixture.Bec.OrbitPhase, "Collision occurred away from the entry phase.");
                arrivals++;
            };
            fixture.Bec.SetActionPressed(false);
            Require(fixture.Bec.State == BECState.Colliding && fixture.Wallet.CollisionCount == 0,
                "Low-power release exploded immediately instead of converging.");
            fixture.Bec.Tick(travelTime - 0.001f);
            Require(fixture.Wallet.CollisionCount == 0, "Collision happened before entry arrival.");
            NearlyEqual(releasedPower, fixture.Bec.CurrentPower, "Power continued growing after release.");
            fixture.Bec.Tick(0.002f);
            Require(fixture.Wallet.CollisionCount == 1 && arrivals == 1,
                "Entry arrival did not produce exactly one collision.");
            NearlyEqual(releasedPower * 4d, fixture.Wallet.Balance, "Reward did not use power captured at release.");
        }
    }

    private static void LineModeDependsOnPowerAndCollidesImmediately()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.ConfigureOrbit(100f, 500f);
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.SetActionPressed(false);
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            float initialPhase = fixture.Bec.OrbitPhase;
            fixture.Bec.Tick(10f);
            Require(!fixture.Bec.UsesLineRenderer, "Elapsed time enabled lines below effective range.");
            NearlyEqual(100d + 400d * fixture.Bec.CurrentPower / fixture.Bec.EffectiveRange,
                fixture.Bec.AngularSpeed, "Speed did not interpolate by power/effectiveRange.");
            Require(fixture.Bec.OrbitPhase != initialPhase, "Loaded souls did not advance around the ring.");
            SetFloat(fixture.Stats, "baseEffectiveRange", fixture.Bec.CurrentPower);
            Require(fixture.Bec.UsesLineRenderer, "Lines did not activate exactly at effective range.");
            NearlyEqual(500d, fixture.Bec.AngularSpeed, "Speed was not capped at topSpeed.");
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.Tick(0.4f);
            fixture.Bec.SetActionPressed(false);
            Require(fixture.Wallet.CollisionCount == 1 && fixture.Bec.State != BECState.Colliding,
                "Line-mode release waited for orbit convergence.");
        }
    }

    private static void BecEntryAndCollisionChoicesAreIndependent()
    {
        foreach (SoulRingPoint entry in new[] { SoulRingPoint.Upper, SoulRingPoint.Lower })
        foreach (SoulRingPoint collision in new[] { SoulRingPoint.Upper, SoulRingPoint.Lower })
        foreach (bool lineMode in new[] { false, true })
        {
            using (var fixture = new Fixture())
            {
                fixture.Bec.ConfigurePoints(entry, collision);
                fixture.Bec.ConfigureOrbit(180f, 180f);
                fixture.Bec.SetActionPressed(true);
                fixture.Until(() => fixture.Bec.CurrentPair != null);
                Require(fixture.Bec.ActiveEntryPoint == entry, "BEC did not capture its configured entry.");
                fixture.Bec.Tick(0.4f);
                if (lineMode) SetFloat(fixture.Stats, "baseEffectiveRange", 0.1f);
                float targetPhase = entry == collision ? 0f : 180f;
                int arrivals = 0;
                fixture.Bec.CollisionPointReached += pair =>
                {
                    NearlyEqual(targetPhase, fixture.Bec.OrbitPhase, "Souls met at the wrong selected collision point.");
                    Require(fixture.Bec.ActiveCollisionPoint == collision, "Collision choice was lost.");
                    arrivals++;
                };
                float timeToCollision = SoulOrbitMath.DistanceToNext(fixture.Bec.OrbitPhase, targetPhase, 360f) / 180f;
                fixture.Bec.SetActionPressed(false);
                if (lineMode)
                {
                    Require(fixture.Wallet.CollisionCount == 1, "Line mode did not collide immediately at its selected point.");
                }
                else
                {
                    Require(fixture.Wallet.CollisionCount == 0, "Sprite souls skipped the route to their selected point.");
                    fixture.Bec.ConfigurePoints(entry == SoulRingPoint.Upper ? SoulRingPoint.Lower : SoulRingPoint.Upper,
                        collision == SoulRingPoint.Upper ? SoulRingPoint.Lower : SoulRingPoint.Upper);
                    fixture.Bec.Tick(timeToCollision - 0.001f);
                    Require(fixture.Wallet.CollisionCount == 0, "Collision happened before arrival.");
                    fixture.Bec.Tick(0.002f);
                }
                Require(fixture.Wallet.CollisionCount == 1 && arrivals == 1,
                    "Independent entry/collision choices did not settle once.");
            }
        }
    }

    private static void TransferCurveUsesRawTime()
    {
        var curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        NearlyEqual(0.15625d, SoulTransferMotion.EvaluateProgress(curve, 0.25f),
            "Authored progression was evaluated at pre-smoothed time.");
        NearlyEqual(0.25d, SoulTransferMotion.EvaluateProgress(null, 0.25f),
            "An absent curve did not fall back to linear progression.");
        NearlyEqual(0.25d, SoulTransferMotion.EvaluateProgress(AnimationCurve.Linear(0f, 2f, 1f, 2f), 0.25f),
            "A flat curve prevented the souls from reaching the entry.");
    }

    private static void TransferVelocityMatchesArrival()
    {
        var start = new Vector3(2f, -1f, 0f);
        var end = new Vector3(1f, 2f, 0f);
        var arrivalVelocity = new Vector3(0.2f, 0.3f, 0f);
        const float duration = 0.45f;
        const float step = 0.0005f;
        foreach (AnimationCurve curve in new[]
        {
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f),
            AnimationCurve.Linear(0f, 0f, 1f, 1f)
        })
        {
            Vector3 first = SoulTransferMotion.Evaluate(start, end, arrivalVelocity, duration, 0f, curve);
            Vector3 last = SoulTransferMotion.Evaluate(start, end, arrivalVelocity, duration, 1f, curve);
            Require(Vector3.Distance(first, start) == 0f && Vector3.Distance(last, end) == 0f,
                "Matching arrival velocity changed the transfer endpoints.");
            Vector3 beforeArrival = SoulTransferMotion.Evaluate(start, end, arrivalVelocity, duration, 1f - step, curve);
            Vector3 measuredVelocity = (last - beforeArrival) / (step * duration);
            Require(Vector3.Distance(measuredVelocity, arrivalVelocity) < 0.035f,
                "Transfer slowed to a stop or approached along a different direction at handoff.");
        }
    }

    private static void PreacceleratorStartsMovingImmediately()
    {
        using (var fixture = new Fixture())
        {
            bool loadedAtStartSpeed = false;
            fixture.Preaccelerator.SoulsLoaded += pair => loadedAtStartSpeed =
                fixture.Preaccelerator.AngularSpeed == fixture.Preaccelerator.StartAngularSpeed &&
                fixture.Preaccelerator.OrbitPhase == 0f;
            fixture.Preaccelerator.RequestSouls(pair => { });
            fixture.Reactor.Tick(1f);
            Require(loadedAtStartSpeed, "Preaccelerator did not start at its configured minimum speed.");
            fixture.Preaccelerator.Tick(0.01f);
            Require(fixture.Preaccelerator.OrbitPhase > 0f,
                "Preaccelerator inserted a stationary delay after loading souls.");
        }
    }

    private static void WaitingTimeDoesNotCountTowardLoadedHold()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.Tick(10f); // Hold while the upstream stages remain untouched.
            Require(fixture.Bec.CurrentPair == null, "Waiting tick unexpectedly loaded souls.");
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            fixture.Bec.SetActionPressed(false); // Less than 0.3 seconds of actual loaded hold.
            Require(fixture.Wallet.CollisionCount == 0, "Waiting time counted toward the loaded collision threshold.");
            Require(fixture.Bec.CurrentPair != null, "Short loaded hold discarded its pair.");
        }
    }

    private static void CollisionHappensOnceAndRequestsNextPair()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.SetActionPressed(true);
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            SoulPair original = fixture.Bec.CurrentPair;
            fixture.Step(10); // Loaded hold exceeds the default 0.3-second collision threshold.
            fixture.Bec.SetActionPressed(false);
            fixture.Until(() => fixture.Wallet.CollisionCount == 1);
            Require(fixture.Wallet.Balance > 0d, "Collision did not credit ectoplasm.");
            fixture.Until(() => fixture.Bec.CurrentPair != null && !ReferenceEquals(original, fixture.Bec.CurrentPair));
            fixture.Bec.SetActionPressed(false);
            fixture.Step(30);
            Require(fixture.Wallet.CollisionCount == 1, "A repeated released state collided the next pair.");
        }
    }

    private static void PowerUsesPassiveActiveAndDegradedAcceleration()
    {
        using (var fixture = new Fixture())
        {
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.SetActionPressed(false);
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            float startingPower = fixture.Bec.CurrentPower;
            fixture.Bec.Tick(0.25f);
            NearlyEqual(startingPower + 0.25d, fixture.Bec.CurrentPower, "Passive acceleration formula changed.");
            fixture.Bec.SetActionPressed(true);
            fixture.Bec.Tick(0.2f);
            NearlyEqual(startingPower + 0.65d, fixture.Bec.CurrentPower, "Active acceleration must add to passive acceleration.");
            fixture.Bec.SetActionPressed(false);
            Require(fixture.Wallet.CollisionCount == 0, "A loaded hold shorter than minTimeToBang collided.");
            SetFloat(fixture.Stats, "baseEffectiveRange", 0.1f);
            NearlyEqual(0.1d, fixture.Bec.CalculateEffectiency(), "Charge degradation did not reach the configured minimum.");
        }
    }

    private static void RewardUsesBothSoulsAndWalletRejectsInvalidSpending()
    {
        using (var fixture = new Fixture())
        {
            SetFloat(fixture.Stats, "baseEctoplasmMultiplier", 3f);
            var pair = new SoulPair(fixture.Clockwise, fixture.CounterClockwise); // Capacities 2 and 6.
            int consumedNotifications = 0;
            pair.Consumed += consumed => consumedNotifications++;
            CollisionResult result = fixture.Processor.ProcessCollision(pair, 7f);
            NearlyEqual(84d, result.Reward, "Reward did not use mean capacity * power * ectoplasm multiplier.");
            NearlyEqual(84d, fixture.Wallet.Balance, "Wallet credit differs from collision reward.");
            Require(fixture.Wallet.CollisionCount == 1, "Collision count did not increment once.");
            Require(ReferenceEquals(result.Pair, pair), "Collision result lost the input pair.");
            bool duplicateRejected = false;
            try { fixture.Processor.ProcessCollision(pair, 7f); }
            catch (InvalidOperationException) { duplicateRejected = true; }
            Require(duplicateRejected, "The same soul pair could be settled twice.");
            Require(fixture.Wallet.CollisionCount == 1, "Rejected duplicate collision changed the count.");
            Require(consumedNotifications == 1, "Visual lifetime notification did not occur exactly once.");
            NearlyEqual(84d, fixture.Wallet.Balance, "Rejected duplicate collision changed the balance.");
            Require(fixture.Wallet.TrySpend(20d), "Wallet rejected affordable spending.");
            Require(!fixture.Wallet.TrySpend(65d), "Wallet allowed overspending.");
            Require(!fixture.Wallet.TrySpend(-1d), "Negative spending created currency.");
            Require(!fixture.Wallet.TrySpend(double.NaN), "Wallet accepted NaN spending.");
            Require(!fixture.Wallet.TrySpend(double.PositiveInfinity), "Wallet accepted infinite spending.");
            NearlyEqual(64d, fixture.Wallet.Balance, "Rejected spending mutated the balance.");
        }
    }

    private static void ZeroDurationsStillRespectDemand()
    {
        using (var fixture = new Fixture(0f, 0f, 0f))
        {
            fixture.Step(10, 0f);
            Require(fixture.Bec.CurrentPair == null, "Zero-duration setup started BEC without player demand.");
            fixture.Bec.SetActionPressed(true);
            fixture.Step(10, 0f);
            Require(fixture.Bec.CurrentPair == null, "Zero timers skipped nonzero angular travel to the exit.");
            fixture.Until(() => fixture.Bec.CurrentPair != null);
            fixture.Bec.SetActionPressed(false);
            fixture.Step(50, 0f);
            Require(fixture.Wallet.CollisionCount == 0, "Zero elapsed hold time produced a collision.");
            Require(fixture.Preaccelerator.CurrentPair != null, "Zero-duration pipeline failed to refill its buffer.");
        }
    }

    private static void CreationAnimationEventsWaitAndSnapshotRecipe()
    {
        using (var f = new Fixture())
        {
            f.Reactor.ConfigureCreationAnimation(null);
            var relay = f.Reactor.gameObject.AddComponent<SoulCreationAnimationEvents>();
            relay.Configure(f.Reactor);
            int requests = 0;
            int spawns = 0;
            f.Reactor.CreationAnimationRequested += () => requests++;
            f.Reactor.PairCreated += pair => spawns++;
            f.Reactor.Tick(100f);
            f.Reactor.Tick(100f);
            Require(requests == 1 && f.Reactor.IsCreationAnimationRunning,
                "An in-progress animation was requested more than once.");
            Require(f.Reactor.State == ReactorState.WaitingForSpawn && f.Reactor.CurrentPair == null && spawns == 0,
                "Animation-driven souls appeared before the spawn event.");

            SoulData next = f.CreateSoul("Next recipe after creation request", 10f, 1f);
            f.Reactor.SetSoulTypes(next, next);
            relay.SoulCreationAnimationSpawn();
            SoulPair pair = f.Reactor.CurrentPair;
            Require(pair != null && ReferenceEquals(pair.ClockwiseSoulData, f.Clockwise) &&
                ReferenceEquals(pair.CounterClockwiseSoulData, f.CounterClockwise),
                "Changing recipe during the animation overwrote its committed pair.");
            relay.SoulCreationAnimationSpawn();
            Require(spawns == 1 && ReferenceEquals(pair, f.Reactor.CurrentPair), "Duplicate spawn replaced an existing pair.");
            f.Reactor.Tick(0.1f);
            Require(f.Reactor.State == ReactorState.Creating, "Soul growth completed before its duration elapsed.");
            NearlyEqual(0.5d, f.Reactor.StateProgress, "Growth progress was incorrect.");
            f.Reactor.Tick(0.11f);
            Require(f.Reactor.State == ReactorState.Holding && f.Reactor.IsCreationAnimationRunning,
                "Finishing soul growth also finished the Animator sequence.");
            relay.SoulCreationAnimationComplete();
            Require(!f.Reactor.IsCreationAnimationRunning && ReferenceEquals(pair, f.Reactor.CurrentPair),
                "Animation completion discarded the souls still in traps.");
        }
    }

    private static void CreationTransferWaitsForAnimationCompletionBeforeRefill()
    {
        using (var f = new Fixture())
        {
            f.Reactor.ConfigureCreationAnimation(null);
            int requests = 0;
            int deliveries = 0;
            f.Reactor.CreationAnimationRequested += () => requests++;
            f.Reactor.RequestSouls(pair => deliveries++);
            f.Reactor.SoulCreationAnimationSpawn();
            f.Reactor.Tick(1f);
            Require(deliveries == 1 && f.Reactor.CurrentPair == null && f.Reactor.IsCreationAnimationRunning,
                "Ready souls could not transfer while the creation animation continued.");
            f.Reactor.RequestSouls(pair => deliveries++);
            f.Reactor.Tick(100f);
            f.Reactor.SoulCreationAnimationSpawn();
            Require(requests == 1 && deliveries == 1 && f.Reactor.HasPendingRequest && f.Reactor.CurrentPair == null,
                "Empty traps started another pair before the completion event.");

            f.Reactor.SoulCreationAnimationComplete();
            f.Reactor.SoulCreationAnimationComplete();
            Require(requests == 1, "Completion recursively retriggered an animation in the same callback.");
            f.Reactor.Tick(0f);
            Require(requests == 2 && f.Reactor.State == ReactorState.WaitingForSpawn,
                "Completion did not unlock the queued creation request.");
            f.Reactor.SoulCreationAnimationSpawn();
            f.Reactor.Tick(1f);
            Require(deliveries == 2 && requests == 2, "The queued demand did not receive exactly one next pair.");
        }
    }

    private static void EarlyAnimationCompletionDoesNotSkipSpawnOrGrowth()
    {
        using (var f = new Fixture(1f, 0f))
        {
            f.Reactor.ConfigureCreationAnimation(null);
            int deliveries = 0;
            f.Reactor.RequestSouls(pair => deliveries++);
            f.Reactor.SoulCreationAnimationComplete();
            f.Reactor.Tick(100f);
            Require(f.Reactor.CurrentPair == null && f.Reactor.State == ReactorState.WaitingForSpawn,
                "Early completion bypassed the required spawn hook.");
            f.Reactor.SoulCreationAnimationSpawn();
            f.Reactor.Tick(0.5f);
            Require(deliveries == 0 && f.Reactor.State == ReactorState.Creating,
                "Early completion bypassed soul growth.");
            f.Reactor.Tick(0.51f);
            Require(deliveries == 1, "Early completion prevented a later valid spawn from fulfilling demand.");
        }
    }

    private static void ZeroDurationCreationStillRequiresAnimationEvents()
    {
        using (var f = new Fixture(0f, 0f, 0f))
        {
            f.Reactor.ConfigureCreationAnimation(null);
            int deliveries = 0;
            f.Reactor.RequestSouls(pair => deliveries++);
            f.Reactor.Tick(0f);
            Require(deliveries == 0, "Zero growth duration skipped the spawn hook.");
            f.Reactor.SoulCreationAnimationSpawn();
            f.Reactor.Tick(0f);
            f.Reactor.Tick(0f);
            Require(deliveries == 1 && f.Reactor.CurrentPair == null && f.Reactor.IsCreationAnimationRunning,
                "Zero durations bypassed the creation animation lock.");
            f.Reactor.SoulCreationAnimationComplete();
            f.Reactor.Tick(0f);
            Require(f.Reactor.State == ReactorState.WaitingForSpawn && f.Reactor.CurrentPair == null,
                "A zero-duration cycle did not wait for its own next spawn hook.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void NearlyEqual(double expected, double actual, string message)
    {
        Require(!double.IsNaN(actual) && Math.Abs(expected - actual) < 0.0001d,
            message + " Expected " + expected + ", received " + actual + ".");
    }

    private static void SetFloat(UnityEngine.Object target, string property, float value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty field = serialized.FindProperty(property);
        Require(field != null, "Missing serialized test setting: " + property);
        field.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private sealed class Fixture : IDisposable
    {
        private readonly GameObject root;
        private readonly List<ScriptableObject> assets = new List<ScriptableObject>();
        public readonly StatsProfile Stats;
        public readonly SoulData Clockwise;
        public readonly SoulData CounterClockwise;
        public readonly SoulReactor Reactor;
        public readonly EtherPreaccelerator Preaccelerator;
        public readonly BigEtherCollider Bec;
        public readonly CollisionProcessor Processor;
        public readonly EctoplasmWallet Wallet;

        public Fixture(float creationDuration = 0.2f, float transferDuration = 0.1f, float prepareDuration = 0.2f)
        {
            root = new GameObject("BEC deterministic core checks") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false); // Only the explicit Tick calls below advance the test.
            Stats = CreateAsset<StatsProfile>();
            SetFloat(Stats, "basePrepareTime", prepareDuration);
            SetFloat(Stats, "baseEffectiveRange", 100f);
            Clockwise = CreateSoul("Check clockwise", 2f, 1f);
            CounterClockwise = CreateSoul("Check counterclockwise", 6f, 1f);
            Upgrades upgrades = root.AddComponent<Upgrades>();
            upgrades.Configure(Stats);
            Wallet = root.AddComponent<EctoplasmWallet>();
            Processor = root.AddComponent<CollisionProcessor>();
            Processor.Configure(upgrades, Wallet);
            Reactor = root.AddComponent<SoulReactor>();
            Reactor.Configure(Clockwise, CounterClockwise, creationDuration, transferDuration);
            Preaccelerator = root.AddComponent<EtherPreaccelerator>();
            Preaccelerator.Configure(upgrades, Reactor);
            Bec = root.AddComponent<BigEtherCollider>();
            Bec.Configure(upgrades, Preaccelerator, Processor);
        }

        public SoulData CreateSoul(string name, float capacity, float mass)
        {
            SoulData data = CreateAsset<SoulData>();
            data.name = name;
            SetFloat(data, "ectoCapacity", capacity);
            SetFloat(data, "etherMass", mass);
            return data;
        }

        private T CreateAsset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            asset.hideFlags = HideFlags.HideAndDontSave;
            assets.Add(asset);
            return asset;
        }

        public void Step(int count = 1, float dt = 0.05f)
        {
            for (int i = 0; i < count; i++)
            {
                Reactor.Tick(dt);
                Preaccelerator.Tick(dt);
                Bec.Tick(dt);
            }
        }

        public void Until(Func<bool> condition, float dt = 0.05f)
        {
            for (int i = 0; i < 400 && !condition(); i++) Step(1, dt);
            Require(condition(), "Pipeline did not reach the expected state within 400 deterministic ticks.");
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach (ScriptableObject asset in assets) UnityEngine.Object.DestroyImmediate(asset);
        }
    }
}
#endif
