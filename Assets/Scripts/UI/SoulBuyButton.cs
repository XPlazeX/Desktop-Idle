using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SoulBuyButton : MonoBehaviour
{
    [SerializeField] private Image soulIcon;
    [SerializeField] private Button controllingButton;
    [SerializeField] private GameObject priceObject;
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private Sprite hiddenSprite;
    [SerializeField] private GameObject selectedObject;

    private SoulProgress _soulProgress;
    private SoulData _soulData;
    private EctoplasmWallet _ectoplasmWallet;
    private SoulsUIManager _manager;

    public void Setup(SoulData soulData, SoulProgress soulProgress, EctoplasmWallet ectoplasmWallet,
        SoulsUIManager manager = null)
    {
        Unsubscribe();
        _soulData = soulData;
        _soulProgress = soulProgress;
        _ectoplasmWallet = ectoplasmWallet;
        _manager = manager;
        if (isActiveAndEnabled) Subscribe();
        UpdateVisual();
    }

    private void OnEnable()
    {
        SoulProgress.SoulProgressChanged += UpdateVisualCallback;
        Subscribe();
        UpdateVisual();
    }

    private void OnDisable()
    {
        SoulProgress.SoulProgressChanged -= UpdateVisualCallback;
        Unsubscribe();
        HideInfo();
    }

    private void Subscribe()
    {
        if (_soulProgress != null) _soulProgress.SelectedSoulChanged += OnSelectedSoulChanged;
        if (_ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged += OnBalanceChanged;
    }

    private void Unsubscribe()
    {
        if (_soulProgress != null) _soulProgress.SelectedSoulChanged -= OnSelectedSoulChanged;
        if (_ectoplasmWallet != null) _ectoplasmWallet.BalanceChanged -= OnBalanceChanged;
    }

    public void UpdateVisual()
    {
        if (_soulProgress == null || _soulData == null) return;
        bool unlocked = _soulProgress.IsSoulUnlocked(_soulData.Id);
        if (soulIcon != null) soulIcon.sprite = unlocked ? _soulData.Icon : hiddenSprite;
        if (priceObject != null) priceObject.SetActive(!unlocked);
        if (priceLabel != null) priceLabel.text = EctoplasmNumberFormatter.Compact(_soulData.EctoplasmPrice);
        if (selectedObject != null) selectedObject.SetActive(unlocked && _soulProgress.SelectedSoul == _soulData);
        if (controllingButton != null)
            controllingButton.interactable = unlocked || (_ectoplasmWallet != null && _ectoplasmWallet.Balance >= _soulData.EctoplasmPrice);
    }

    public void UpdateVisualCallback() => UpdateVisual();
    private void OnSelectedSoulChanged(SoulData data) => UpdateVisual();
    private void OnBalanceChanged(double balance) => UpdateVisual();

    /// <summary>EventTrigger.PointerEnter or WPE.OnPointerEnter.</summary>
    public void UpdateInfo()
    {
        if (_manager != null) _manager.ShowInfo(this, _soulData);
    }

    /// <summary>EventTrigger.PointerExit or WPE.OnPointerExit.</summary>
    public void HideInfo()
    {
        if (_manager != null) _manager.HideInfo(this);
    }

    /// <summary>Button.onClick: buy a locked soul, or select an already unlocked soul.</summary>
    public void TryBuy()
    {
        if (_soulProgress == null || _soulData == null) return;
        if (!_soulProgress.IsSoulDataIDExist(_soulData.Id)) return;
        if (_soulProgress.IsSoulUnlocked(_soulData.Id))
        {
            _soulProgress.SelectSoul(_soulData.Id);
            return;
        }
        if (_ectoplasmWallet != null && _ectoplasmWallet.TrySpend(_soulData.EctoplasmPrice))
            _soulProgress.UnlockSoul(_soulData.Id);
    }
}
