using TMPro;
using UnityEngine;

public class StatDetailedUI : MonoBehaviour
{
    [SerializeField, Tooltip("Panel to show/hide. Assign this when DetailedUI is on a logic object alongside the manager. Defaults to this GameObject.")]
    private GameObject viewRoot;
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private TMP_Text headerLabel;
    [SerializeField] private TMP_Text descriptionLabel;
    [SerializeField] private TMP_Text progressLabel;
    [SerializeField] private string localizedLevelPrefix = "ур.";
    [Header("Progress Requirement")]
    [SerializeField] private GameObject progressLockGroup;
    [SerializeField] private TMP_Text progressLockLabel;
    [SerializeField] private string localizedProgressRequirementPrefix = "Требуется уровень:";
    [SerializeField] private Color progressGoodColor = Color.white;
    [SerializeField] private Color progressBadColor = Color.red;
    [Header("Common Stats")]
    [SerializeField] private GameObject commonStatGroup;
    [SerializeField] private TMP_Text commonCurrentValueLabel;
    [SerializeField] private TMP_Text commonNextValueLabel;
    [Header("Generation Stat")]
    [SerializeField] private GameObject generationStatGroup;
    [SerializeField] private TMP_Text generationCurrentLabel;

    private GameObject ViewRoot => viewRoot != null ? viewRoot : gameObject;

    public void Setup(Upgrades source) => upgrades = source;
    public void Hide() => ViewRoot.SetActive(false);

    public void DisplayInfo(StatDefinition statDefinition)
    {
        if (upgrades == null || statDefinition == null) return;
        int level = upgrades.GetStatLevel(statDefinition.StatType);
        int maxLevel = statDefinition.CalculateCurrentMaxLevel(upgrades.GetGeneration());
        bool maxed = level >= maxLevel;
        ViewRoot.SetActive(true);

        if (headerLabel != null) headerLabel.text = statDefinition.LocalizedName;
        if (descriptionLabel != null) descriptionLabel.text = statDefinition.LocalizedDescription;
        if (progressLabel != null) progressLabel.text = $"{localizedLevelPrefix} {level}/{maxLevel}";

        bool showRequirement = !maxed && statDefinition.UseUpgradeProgressRequirement;
        if (progressLockGroup != null) progressLockGroup.SetActive(showRequirement);
        if (showRequirement && progressLockLabel != null)
        {
            int target = statDefinition.CalculateProgressRequirement(level + 1);
            int current = upgrades.GetAllLevelsSum();
            progressLockLabel.text = $"{localizedProgressRequirementPrefix} {current}/{target}";
            progressLockLabel.color = current >= target ? progressGoodColor : progressBadColor;
        }

        bool generation = statDefinition.StatType == StatType.Generation;
        if (commonStatGroup != null) commonStatGroup.SetActive(!generation);
        if (generationStatGroup != null) generationStatGroup.SetActive(generation);
        if (generation)
        {
            if (generationCurrentLabel != null) generationCurrentLabel.text = upgrades.GetGeneration().ToString();
        }
        else
        {
            if (commonCurrentValueLabel != null)
                commonCurrentValueLabel.text = statDefinition.GetDisplayString(upgrades.GetStatLevelMultiplier(statDefinition.StatType, level));
            if (commonNextValueLabel != null)
                commonNextValueLabel.text = maxed ? "—" :
                    statDefinition.GetDisplayString(upgrades.GetStatLevelMultiplier(statDefinition.StatType, level + 1));
        }
    }
}
