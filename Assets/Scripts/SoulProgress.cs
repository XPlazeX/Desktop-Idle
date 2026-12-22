using System.Collections.Generic;
using UnityEngine;

public class SoulProgress : MonoBehaviour
{
    public static event System.Action SoulProgressChanged;

    [SerializeField] private SoulData[] soulDataList = System.Array.Empty<SoulData>();
    [SerializeField] private string startSoulDataId = "worm_soul";
    [SerializeField] private SoulLoader soulLoader;

    private HashSet<string> _unlockedSouls = new HashSet<string>();
    private string _selectedSoulId;

    public event System.Action<SoulData> SelectedSoulChanged;
    public event System.Action<SoulData> SoulUnlocked;
    public SoulData SelectedSoul => FindSoulData(_selectedSoulId) ?? GetSeniorUnlockedSoulData();

    private void Awake() => UnlockStartSoul();

    public void Configure(HashSet<string> unlockedSouls)
    {
        UnlockStartSoul();
        if (unlockedSouls != null) _unlockedSouls.UnionWith(unlockedSouls);

        SoulProgressChanged?.Invoke();
    }

    public void UnlockSoul(string id, bool autoLoaderLoad = true)
    {
        if (!IsSoulDataIDExist(id))
        {
            Debug.LogError($"SoulData with id {id} does not exist!");
            return;
        }

        bool added = _unlockedSouls.Add(id);

        if (autoLoaderLoad)
        {
            SelectSoul(id);
        }

        if (added)
        {
            BecEvents.Raise(SoulUnlocked, FindSoulData(id));
            SoulProgressChanged?.Invoke();
        }
    }

    /// <summary>Unlocked souls can be selected repeatedly without spending currency.</summary>
    public bool SelectSoul(string id)
    {
        SoulData data = FindSoulData(id);
        if (data == null || !IsSoulUnlocked(id)) return false;
        if (_selectedSoulId == id) return true;
        _selectedSoulId = id;
        if (soulLoader != null) soulLoader.LoadSoul(data);
        SelectedSoulChanged?.Invoke(data);
        return true;
    }

    private void UnlockStartSoul()
    {
        if (FindSoulData(startSoulDataId) != null) _unlockedSouls.Add(startSoulDataId);
    }

    public bool IsSoulDataIDExist(string id)
    {
        return FindSoulData(id) != null;
    }

    public bool IsSoulUnlocked(string id)
    {
        return id != null && _unlockedSouls.Contains(id);
    }

    public SoulData GetSoulDataByID(string id)
    {
        SoulData data = FindSoulData(id);
        if (data == null)
        {
            Debug.LogError($"SoulData with id {id} does not exist!");
        }
        return data;
    }

    public SoulData GetSeniorUnlockedSoulData()
    {
        SoulData senior = null;
        if (soulDataList == null) return null;
        foreach (SoulData data in soulDataList)
        {
            if (data == null || !IsSoulUnlocked(data.Id)) continue;
            if (senior == null || data.Generation > senior.Generation ||
                (data.Generation == senior.Generation && data.EctoCapacity > senior.EctoCapacity)) senior = data;
        }
        return senior;
    }

    public List<SoulData> GetAllUnlockedSoulDatas(bool ascendingOrder = true)
    {
        List<SoulData> soulDatas = new List<SoulData>();

        if (soulDataList == null) return soulDatas;
        for (int i = 0; i < soulDataList.Length; i++)
        {
            if (soulDataList[i] != null && _unlockedSouls.Contains(soulDataList[i].Id))
                soulDatas.Add(soulDataList[i]);
        }

        if (ascendingOrder)
            soulDatas.Sort((a, b) => a.EctoCapacity.CompareTo(b.EctoCapacity));
        else
            soulDatas.Sort((a, b) => b.EctoCapacity.CompareTo(a.EctoCapacity));

        return soulDatas;
    }

    /// <summary>Includes locked souls. Catalog order defines their order in the radial menu.</summary>
    public List<SoulData> GetSoulDatasForGeneration(int generation)
    {
        var result = new List<SoulData>();
        if (soulDataList == null) return result;
        var ids = new HashSet<string>();
        foreach (SoulData data in soulDataList)
            if (data != null && data.Generation == generation && ids.Add(data.Id)) result.Add(data);
        return result;
    }

    private SoulData FindSoulData(string id)
    {
        if (string.IsNullOrEmpty(id) || soulDataList == null) return null;
        foreach (SoulData data in soulDataList)
            if (data != null && data.Id == id) return data;
        return null;
    }
}
