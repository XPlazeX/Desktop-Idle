using System.Globalization;
using UnityEngine;

[CreateAssetMenu(fileName = "StatDefinition", menuName = "StatDefinition", order = 0)]
public class StatDefinition : ScriptableObject 
{
    [SerializeField] private StatType statType;
    [SerializeField] private Sprite icon;
    [SerializeField] private string localizedName = "стат";
    [SerializeField][TextArea] private string localizedDescription = "описание";
    [SerializeField] private bool useUpgradeProgressRequirement = false;
    [SerializeField] private int upgradeProgressRequirementStep = 10;
    [Header("Progress")]
    [SerializeField] private int maxLevel = 50;
    [SerializeField] private bool useLockLevelByGeneration = true;
    [SerializeField] private int stepMaxLevelPerGeneration = 10;
    [Header("Pricing")]
    [SerializeField] private bool useDeterminedPriceSteps = false;
    [SerializeField] private float[] determinedPriceSteps;
    [SerializeField] private float generatedBasePrice = 50f;
    [SerializeField] private float generatedPowPriceGrowth = 1.15f;
    [SerializeField][Range(1, 10)] private int roundingCeilNumbers = 3;
    [Header("Display")]
    [SerializeField] private float displayBaseValue = 100f;
    [SerializeField][Range(0, 3)] private int roundingNumbers = 0;
    [SerializeField] private string displaySuffix = "%"; 

    public StatType StatType { get => statType;}
    public Sprite Icon { get => icon;}
    public string LocalizedName { get => localizedName;}
    public string LocalizedDescription { get => localizedDescription;}
    public bool UseUpgradeProgressRequirement { get => useUpgradeProgressRequirement;}
    public int UpgradeProgressRequirementStep { get => upgradeProgressRequirementStep;}

    public float CalculatePrice(int upgradeStep)
    {
        upgradeStep = Mathf.Clamp(upgradeStep, 0, useDeterminedPriceSteps ? determinedPriceSteps.Length : 100);
        if (upgradeStep == 0) return 0;

        if (useDeterminedPriceSteps)
        {
            return determinedPriceSteps[upgradeStep - 1];
        } else
        {
            float calculatedPrice = generatedBasePrice * Mathf.Pow(generatedPowPriceGrowth, upgradeStep);
            return RoundSignificant(calculatedPrice, roundingCeilNumbers);
        }
    }

    public int CalculateCurrentMaxLevel(int generation)
    {
        generation = Mathf.Max(1, generation);

        if (!useLockLevelByGeneration) return maxLevel;

        int mlvl = generation * stepMaxLevelPerGeneration;

        return Mathf.Min(mlvl, maxLevel);
    }

    public int CalculateProgressRequirement(int targetLevel)
    {
        targetLevel = Mathf.Max(1, targetLevel);

        return upgradeProgressRequirementStep * targetLevel;
    }

    public string GetDisplayString(float multiplierByLevel)
    {
        float value = displayBaseValue * multiplierByLevel;
        return value.ToString($"F{roundingNumbers}", CultureInfo.InvariantCulture) + displaySuffix;
    }

    private static float RoundSignificant(double value, int digits)
    {
        if (value == 0d) return 0f;

        digits = Mathf.Max(1, digits);

        double order = System.Math.Floor(
            System.Math.Log10(System.Math.Abs(value)));

        double scale = System.Math.Pow(10d, order - digits + 1);

        double result = System.Math.Round(
            value / scale,
            System.MidpointRounding.AwayFromZero
        ) * scale;

        return (float)result;
    }
}

public enum StatType
{
    Generation,
    ChargeSpeed,
    EffectiveRange,
    PrepareSpeed,
    PassiveProduction,
    EctoplasmMultiplier
}