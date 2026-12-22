using UnityEngine;
using UnityEngine.EventSystems;

namespace DesktopWindowPrototype
{
    /// <summary>
    /// Attach to a UI Image with Raycast Target enabled, under a Canvas with
    /// GraphicRaycaster. The scene needs EventSystem + InputSystemUIInputModule.
    /// Use a separate handle so ordinary buttons keep their click behavior.
    /// Window movement is intentionally unavailable in the Unity Editor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WindowDragHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler,
        IDragHandler, IEndDragHandler, IPointerUpHandler
    {
        public TransparentWindowController windowController;
        private bool dragging;
        private int pointerId;

        private void Awake()
        {
            if (windowController == null)
                windowController = FindAnyObjectByType<TransparentWindowController>();
        }

        // Gives EventSystem a pointer press target so OnPointerUp also reaches
        // this handle. OnEndDrag remains the normal drag-release cleanup.
        public void OnPointerDown(PointerEventData eventData) { }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || windowController == null)
                return;
            dragging = windowController.BeginWindowDrag();
            pointerId = eventData.pointerId;
        }

        // Required for EventSystem to identify this object as a drag handler.
        // Controller.Update moves HWND every frame using stable desktop coords.
        public void OnDrag(PointerEventData eventData) { }

        public void OnEndDrag(PointerEventData eventData) { StopDrag(eventData); }
        public void OnPointerUp(PointerEventData eventData) { StopDrag(eventData); }

        private void StopDrag(PointerEventData eventData)
        {
            if (dragging && eventData.pointerId == pointerId &&
                eventData.button == PointerEventData.InputButton.Left)
                StopDragging();
        }

        private void OnDisable()
        {
            StopDragging();
        }

        private void StopDragging()
        {
            if (dragging && windowController != null)
                windowController.EndWindowDrag();
            dragging = false;
        }
    }
}
