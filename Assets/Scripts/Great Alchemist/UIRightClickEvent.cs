using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>Place on a raycastable UI element under a Canvas with a GraphicRaycaster.</summary>
[DisallowMultipleComponent]
public class UIRightClickEvent : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private UnityEvent onRightClick = new UnityEvent();
    public UnityEvent OnRightClick => onRightClick;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (isActiveAndEnabled && eventData != null && eventData.button == PointerEventData.InputButton.Right)
            onRightClick.Invoke();
    }
}
