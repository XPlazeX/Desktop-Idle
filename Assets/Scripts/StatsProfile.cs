using UnityEngine;

[CreateAssetMenu(fileName = "StatsProfile", menuName = "StatsProfile", order = 0)]
public class StatsProfile : ScriptableObject 
{
    [SerializeField] private float baseChargeSpeed = 1f;
    [SerializeField] private float baseEffectiveRange = 1f;
    [SerializeField] private float basePrepareSpeed = 1f;
    [SerializeField] private float basePassiveProduction = 1f;
    [SerializeField] private float baseEctoplasmMultiplier = 1f;
    [Space()]
    [SerializeField] private int startGeneration = 1;
    [Space()]
    [SerializeField] private float degradateRange = 1.5f;
    [SerializeField] private float degradatedShargeSpeedMultiplier = 0.1f;
    [SerializeField] private float basePrepareTime = 4f;
    [Space()]
    [SerializeField] private float stepGeneration = 1.1f;
    [SerializeField] private float stepChargeSpeed = 1.1f;
    [SerializeField] private float stepEffectiveRange = 1.1f;
    [SerializeField] private float stepPrepareSpeed = 1.1f;
    [SerializeField] private float stepPassiveProduction = 1.1f;
    [SerializeField] private float stepEctoplasmMultiplier = 1.1f;


    public int StartGeneration { get => startGeneration;}
    public float BaseChargeSpeed { get => baseChargeSpeed;}
    public float BaseEffectiveRange { get => baseEffectiveRange;}
    public float BasePrepareSpeed { get => basePrepareSpeed;}
    public float BasePassiveProduction { get => basePassiveProduction;}
    public float BaseEctoplasmMultiplier { get => baseEctoplasmMultiplier;}
    public float StepChargeSpeed { get => stepChargeSpeed;}
    public float StepEffectiveRange { get => stepEffectiveRange;}
    public float StepPrepareSpeed { get => stepPrepareSpeed; }
    public float StepPassiveProduction { get => stepPassiveProduction; }
    public float StepEctoplasmMultiplier { get => stepEctoplasmMultiplier; }
    public float DegradateRange { get => degradateRange; }
    public float DegradatedChargeSpeedMultiplier { get => degradatedShargeSpeedMultiplier;}
    public float BasePrepareTime { get => basePrepareTime; }
    public float StepGeneration { get => stepGeneration;}
}
