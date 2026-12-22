using System.Collections.Generic;
using DesktopWindowPrototype;
using UnityEngine;

/// <summary>Routes either desktop mouse holds or explicitly registered local controls to BEC.</summary>
[DefaultExecutionOrder(-100)]
public class InputManager : MonoBehaviour
{
    [SerializeField] private BigEtherCollider bigEtherCollider;
    [SerializeField] private MouseButtons globalMouseButtons = MouseButtons.All;

    private readonly HashSet<Object> localSources = new HashSet<Object>();
    private bool useGlobalInput;
    private bool waitingForRelease;
    private bool originalRunInBackground;
    public static bool ActionDown { get; private set; }
    public static bool ActionUp { get; private set; }
    public static bool ActionPressed { get; private set; }

    public void Configure(BigEtherCollider collider) => bigEtherCollider = collider;

    private void OnEnable()
    {
        originalRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        useGlobalInput = Config.UseGlobalInput;
        waitingForRelease = DesktopMouseInput.HeldButtons != MouseButtons.None;
        Config.ConfigChanged += ApplyConfig;
    }

    private void ApplyConfig()
    {
        if (useGlobalInput == Config.UseGlobalInput) return;
        useGlobalInput = Config.UseGlobalInput;
        localSources.Clear();
        waitingForRelease = DesktopMouseInput.HeldButtons != MouseButtons.None;
        // End the old gesture. A held button cannot start one in the new mode.
        Publish(false);
    }

    private void Update()
    {
        MouseButtons held = DesktopMouseInput.HeldButtons;
        if (waitingForRelease)
        {
            waitingForRelease = held != MouseButtons.None;
            Publish(false);
            return;
        }

        localSources.RemoveWhere(source => source == null);
        bool pressed = useGlobalInput
            ? (held & globalMouseButtons) != MouseButtons.None
            : Application.isFocused && localSources.Count != 0;
        Publish(pressed);
    }

    /// <summary>Inspector-friendly input for one manually wired control.</summary>
    public void SetLocalActionPressed(bool pressed) => SetLocalActionPressed(this, pressed);
    public void PressLocalAction() => SetLocalActionPressed(true);
    public void ReleaseLocalAction() => SetLocalActionPressed(false);

    /// <summary>Several controls can hold the action without releasing each other.</summary>
    public void SetLocalActionPressed(Object source, bool pressed)
    {
        if (source == null) return;
        if (!pressed)
            localSources.Remove(source);
        else if (isActiveAndEnabled && !useGlobalInput && !waitingForRelease && Application.isFocused)
            localSources.Add(source);
    }

    private void Publish(bool pressed)
    {
        ActionDown = pressed && !ActionPressed;
        ActionUp = !pressed && ActionPressed;
        ActionPressed = pressed;
        if (bigEtherCollider != null) bigEtherCollider.SetActionPressed(pressed);
    }

    private void OnDisable()
    {
        Config.ConfigChanged -= ApplyConfig;
        localSources.Clear();
        Publish(false);
        ActionDown = false;
        ActionUp = false;
        Application.runInBackground = originalRunInBackground;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && !useGlobalInput)
        {
            localSources.Clear();
            Publish(false);
        }
    }
}
