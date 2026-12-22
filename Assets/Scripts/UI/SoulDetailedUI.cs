using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SoulDetailedUI : MonoBehaviour
{
    [SerializeField, Tooltip("Panel to show/hide. Assign this when DetailedUI is on a logic object alongside the manager. Defaults to this GameObject.")]
    private GameObject viewRoot;
    [SerializeField] private SoulProgress soulProgress;
    [SerializeField] private Image soulIcon;
    [SerializeField] private TMP_Text headerLabel;
    [SerializeField] private string lockedHeaderLocalized = "???";
    [SerializeField] private TMP_Text descriptionLabel;
    [SerializeField] private string lockedDescriptionLocalized = "Неизвестно.";
    [SerializeField] private TMP_Text generationLabel;
    [SerializeField] private TMP_Text capacityLabel;
    [SerializeField] private TMP_Text massLabel;
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private GameObject priceObject;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private string localizedSelected = "Выбрана";
    [SerializeField] private string localizedUnlocked = "Открыта";
    [SerializeField] private string localizedLocked = "Не открыта";

    private GameObject ViewRoot => viewRoot != null ? viewRoot : gameObject;

    public void Setup(SoulProgress source) => soulProgress = source;
    public void Hide() => ViewRoot.SetActive(false);

    public void DisplayInfo(SoulData soulData)
    {
        if (soulProgress == null || soulData == null) return;
        bool unlocked = soulProgress.IsSoulUnlocked(soulData.Id);
        ViewRoot.SetActive(true);
        if (soulIcon != null) soulIcon.sprite = soulData.Icon;
        if (headerLabel != null) headerLabel.text = unlocked ? soulData.LocalizedName : lockedHeaderLocalized;
        if (descriptionLabel != null) descriptionLabel.text = unlocked ? soulData.LocalizedDescription : lockedDescriptionLocalized;
        if (generationLabel != null) generationLabel.text = soulData.Generation.ToString();
        if (capacityLabel != null) capacityLabel.text = EctoplasmNumberFormatter.Compact(soulData.EctoCapacity);
        if (massLabel != null) massLabel.text = EctoplasmNumberFormatter.Compact(soulData.EtherMass);
        if (priceLabel != null) priceLabel.text = EctoplasmNumberFormatter.Compact(soulData.EctoplasmPrice);
        if (priceObject != null) priceObject.SetActive(!unlocked);
        if (statusLabel != null)
            statusLabel.text = !unlocked ? localizedLocked :
                soulProgress.SelectedSoul == soulData ? localizedSelected : localizedUnlocked;
    }
}
