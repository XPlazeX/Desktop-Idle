using System;
using UnityEngine;

/// <summary>Inspector-owned strings, without ScriptableObjects. Each pool has its own sequence cursor.</summary>
[Serializable]
public class GreatAlchemistMessagePool
{
    public enum SelectionMode { Random, SequentialLoop }
    [SerializeField] private SelectionMode selection = SelectionMode.Random;
    [SerializeField, TextArea] private string[] messages = Array.Empty<string>();
    [SerializeField, Min(0.01f)] private float duration = 4f;
    [NonSerialized] private int nextIndex;

    public float Duration => duration;
    public bool HasMessages
    {
        get
        {
            if (messages != null)
                foreach (string text in messages)
                    if (!string.IsNullOrWhiteSpace(text)) return true;
            return false;
        }
    }

    public bool TryNext(out string text)
    {
        text = null;
        if (!HasMessages) return false;
        if (selection == SelectionMode.SequentialLoop)
        {
            for (int i = 0; i < messages.Length; i++)
            {
                int index = nextIndex % messages.Length;
                nextIndex = (index + 1) % messages.Length;
                if (string.IsNullOrWhiteSpace(messages[index])) continue;
                text = messages[index];
                return true;
            }
        }
        else
        {
            int count = 0;
            foreach (string candidate in messages) if (!string.IsNullOrWhiteSpace(candidate)) count++;
            int chosen = UnityEngine.Random.Range(0, count);
            foreach (string candidate in messages)
            {
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                if (chosen-- == 0) { text = candidate; return true; }
            }
        }
        return false;
    }

    public void ResetSequence() => nextIndex = 0;
}
