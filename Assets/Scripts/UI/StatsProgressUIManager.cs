using System.Collections.Generic;
using UnityEngine;

public class StatsProgressUIManager : RadialMenuUIManager
{
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private EctoplasmWallet ectoplasmWallet;
    [SerializeField] private StatDefinition[] statDefinitions;
    [SerializeField] private RadialUILayoutBuilder layoutBuilder;
    [SerializeField] private StatUpgradeButton buttonPrefab;
    [SerializeField] private StatDetailedUI detailedUI;
    [Header("Placement")]
    [SerializeField] private float centerAngle;
    [SerializeField, Min(0f)] private float stepAngle = 45f;
    [SerializeField] private bool clockwiseStart = true;

    private StatUpgradeButton _hoveredButton;
    private StatDefinition _hoveredStat;

    private void Awake()
    {
        if (detailedUI != null) detailedUI.Hide();
    }

    private void OnEnable() => Upgrades.StatUpdated += OnStatUpdated;

    protected override void OnDisable()
    {
        Upgrades.StatUpdated -= OnStatUpdated;
        base.OnDisable();
    }

    protected override bool ValidateReferences()
    {
        bool valid = upgrades != null && ectoplasmWallet != null && layoutBuilder != null &&
            buttonPrefab != null && buttonPrefab.transform is RectTransform && detailedUI != null;
        if (!valid) Debug.LogError("Assign Upgrades, Wallet, Builder, a RectTransform button prefab and DetailedUI in StatsProgressUIManager.", this);
        return valid;
    }

    protected override void BuildLayout()
    {
        detailedUI.Setup(upgrades);
        HideInfo();
        var definitions = new List<StatDefinition>();
        if (statDefinitions != null)
            foreach (StatDefinition definition in statDefinitions)
                if (definition != null && !definitions.Contains(definition)) definitions.Add(definition);

        GameObject[] instances = layoutBuilder.Place(OpeningPivot, (RectTransform)buttonPrefab.transform,
            definitions.Count, centerAngle, stepAngle, clockwiseStart);
        for (int i = 0; i < instances.Length; i++)
            instances[i].GetComponent<StatUpgradeButton>().Setup(definitions[i], upgrades, ectoplasmWallet, this);
    }

    public void ShowInfo(StatUpgradeButton source, StatDefinition definition)
    {
        if (!IsOpen || source == null || definition == null) return;
        _hoveredButton = source;
        _hoveredStat = definition;
        detailedUI.DisplayInfo(definition);
    }

    public void HideInfo(StatUpgradeButton source)
    {
        if (_hoveredButton == source) HideInfo();
    }

    public void HideInfo()
    {
        _hoveredButton = null;
        _hoveredStat = null;
        if (detailedUI != null) detailedUI.Hide();
    }

    private void OnStatUpdated(StatType statType)
    {
        if (IsOpen && _hoveredButton != null && _hoveredStat != null)
            detailedUI.DisplayInfo(_hoveredStat);
    }

    protected override void ReleaseLayout(bool immediately)
    {
        HideInfo();
        if (layoutBuilder == null) return;
        if (immediately) layoutBuilder.ClearImmediately();
        else layoutBuilder.Clear();
    }
}
