using TMPro;
using UnityEngine;

public class SoulGenerationButton : MonoBehaviour
{
    [SerializeField] private TMP_Text generationLabel;
    [SerializeField] private GameObject selectedObject;

    private SoulsUIManager _manager;
    public int Generation { get; private set; }

    public void Setup(int generation, SoulsUIManager manager)
    {
        Generation = generation;
        _manager = manager;
        if (generationLabel != null) generationLabel.text = generation.ToString();
        SetSelected(manager != null && manager.SelectedGeneration == generation);
    }

    public void SetSelected(bool selected)
    {
        if (selectedObject != null) selectedObject.SetActive(selected);
    }

    /// <summary>EventTrigger.PointerEnter or WPE.OnPointerEnter.</summary>
    public void UpdateInfo()
    {
        if (_manager != null) _manager.ShowGenerationInfo(this);
    }

    /// <summary>EventTrigger.PointerExit or WPE.OnPointerExit.</summary>
    public void HideInfo()
    {
        if (_manager != null) _manager.HideInfo(this);
    }

    private void OnDisable() => HideInfo();

    /// <summary>Wire to Button.onClick or WPE.OnPointerDown on the prefab.</summary>
    public void SelectGeneration()
    {
        if (_manager != null) _manager.SelectGeneration(Generation);
    }
}
