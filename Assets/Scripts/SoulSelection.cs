using System;
using UnityEngine;

/// <summary>Future research/UI code selects the recipe here, above the reactor.</summary>
public class SoulSelection : MonoBehaviour
{
    [SerializeField] private SoulReactor reactor;
    [SerializeField] private SoulData clockwiseSoulData;
    [SerializeField] private SoulData counterClockwiseSoulData;

    private void Awake()
    {
        if (reactor != null && clockwiseSoulData != null)
            reactor.SetSoulTypes(clockwiseSoulData, counterClockwiseSoulData != null ? counterClockwiseSoulData : clockwiseSoulData);
    }

    public void Configure(SoulReactor target, SoulData clockwise, SoulData counterClockwise)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        reactor = target;
        SelectSouls(clockwise, counterClockwise);
    }

    public void SelectSoul(SoulData data) => SelectSouls(data, data);

    public void SelectSouls(SoulData clockwise, SoulData counterClockwise)
    {
        if (reactor == null) throw new InvalidOperationException("SoulSelection requires a SoulReactor.");
        reactor.SetSoulTypes(clockwise, counterClockwise);
        clockwiseSoulData = clockwise;
        counterClockwiseSoulData = counterClockwise;
    }
}
