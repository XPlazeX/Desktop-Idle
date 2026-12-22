using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public class SoulGenerationDetailedUI : MonoBehaviour
{
    [SerializeField, Tooltip("Panel to show/hide. Keep the menu manager outside this object.")]
    private GameObject viewRoot;
    [SerializeField] private SoulProgress soulProgress;
    [SerializeField] private TMP_Text headerLabel;
    [SerializeField] private TMP_Text soulListLabel;
    [SerializeField] private string generationNameFormat = "Поколение {0}";
    [SerializeField, Tooltip("Optional names in generation order: index 0 is generation 1. Empty entries use the format above.")]
    private string[] generationNames = Array.Empty<string>();
    [SerializeField] private string lockedSoulName = "???";

    private GameObject ViewRoot => viewRoot != null ? viewRoot : gameObject;
    public string SoulList { get; private set; } = string.Empty;

    public void Setup(SoulProgress source) => soulProgress = source;
    public void Hide() => ViewRoot.SetActive(false);

    public string GetGenerationName(int generation)
    {
        int index = generation - 1;
        if (generationNames != null && index >= 0 && index < generationNames.Length &&
            !string.IsNullOrWhiteSpace(generationNames[index])) return generationNames[index];
        return string.Format(generationNameFormat, generation);
    }

    public string GetSoulList(int generation)
    {
        if (soulProgress == null) return string.Empty;
        List<SoulData> souls = soulProgress.GetSoulDatasForGeneration(generation);
        var text = new StringBuilder();
        foreach (SoulData soul in souls)
        {
            if (text.Length > 0) text.Append('\n');
            text.Append('-');
            text.Append(soulProgress.IsSoulUnlocked(soul.Id) ? soul.LocalizedName : lockedSoulName);
        }
        return text.ToString();
    }

    public void DisplayInfo(int generation)
    {
        if (soulProgress == null || generation < 1) return;
        SoulList = GetSoulList(generation);
        if (headerLabel != null) headerLabel.text = GetGenerationName(generation);
        if (soulListLabel != null) soulListLabel.text = SoulList;
        ViewRoot.SetActive(true);
    }
}
