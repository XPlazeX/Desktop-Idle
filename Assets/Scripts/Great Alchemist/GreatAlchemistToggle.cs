using UnityEngine;

/// <summary>Override Enable/Disable for custom visual tools, such as a shield animation.</summary>
public class GreatAlchemistToggle : MonoBehaviour
{
    [SerializeField] private GameObject[] objects;
    public bool IsEnabled { get; private set; }

    public virtual void Enable() => SetObjects(true);
    public virtual void Disable() => SetObjects(false);

    protected void SetObjects(bool active)
    {
        IsEnabled = active;
        if (objects == null) return;
        foreach (GameObject visual in objects)
        {
            // The tool must remain callable; do not switch off its host or parents.
            if (visual == null || transform.IsChildOf(visual.transform)) continue;
            if (visual.activeSelf != active) visual.SetActive(active);
        }
    }
}
