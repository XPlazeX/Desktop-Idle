using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Clears this Button's selection after release/click, preserving pressed and hover transitions.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Button))]
public sealed class ButtonDeselectOnClick : MonoBehaviour, IPointerUpHandler
{
    private Button button;
    private bool deselectRequested;

    private void Awake() => button = GetComponent<Button>();
    private void OnEnable() => button.onClick.AddListener(RequestDeselect);

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) RequestDeselect();
    }

    public void RequestDeselect() => deselectRequested = true;

    private void LateUpdate()
    {
        if (!deselectRequested) return;
        deselectRequested = false;
        EventSystem events = EventSystem.current;
        // A click listener may deliberately select a different control.
        if (events != null && events.currentSelectedGameObject == gameObject)
            events.SetSelectedGameObject(null);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(RequestDeselect);
        deselectRequested = false;
    }
}
