using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatUpgradeButton : MonoBehaviour
{
    [SerializeField] private Image statIcon;
    [SerializeField] private Button controllingButton;
    [SerializeField] private GameObject priceObject;
    [SerializeField] private GameObject progressLockObject;
    [SerializeField] private GameObject maxProgressObject;
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private TMP_Text progressLockLabel;

    private Upgrades _upgrades;
    private StatDefinition _statDefinition;
    private EctoplasmWallet _ectoplasmWallet;
    private StatsProgressUIManager _manager;

    public void Setup(StatDefinition statDefinition, Upgrades upgrades, EctoplasmWallet ectoplasmWallet,
        StatsProgressUIManager manager = null)
    {
        if (_ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged -= OnBalanceChanged;
        _statDefinition = statDefinition;
        _upgrades = upgrades;
        _ectoplasmWallet = ectoplasmWallet;
        _manager = manager;
        if (isActiveAndEnabled && _ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged += OnBalanceChanged;
        UpdateVisual();
    }

    private void OnEnable()
    {
        Upgrades.StatUpdated += UpdateVisualCallback;
        if (_ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged += OnBalanceChanged;
        UpdateVisual();
    }

    private void OnDisable()
    {
        Upgrades.StatUpdated -= UpdateVisualCallback;
        if (_ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged -= OnBalanceChanged;
        HideInfo();
    }

    public void UpdateVisual()
    {
        if (_upgrades == null || _statDefinition == null) return;
        int level = _upgrades.GetStatLevel(_statDefinition.StatType);
        bool maxed = level >= _statDefinition.CalculateCurrentMaxLevel(_upgrades.GetGeneration());
        int requirement = _statDefinition.CalculateProgressRequirement(level + 1);
        bool progressPassed = !_statDefinition.UseUpgradeProgressRequirement || _upgrades.GetAllLevelsSum() >= requirement;
        float price = _statDefinition.CalculatePrice(level + 1);

        if (statIcon != null) statIcon.sprite = _statDefinition.Icon;
        if (maxProgressObject != null) maxProgressObject.SetActive(maxed);
        if (priceObject != null) priceObject.SetActive(!maxed && progressPassed);
        if (progressLockObject != null) progressLockObject.SetActive(!maxed && !progressPassed);
        if (progressLockLabel != null) progressLockLabel.text = $"{_upgrades.GetAllLevelsSum()}/{requirement}";
        if (priceLabel != null) priceLabel.text = EctoplasmNumberFormatter.Compact(price);
        if (controllingButton != null)
            controllingButton.interactable = !maxed && progressPassed && _ectoplasmWallet != null && _ectoplasmWallet.Balance >= price;
    }

    // Every stat can affect total progress, and Generation also raises the level caps.
    public void UpdateVisualCallback(StatType statType) => UpdateVisual();
    private void OnBalanceChanged(double balance) => UpdateVisual();

    public void UpdateInfo()
    {
        if (_manager != null) _manager.ShowInfo(this, _statDefinition);
    }

    public void HideInfo()
    {
        if (_manager != null) _manager.HideInfo(this);
    }

    public void TryUpgrade()
    {
        if (_upgrades == null || _statDefinition == null || _ectoplasmWallet == null) return;
        int level = _upgrades.GetStatLevel(_statDefinition.StatType);
        if (level >= _statDefinition.CalculateCurrentMaxLevel(_upgrades.GetGeneration())) return;
        if (_statDefinition.UseUpgradeProgressRequirement &&
            _upgrades.GetAllLevelsSum() < _statDefinition.CalculateProgressRequirement(level + 1)) return;
        if (_ectoplasmWallet.TrySpend(_statDefinition.CalculatePrice(level + 1)))
            _upgrades.SetNextStatLevel(_statDefinition.StatType);
    }
}
