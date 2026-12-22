using System.Collections.Generic;
using UnityEngine;

public class SoulsUIManager : RadialMenuUIManager
{
    [SerializeField] private SoulProgress soulProgress;
    [SerializeField] private Upgrades upgrades;
    [SerializeField] private EctoplasmWallet ectoplasmWallet;
    [SerializeField] private SoulDetailedUI detailedUI;
    [Header("Generations")]
    [SerializeField] private RadialUILayoutBuilder generationLayoutBuilder;
    [SerializeField] private SoulGenerationButton generationButtonPrefab;
    [SerializeField] private SoulGenerationDetailedUI generationDetailedUI;
    [SerializeField] private float generationCenterAngle;
    [SerializeField, Min(0f)] private float generationStepAngle = 45f;
    [SerializeField] private bool generationClockwiseStart = true;
    [Header("Souls")]
    [SerializeField] private RadialUILayoutBuilder soulLayoutBuilder;
    [SerializeField] private SoulBuyButton soulButtonPrefab;
    [SerializeField] private float soulCenterAngle;
    [SerializeField, Min(0f)] private float soulStepAngle = 30f;
    [SerializeField] private bool soulClockwiseStart = true;

    private readonly List<SoulGenerationButton> _generationButtons = new List<SoulGenerationButton>();
    private SoulBuyButton _hoveredButton;
    private SoulData _hoveredSoul;
    private SoulGenerationButton _hoveredGenerationButton;
    private Transform _soulPivot;
    private bool _rebuildSouls;
    private int _availableGenerations;

    public int SelectedGeneration { get; private set; }

    private void Awake()
    {
        if (detailedUI != null) detailedUI.Hide();
        if (generationDetailedUI != null) generationDetailedUI.Hide();
    }

    private void OnEnable()
    {
        Upgrades.StatUpdated += OnStatUpdated;
        SoulProgress.SoulProgressChanged += OnSoulProgressChanged;
        if (soulProgress != null) soulProgress.SelectedSoulChanged += OnSelectedSoulChanged;
    }

    protected override void OnDisable()
    {
        Upgrades.StatUpdated -= OnStatUpdated;
        SoulProgress.SoulProgressChanged -= OnSoulProgressChanged;
        if (soulProgress != null) soulProgress.SelectedSoulChanged -= OnSelectedSoulChanged;
        base.OnDisable();
    }

    protected override bool ValidateReferences()
    {
        bool valid = soulProgress != null && upgrades != null && ectoplasmWallet != null && detailedUI != null &&
            generationLayoutBuilder != null && soulLayoutBuilder != null && generationLayoutBuilder != soulLayoutBuilder &&
            generationButtonPrefab != null && generationButtonPrefab.transform is RectTransform &&
            soulButtonPrefab != null && soulButtonPrefab.transform is RectTransform;
        if (!valid) Debug.LogError("Assign Progress, Upgrades, Wallet, DetailedUI, two distinct builders and RectTransform button prefabs in SoulsUIManager.", this);
        return valid;
    }

    protected override void BuildLayout()
    {
        detailedUI.Setup(soulProgress);
        if (generationDetailedUI != null) generationDetailedUI.Setup(soulProgress);
        HideInfo();
        _availableGenerations = Mathf.Max(1, upgrades.GetGeneration());
        SoulData seniorSoul = soulProgress.GetSeniorUnlockedSoulData();
        SelectedGeneration = Mathf.Clamp(seniorSoul != null ? seniorSoul.Generation : 1, 1, _availableGenerations);
        BuildGenerationButtons();
        _soulPivot = OpeningPivot;
        _rebuildSouls = false;
        BuildSoulButtons();
    }

    private void BuildGenerationButtons()
    {
        _generationButtons.Clear();
        GameObject[] instances = generationLayoutBuilder.Place(OpeningPivot,
            (RectTransform)generationButtonPrefab.transform, _availableGenerations,
            generationCenterAngle, generationStepAngle, generationClockwiseStart);
        for (int i = 0; i < instances.Length; i++)
        {
            SoulGenerationButton button = instances[i].GetComponent<SoulGenerationButton>();
            _generationButtons.Add(button);
            button.Setup(i + 1, this);
        }
    }

