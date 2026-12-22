using UnityEngine;
using UnityEngine.Events;

namespace DesktopWindowPrototype
{
    /// <summary>World-object pointer events using the existing hitbox, without physics or a UI Canvas.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(WindowPointerHitbox))]
    [DefaultExecutionOrder(-200)]
    public sealed class WindowPointerEvents : MonoBehaviour
    {
        public bool interactable = true;
        public MouseButtons buttons = MouseButtons.Left;
        [Tooltip("Optional. Uses the window controller's camera, then Camera.main.")]
        public Camera targetCamera;
        public TransparentWindowController desktopWindow;

        public UnityEvent OnPointerEnter = new UnityEvent();
        public UnityEvent OnPointerExit = new UnityEvent();
        public UnityEvent OnPointerDown = new UnityEvent();
        public UnityEvent OnPointerUp = new UnityEvent();
        [Tooltip("Invoked each frame while a press that started on this object is held, including outside its hitbox.")]
        public UnityEvent OnPointerPressed = new UnityEvent();

        public bool IsHovered { get; private set; }
        public bool IsPressed { get; private set; }

        private WindowPointerHitbox hitbox;
        private MouseButtons previousButtons;
        private MouseButtons capturedButtons;

        private void Awake()
        {
            hitbox = GetComponent<WindowPointerHitbox>();
            if (desktopWindow == null)
                desktopWindow = FindAnyObjectByType<TransparentWindowController>();
        }

        private void OnEnable() => previousButtons = DesktopMouseInput.HeldButtons;

        private void Update()
        {
            MouseButtons held = DesktopMouseInput.HeldButtons;
            MouseButtons down = held & ~previousButtons & buttons;
            previousButtons = held;
            if (!interactable || hitbox == null || !hitbox.isActiveAndEnabled)
            {
                CancelInteraction();
                return;
            }

            Camera camera = targetCamera != null ? targetCamera :
                desktopWindow != null && desktopWindow.targetCamera != null ? desktopWindow.targetCamera : Camera.main;
            bool hasWindow = desktopWindow != null && desktopWindow.isActiveAndEnabled;
            bool hovered = TransparentWindowController.TryGetCursorPosition(out Vector2 position) &&
                hitbox.ContainsScreenPoint(camera, position) && (!hasWindow || !desktopWindow.IsPointerOverUI(position));
            if (hovered != IsHovered)
            {
                IsHovered = hovered;
                if (hovered) OnPointerEnter.Invoke();
                else OnPointerExit.Invoke();
            }
            // An animation callback may disable or destroy this component.
            if (this == null || !isActiveAndEnabled || !interactable) return;

            bool allowsPress = Application.isFocused && (!hasWindow || desktopWindow.AllowsGameplayMouse);
            if (IsPressed && (!allowsPress || (held & capturedButtons & buttons) == MouseButtons.None))
                Release();
            else if (!IsPressed && IsHovered && allowsPress && down != MouseButtons.None)
            {
                capturedButtons = down;
                IsPressed = true;
                OnPointerDown.Invoke();
            }
            if (this != null && isActiveAndEnabled && interactable && IsPressed)
                OnPointerPressed.Invoke();
        }

        private void Release()
        {
            if (!IsPressed) return;
            IsPressed = false;
            capturedButtons = MouseButtons.None;
            OnPointerUp.Invoke();
        }

        private void CancelInteraction()
        {
            Release();
            if (!IsHovered) return;
            IsHovered = false;
            OnPointerExit.Invoke();
        }

        private void OnDisable() => CancelInteraction();

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            previousButtons = DesktopMouseInput.HeldButtons;
            CancelInteraction();
        }
    }
}
