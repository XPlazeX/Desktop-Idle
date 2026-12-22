using UnityEngine;

[CreateAssetMenu(fileName = "SoulData", menuName = "SoulData", order = 0)]
public class SoulData : ScriptableObject 
{
    [SerializeField] private string id = "_soul";
    [SerializeField] private string localizedName;
    [SerializeField][TextArea] private string localizedDescription;
    [SerializeField, TextArea] private string alchemistUnlockMessage;
    [SerializeField] private Sprite icon;
    [Space()]
    [SerializeField][Range(1, 6)] private int generation = 1;
    [SerializeField, Min(0f)] private float ectoCapacity = 1f;
    [SerializeField, Min(0f)] private float etherMass = 1f;
    [SerializeField] private float ectoplasmPrice = 100f;
    [Space()]
    [SerializeField] private SoulObject soulPrefab;

    public string Id { get => id;}
    public int Generation { get => generation;}
    public float EctoCapacity { get => ectoCapacity;}
    public float EtherMass { get => etherMass;}
    public SoulObject SoulPrefab { get => soulPrefab;}
    public string LocalizedName { get => localizedName;}
    public string LocalizedDescription { get => localizedDescription;}
    public string AlchemistUnlockMessage => alchemistUnlockMessage;
    public float EctoplasmPrice { get => ectoplasmPrice;}
    public Sprite Icon { get => icon;}
}
