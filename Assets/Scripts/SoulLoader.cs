using UnityEngine;

public class SoulLoader : MonoBehaviour
{
    [SerializeField] private SoulSelection soulSelection;

    public void LoadSoul(SoulData soulData)
    {
        if (soulData == null) return;
        if (soulSelection != null) soulSelection.SelectSoul(soulData);
    }
}
