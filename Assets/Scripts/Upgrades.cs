using System;
using UnityEngine;

public class Upgrades : MonoBehaviour
{
    public static event Action<StatType> StatUpdated;
    public event Action<StatType> StatLevelIncreased;

    [SerializeField] private StatsProfile statsProfile;

    private int _generationLevel = 0;
    private int _chargeSpeedLevel = 0;
    private int _effectiveRangeLevel = 0;
    private int _prepareSpeedLevel = 0;
    private int _passiveProductionLevel = 0;
    private int _ectoplasmMultiplierLevel = 0;

    public int GenerationLevel { get => _generationLevel;}
    public int ChargeSpeedLevel { get => _chargeSpeedLevel;}
    public int EffectiveRangeLevel { get => _effectiveRangeLevel;}
    public int PrepareSpeedLevel { get => _prepareSpeedLevel;}
    public int PassiveProductionLevel { get => _passiveProductionLevel;}
    public int EctoplasmMultiplierLevel { get => _ectoplasmMultiplierLevel;}

    public void Configure(StatsProfile profile)
    {
        if (profile == null) throw new System.ArgumentNullException(nameof(profile));
        statsProfile = profile;
    }

    public int GetAllLevelsSum()
    {
        return _chargeSpeedLevel + _effectiveRangeLevel + _prepareSpeedLevel + _passiveProductionLevel + _ectoplasmMultiplierLevel;
    }

    public int GetGeneration()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1;
        }
        return statsProfile.StartGeneration + GenerationLevel;
    }

    public int GetStatLevel(StatType statType)
    {
        switch (statType)
        {
            case StatType.Generation: return GenerationLevel;
            case StatType.ChargeSpeed: return ChargeSpeedLevel;
            case StatType.EffectiveRange: return EffectiveRangeLevel;
            case StatType.PrepareSpeed: return PrepareSpeedLevel;
            case StatType.PassiveProduction: return PassiveProductionLevel;
            case StatType.EctoplasmMultiplier: return EctoplasmMultiplierLevel;
            default: throw new ArgumentOutOfRangeException(nameof(statType));
        }
    }

    /// <summary>Preview a stat's own level multiplier without changing gameplay state.</summary>
    public float GetStatLevelMultiplier(StatType statType, int level)
    {
        if (statsProfile == null) return 1f;
        float step;
        switch (statType)
        {
            case StatType.Generation: step = statsProfile.StepGeneration; break;
            case StatType.ChargeSpeed: step = statsProfile.StepChargeSpeed; break;
            case StatType.EffectiveRange: step = statsProfile.StepEffectiveRange; break;
            case StatType.PrepareSpeed: step = statsProfile.StepPrepareSpeed; break;
            case StatType.PassiveProduction: step = statsProfile.StepPassiveProduction; break;
            case StatType.EctoplasmMultiplier: step = statsProfile.StepEctoplasmMultiplier; break;
            default: throw new ArgumentOutOfRangeException(nameof(statType));
        }
        return Mathf.Pow(step, Mathf.Max(0, level));
    }

    private float GetGenerationMultiplier()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return Mathf.Pow(statsProfile.StepGeneration, GetGeneration());
    }

    public float GetChargeSpeed()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BaseChargeSpeed * Mathf.Pow(statsProfile.StepChargeSpeed, ChargeSpeedLevel) * GetGenerationMultiplier();
    }

    public float GetEffectiveRange()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BaseEffectiveRange * Mathf.Pow(statsProfile.StepEffectiveRange, EffectiveRangeLevel) * GetGenerationMultiplier();
    }

    public float GetPrepareSpeed()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BasePrepareSpeed * Mathf.Pow(statsProfile.StepPrepareSpeed, PrepareSpeedLevel) * GetGenerationMultiplier();
    }

    public float GetPassiveProduction()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BasePassiveProduction * Mathf.Pow(statsProfile.StepPassiveProduction, PassiveProductionLevel) * GetGenerationMultiplier();
    }

    public float GetEctoplasmMultiplier()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BaseEctoplasmMultiplier * Mathf.Pow(statsProfile.StepEctoplasmMultiplier, EctoplasmMultiplierLevel) * GetGenerationMultiplier();
    }

    public float GetDegradateRange()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.DegradateRange;
    } 

    public float GetDegradatedChargeSpeedMultiplier()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.DegradatedChargeSpeedMultiplier;
    }  

    public float GetBasePrepareTime()
    {
        if (statsProfile == null)
        {
            Debug.LogError("StatsProfile is not assigned in Upgrades script.");
            return 1f;
        }
        return statsProfile.BasePrepareTime;
    } 

    public void SetStatLevel(StatType statType, int level)
    {
        int previousLevel = GetStatLevel(statType);
        level = Mathf.Max(1, level);

        switch (statType)
        {
            case StatType.Generation:
                _generationLevel = level;
            break;
            case StatType.EctoplasmMultiplier:
                _ectoplasmMultiplierLevel = level;
            break;
            case StatType.ChargeSpeed:
                _chargeSpeedLevel = level;
            break;
            case StatType.EffectiveRange:
                _effectiveRangeLevel = level;
            break;
            case StatType.PrepareSpeed:
                _prepareSpeedLevel = level;
            break;
            case StatType.PassiveProduction:
                _passiveProductionLevel = level;
            break;
            default:
                break;
        }

        if (GetStatLevel(statType) > previousLevel) BecEvents.Raise(StatLevelIncreased, statType);
        StatUpdated?.Invoke(statType);
    } 

    public void SetNextStatLevel(StatType statType)
    {
        switch (statType)
        {
            case StatType.Generation:
                _generationLevel++;
            break;
            case StatType.EctoplasmMultiplier:
                _ectoplasmMultiplierLevel++;
            break;
            case StatType.ChargeSpeed:
                _chargeSpeedLevel++;
            break;
            case StatType.EffectiveRange:
                _effectiveRangeLevel++;
            break;
            case StatType.PrepareSpeed:
                _prepareSpeedLevel++;
            break;
            case StatType.PassiveProduction:
                _passiveProductionLevel++;
            break;
            default:
                break;
        }

        BecEvents.Raise(StatLevelIncreased, statType);
        StatUpdated?.Invoke(statType);
    }

}
