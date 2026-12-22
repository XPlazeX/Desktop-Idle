using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PreacceleratorIndicator : MonoBehaviour
{
    [SerializeField] private EtherPreaccelerator preaccelerator;
    [SerializeField] private Image progressImage;
    [SerializeField] private TMP_Text remainingTimeText;
    [SerializeField] private GameObject lastTimer;

    [Header("Soul preparation status")]
    [SerializeField] private SpriteRenderer statusIndicator;
    [SerializeField] private Color goodColor = new Color(0.3f, 1f, 0.5f);
    [SerializeField] private Color warningColor = new Color(1f, 0.8f, 0.25f);
    [SerializeField] private Color badColor = new Color(1f, 0.25f, 0.25f);

    private void Awake()
    {
        if (progressImage != null) progressImage.type = Image.Type.Filled;
    }

    private void OnEnable()
    {
        HideLastTime();
        Refresh();
    }

    private void OnDisable() => HideLastTime();
    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (statusIndicator != null)
        {
            bool hasSouls = preaccelerator != null && preaccelerator.CurrentPair != null;
            bool ready = hasSouls && (preaccelerator.State == PreacceleratorState.Ready ||
                preaccelerator.State == PreacceleratorState.AligningForTransfer);
            statusIndicator.color = !hasSouls ? badColor : ready ? goodColor : warningColor;
        }
        if (progressImage != null)
            progressImage.fillAmount = preaccelerator != null ? preaccelerator.PreparationProgress : 0f;
        if (remainingTimeText == null) return;
        float remaining = preaccelerator != null ? preaccelerator.TimeToReady : 0f;
        string formatted = remaining.ToString("0.0", CultureInfo.InvariantCulture);
        if (remainingTimeText.text != formatted) remainingTimeText.text = formatted;
    }

    public void ShowLastTime()
    {
        Refresh();
        if (lastTimer != null) lastTimer.SetActive(true);
    }

    public void HideLastTime()
    {
        if (lastTimer != null) lastTimer.SetActive(false);
    }

    public void HideLatTime() => HideLastTime();
}
