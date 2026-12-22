using UnityEngine;

/// <summary>Assign ShowMessage() directly in a UnityEvent, including a UI right-click event.</summary>
public class GreatAlchemistMessageList : MonoBehaviour
{
    [SerializeField] private GreatAlchemistController alchemist;
    [SerializeField] private GreatAlchemistMessagePool messages = new GreatAlchemistMessagePool();

    public void ShowMessage()
    {
        if (alchemist != null && messages != null && messages.TryNext(out string text))
            alchemist.QueueMessage(text, messages.Duration);
    }

    public void ResetSequence() => messages?.ResetSequence();
}
