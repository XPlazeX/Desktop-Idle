using DesktopWindowPrototype;
using UnityEngine;

/// <summary>Connects a world object's pointer hold to local BEC input; animation events remain free to use.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(WindowPointerEvents))]
public sealed class BecInputButton : MonoBehaviour
{
    [SerializeField] private InputManager inputManager;
    private WindowPointerEvents pointer;

    private void Awake()
    {
        pointer = GetComponent<WindowPointerEvents>();
        if (inputManager == null) inputManager = FindAnyObjectByType<InputManager>();
    }

    private void OnEnable()
    {
        pointer.OnPointerDown.AddListener(Press);
        pointer.OnPointerUp.AddListener(Release);
    }

    private void OnDisable()
    {
        pointer.OnPointerDown.RemoveListener(Press);
        pointer.OnPointerUp.RemoveListener(Release);
        Release();
    }

    private void Press()
    {
        if (inputManager != null) inputManager.SetLocalActionPressed(this, true);
    }

    private void Release()
    {
        if (inputManager != null) inputManager.SetLocalActionPressed(this, false);
    }
}
