using UnityEngine;

/// <summary>Common lifetime for radial menus. Managers stay active while their layouts are closed.</summary>
public abstract class RadialMenuUIManager : MonoBehaviour
{
    [SerializeField, Tooltip("Default launch point. Can be overridden by OpenFrom/ToggleFrom in a WPE event.")]
    private Transform openingPivot;

    private static RadialMenuUIManager _activeMenu;
    private static int _lastOpenRequestFrame = -1;
    public static bool OpenRequestedThisFrame => _lastOpenRequestFrame == Time.frameCount;
    protected Transform OpeningPivot { get; private set; }
    public bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveMenu()
    {
        _activeMenu = null;
        _lastOpenRequestFrame = -1;
    }

    public void Open() => OpenFrom(openingPivot != null ? openingPivot : transform);

    public void OpenFrom(Transform pivot)
    {
        if (!isActiveAndEnabled) return;
        // The opener's left click must not immediately dismiss the menu it just requested.
        _lastOpenRequestFrame = Time.frameCount;
        if (IsOpen || !ValidateReferences()) return;
        // Only one layout is visible, even if the previous menu was still animating out.
        if (_activeMenu != null && _activeMenu != this) _activeMenu.CloseImmediately();
        _activeMenu = this;
        OpeningPivot = pivot != null ? pivot : transform;
        IsOpen = true;
        BuildLayout();
    }

    public void Toggle() => ToggleFrom(openingPivot != null ? openingPivot : transform);

    public void ToggleFrom(Transform pivot)
    {
        if (IsOpen) Close();
        else OpenFrom(pivot);
    }

    public void Close() => CloseInternal(false);
    public void CloseImmediately() => CloseInternal(true);

    private void CloseInternal(bool immediately)
    {
        IsOpen = false;
        ReleaseLayout(immediately);
        // Keep ownership during the close animation, so another menu can clear its remnants.
        if (immediately && _activeMenu == this) _activeMenu = null;
    }

    protected virtual void OnDisable() => CloseImmediately();

    protected abstract bool ValidateReferences();
    protected abstract void BuildLayout();
    protected abstract void ReleaseLayout(bool immediately);
}