    private void BuildSoulButtons()
    {
        List<SoulData> souls = soulProgress.GetSoulDatasForGeneration(SelectedGeneration);
        GameObject[] instances = soulLayoutBuilder.Place(_soulPivot != null ? _soulPivot : OpeningPivot,
            (RectTransform)soulButtonPrefab.transform, souls.Count, soulCenterAngle, soulStepAngle, soulClockwiseStart);
        for (int i = 0; i < instances.Length; i++)
            instances[i].GetComponent<SoulBuyButton>().Setup(souls[i], soulProgress, ectoplasmWallet, this);
    }

    public void SelectGeneration(int generation)
    {
        if (!IsOpen || generation < 1 || generation > _availableGenerations || generation == SelectedGeneration) return;
        SelectedGeneration = generation;
        // Selecting a generation does not end the hover over its button.
        HideSoulInfo();
        foreach (SoulGenerationButton button in _generationButtons)
        {
            if (button == null) continue;
            bool selected = button.Generation == generation;
            button.SetSelected(selected);
            if (selected) _soulPivot = button.transform;
        }
        // Repeated clicks only replace the requested generation, without restarting the fade.
        _rebuildSouls = true;
        soulLayoutBuilder.Clear();
    }

    private void Update()
    {
        if (!IsOpen || !_rebuildSouls || soulLayoutBuilder.IsClearing) return;
        _rebuildSouls = false;
        BuildSoulButtons();
    }

    public void ShowInfo(SoulBuyButton source, SoulData data)
    {
        if (!IsOpen || _rebuildSouls || source == null || data == null) return;
        HideGenerationInfo();
        _hoveredButton = source;
        _hoveredSoul = data;
        detailedUI.DisplayInfo(data);
    }

    public void ShowGenerationInfo(SoulGenerationButton source)
    {
        if (!IsOpen || source == null || generationDetailedUI == null) return;
        HideSoulInfo();
        _hoveredGenerationButton = source;
        generationDetailedUI.DisplayInfo(source.Generation);
    }

    public void HideInfo(SoulBuyButton source)
    {
        if (_hoveredButton == source) HideSoulInfo();
    }

    public void HideInfo(SoulGenerationButton source)
    {
        if (_hoveredGenerationButton == source) HideGenerationInfo();
    }

    public void HideInfo()
    {
        HideSoulInfo();
        HideGenerationInfo();
    }

    private void HideSoulInfo()
    {
        _hoveredButton = null;
        _hoveredSoul = null;
        if (detailedUI != null) detailedUI.Hide();
    }

    private void HideGenerationInfo()
    {
        _hoveredGenerationButton = null;
        if (generationDetailedUI != null) generationDetailedUI.Hide();
    }

    private void OnSoulProgressChanged() => RefreshInfo();
    private void OnSelectedSoulChanged(SoulData data) => RefreshInfo();

    private void RefreshInfo()
    {
        if (!IsOpen) return;
        if (_hoveredButton != null && _hoveredSoul != null) detailedUI.DisplayInfo(_hoveredSoul);
        if (_hoveredGenerationButton != null && generationDetailedUI != null)
            generationDetailedUI.DisplayInfo(_hoveredGenerationButton.Generation);
    }

    private void OnStatUpdated(StatType type)
    {
        if (!IsOpen || type != StatType.Generation) return;
        int available = Mathf.Max(1, upgrades.GetGeneration());
        if (available == _availableGenerations) return;
        _availableGenerations = available;
        BuildGenerationButtons();
        // A generation button may have been the launch point of a queued rebuild.
        _soulPivot = OpeningPivot;
        if (SelectedGeneration > available) SelectGeneration(available);
    }

    protected override void ReleaseLayout(bool immediately)
    {
        _rebuildSouls = false;
        _soulPivot = null;
        HideInfo();
        _generationButtons.Clear();
        if (generationLayoutBuilder != null)
        {
            if (immediately) generationLayoutBuilder.ClearImmediately();
            else generationLayoutBuilder.Clear();
        }
        if (soulLayoutBuilder != null)
        {
            if (immediately) soulLayoutBuilder.ClearImmediately();
            else soulLayoutBuilder.Clear();
        }
    }
}
