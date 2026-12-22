using System;
using UnityEngine;

/// <summary>Settles collisions. It owns reward rules; BEC only accumulates power.</summary>
public class CollisionProcessor : MonoBehaviour
{
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private EctoplasmWallet wallet;

    public event Action<CollisionResult> CollisionProcessed;

    public void Configure(Upgrades upgradeSource, EctoplasmWallet currencyWallet)
    {
        if (upgradeSource == null) throw new ArgumentNullException(nameof(upgradeSource));
        if (currencyWallet == null) throw new ArgumentNullException(nameof(currencyWallet));
        upgrades = upgradeSource;
        wallet = currencyWallet;
    }

    public double CalculateReward(SoulPair pair, float power)
    {
        if (pair == null) throw new ArgumentNullException(nameof(pair));
        if (float.IsNaN(power) || float.IsInfinity(power) || power < 0f)
            throw new ArgumentOutOfRangeException(nameof(power));
        if (upgrades == null) throw new InvalidOperationException("CollisionProcessor requires Upgrades.");
        double meanCapacity = ((double)Mathf.Max(0f, pair.ClockwiseSoulData.EctoCapacity) +
            Mathf.Max(0f, pair.CounterClockwiseSoulData.EctoCapacity)) * 0.5d;
        return meanCapacity * power * Mathf.Max(0f, upgrades.GetEctoplasmMultiplier());
    }

    public CollisionResult ProcessCollision(SoulPair pair, float power)
    {
        if (wallet == null) throw new InvalidOperationException("CollisionProcessor requires EctoplasmWallet.");
        double reward = CalculateReward(pair, power);
        if (double.IsNaN(reward) || double.IsInfinity(reward) || double.IsInfinity(wallet.Balance + reward))
            throw new ArgumentOutOfRangeException(nameof(power), "Collision reward must be finite.");
        if (!pair.TryConsume()) throw new InvalidOperationException("This pair has already collided.");
        var result = new CollisionResult(pair, power, reward);
        wallet.CreditCollision(reward);
        BecEvents.Raise(CollisionProcessed, result);
        return result;
    }
}
