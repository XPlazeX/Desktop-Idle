using System;
using UnityEngine;

/// <summary>Observers (including unfinished views) cannot interrupt simulation handoffs.</summary>
internal static class BecEvents
{
    public static void Raise(Action observers)
    {
        if (observers == null) return;
        foreach (Action observer in observers.GetInvocationList())
        {
            try { observer(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }

    public static void Raise<T>(Action<T> observers, T value)
    {
        if (observers == null) return;
        foreach (Action<T> observer in observers.GetInvocationList())
        {
            try { observer(value); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
