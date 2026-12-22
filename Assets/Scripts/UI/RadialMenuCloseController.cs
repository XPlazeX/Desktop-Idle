using System.Collections.Generic;
using DesktopWindowPrototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Closes complete radial menus and standalone layouts. Place on a permanently active object.</summary>
[DisallowMultipleComponent]
public class RadialMenuCloseController : MonoBehaviour
{
    [SerializeField] private bool closeOnEscape = true;
    [SerializeField] private bool closeOnRightClickOutsideButtons = true;
    [SerializeField] private bool closeOnLeftClickOutsideButtons = true;
    [SerializeField] private bool closeOnCursorLeave = true;
    [SerializeField, Tooltip("Optional camera for world buttons using WindowPointerHitbox. Defaults to Camera.main.")]
    private Camera targetCamera;

    private bool _wasCursorInside;
    private bool _wasRightPressed;
    private bool _wasLeftPressed;
    private EventSystem _eventSystem;
    private PointerEventData _pointerEvent;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    private void OnEnable()
    {
        _wasCursorInside = TransparentWindowController.TryGetCursorPosition(out _);
        MouseButtons held = DesktopMouseInput.HeldButtons;
        _wasRightPressed = (held & MouseButtons.Right) != 0;
        _wasLeftPressed = (held & MouseButtons.Left) != 0;
    }

    private void Update()
    {
        bool inside = TransparentWindowController.TryGetCursorPosition(out Vector2 position);
        // Use the same native mouse source as WPE: click-through window areas may not reach Unity input.
        MouseButtons held = DesktopMouseInput.HeldButtons;
        bool rightPressed = (held & MouseButtons.Right) != 0;
        bool leftPressed = (held & MouseButtons.Left) != 0;
        bool rightDown = rightPressed && !_wasRightPressed;
        bool leftDown = leftPressed && !_wasLeftPressed;
        bool cursorLeft = _wasCursorInside && !inside;
        _wasCursorInside = inside;
        _wasRightPressed = rightPressed;
        _wasLeftPressed = leftPressed;

        bool escape = Application.isFocused && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        ProcessInput(inside, cursorLeft, rightDown, escape, position, leftDown);
    }

    /// <summary>Shared input handling, also callable by deterministic checks without synthesizing OS input.</summary>
    public void ProcessInput(bool cursorInside, bool cursorLeft, bool rightDown, bool escapeDown, Vector2 position,
        bool leftDown = false)
    {
        if ((closeOnEscape && escapeDown) || (closeOnCursorLeave && cursorLeft))
        {
            CloseAll();
            return;
        }
        bool outsideClick = (closeOnRightClickOutsideButtons && rightDown) ||
            (closeOnLeftClickOutsideButtons && leftDown && !RadialMenuUIManager.OpenRequestedThisFrame);
        if (cursorInside && outsideClick && !IsPointerOverButton(position)) CloseAll();
    }

    public bool IsPointerOverButton(Vector2 position)
    {
        EventSystem current = EventSystem.current;
        if (current != null && current.isActiveAndEnabled)
        {
            if (_eventSystem != current || _pointerEvent == null)
            {
                _eventSystem = current;
                _pointerEvent = new PointerEventData(current);
            }
            _pointerEvent.Reset();
            _pointerEvent.position = position;
            _hits.Clear();
            current.RaycastAll(_pointerEvent, _hits);
            // A graphic covering a button is the actual target; do not inspect buttons behind it.
            foreach (RaycastResult hit in _hits)
                if (hit.module is GraphicRaycaster && hit.gameObject != null) return IsButtonObject(hit.gameObject);
        }

        Camera camera = targetCamera != null ? targetCamera : Camera.main;
        if (camera == null) return false;
        foreach (WindowPointerHitbox hitbox in FindObjectsByType<WindowPointerHitbox>(FindObjectsSortMode.None))
            if (IsButtonObject(hitbox.gameObject) && hitbox.ContainsScreenPoint(camera, position)) return true;
        return false;
    }

    private static bool IsButtonObject(GameObject target)
    {
        return target.GetComponentInParent<Button>() != null ||
            target.GetComponentInParent<StatUpgradeButton>() != null ||
            target.GetComponentInParent<SoulBuyButton>() != null ||
            target.GetComponentInParent<SoulGenerationButton>() != null;
    }

    /// <summary>Cancel manager state first, then clear any layouts not owned by a manager.</summary>
    public void CloseAll()
    {
        foreach (RadialMenuUIManager menu in FindObjectsByType<RadialMenuUIManager>(FindObjectsSortMode.None))
            if (menu.IsOpen) menu.Close();
        foreach (RadialUILayoutBuilder builder in FindObjectsByType<RadialUILayoutBuilder>(FindObjectsSortMode.None))
            if (builder.InstanceCount > 0) builder.Clear();
    }
}
