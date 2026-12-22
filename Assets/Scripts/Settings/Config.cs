using System;

public static class Config
{
    public static event Action ConfigChanged;

    public static bool UseGlobalInput {get; private set;} = true;

    public static void SetUseGlobalInput(bool useGlobal)
    {
        UseGlobalInput = useGlobal;
        ConfigChanged?.Invoke();
    }
}
