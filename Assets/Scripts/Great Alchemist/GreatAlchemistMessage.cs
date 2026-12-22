using TMPro;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GreatAlchemistMessage : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private TypingAnimatedText typingText;
    [Tooltip("Characters per second. Zero shows the complete message immediately.")]
    [SerializeField, Min(0f)] private float printSpeed = 34f;
    private float remaining;
    private readonly Queue<PendingMessage> pending = new Queue<PendingMessage>();

    private struct PendingMessage
    {
        public string Text;
        public float Duration;
    }

    private void Awake() => HideMessage();

    public void ShowMessage(string text, float duration = 3f)
    {
        if (!isActiveAndEnabled || duration <= 0f || string.IsNullOrEmpty(text))
        {
            HideMessage();
            return;
        }
        if (!PrepareTypingText()) return;
        remaining = duration;
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        typingText.ShowText(text, printSpeed);
    }

    public void HideMessage()
    {
        pending.Clear();
        HideCurrent();
    }

    /// <summary>Messages from simultaneous reactions are shown one after another.</summary>
    public void QueueMessage(string text, float duration = 3f)
    {
        if (!isActiveAndEnabled ||
            string.IsNullOrWhiteSpace(text) || duration <= 0f) return;
        if (!PrepareTypingText()) return;
        pending.Enqueue(new PendingMessage { Text = text, Duration = duration });
        ShowNext();
    }

    private void HideCurrent()
    {
        remaining = 0f;
        if (typingText != null) typingText.ClearImmediately();
        if (canvasGroup == null) return;
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private void Update() => Tick(Time.deltaTime);

    private void Tick(float deltaTime)
    {
        if (remaining > 0f)
        {
            // The requested display duration starts after the last character is printed.
            if (typingText != null && !typingText.IsComplete) return;
            remaining -= deltaTime;
            if (remaining <= 0f) HideCurrent();
        }
        ShowNext();
    }

    private void ShowNext()
    {
        if (remaining > 0f || pending.Count == 0) return;
        PendingMessage next = pending.Dequeue();
        ShowMessage(next.Text, next.Duration);
    }

    private bool PrepareTypingText()
    {
        if (canvasGroup == null) return false;
        if (typingText == null && messageText != null)
        {
            typingText = messageText.GetComponent<TypingAnimatedText>();
            if (typingText == null)
                foreach (TypingAnimatedText candidate in messageText.GetComponentsInParent<TypingAnimatedText>(true))
                    if (candidate.Label == messageText) { typingText = candidate; break; }

            // Preserve existing message setups while routing every message through the animator.
            if (typingText == null) typingText = messageText.gameObject.AddComponent<TypingAnimatedText>();
        }
        if (messageText == null && typingText != null) messageText = typingText.Label;
        return typingText != null && typingText.isActiveAndEnabled && typingText.Label != null;
    }

    private void OnDisable() => HideMessage();
}
