using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Session currency. Persistence and purchase pricing can be added above this component.</summary>
public class EctoplasmWallet : MonoBehaviour
{
    public double Balance { get; private set; }
    public long CollisionCount { get; private set; }
    public event Action<double> BalanceChanged;

    internal void CreditCollision(double reward)
    {
        if (double.IsNaN(reward) || double.IsInfinity(reward) || reward < 0d || double.IsInfinity(Balance + reward))
            throw new ArgumentOutOfRangeException(nameof(reward));
        Balance += reward;
        CollisionCount++;
        BecEvents.Raise(BalanceChanged, Balance);
    }

    public bool TrySpend(double amount)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0d || amount > Balance) return false;
        Balance -= amount;
        BecEvents.Raise(BalanceChanged, Balance);
        return true;
    }

// #if UNITY_EDITOR
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
            CreditCollision(Balance * 10d);
    }
// #endif
}
