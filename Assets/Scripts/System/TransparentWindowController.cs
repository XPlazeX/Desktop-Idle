using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace DesktopWindowPrototype
{
    /// <summary>
    /// A borderless, ordinary top-level Unity Player window. DWM is the first
    /// transparency path; ColorKey is an explicit, binary fallback, not alpha.
    /// Use DX11 with Player Settings > Use DXGI Flip Model Swapchain disabled.
    /// No native calls are compiled into the Editor or non-Windows players.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public sealed class TransparentWindowController : MonoBehaviour
    {
        public enum TransparencyMode { DwmAlpha, ColorKey }

        public Camera targetCamera;
        public bool alwaysOnTop = true;
        public bool transparentBackground = true;
        public TransparencyMode transparencyMode = TransparencyMode.DwmAlpha;
        [Tooltip("Fallback only: exact RGB match becomes invisible; soft edges retain this color.")]
        public Color colorKey = Color.magenta;
        [Header("Pointer input")]
        [Tooltip("Empty areas pass mouse input to applications below. UI Raycast Targets and WindowPointerHitbox components remain interactive. Windows Player only.")]
        public bool clickThroughEmptySpace = true;

        /// <summary>
        /// Current cursor position in Unity screen pixels (bottom-left origin), not world coordinates.
        /// Returns zero when unavailable; check HasCursorPosition or use TryGetCursorPosition.
        /// Windows Player reads the OS cursor even without focus or a held mouse button.
        /// </summary>
        public static Vector2 CursorPosition
        {
            get
            {
                TryGetCursorPosition(out Vector2 position);
                return position;
            }
        }

        /// <summary>True when the cursor is inside the valid Player client area.</summary>
        public static bool HasCursorPosition => TryGetCursorPosition(out _);

        /// <summary>
        /// Reads a fresh screen position. Returns false outside the window or when input is unavailable.
        /// Editor and non-Windows players use Unity input and require focus.
        /// Call from the Unity main thread.
        /// </summary>
        public static bool TryGetCursorPosition(out Vector2 position) => ReadCursorPosition(out position, false);

        /// <summary>
        /// Reads the cursor in Unity screen pixels relative to the Player, including outside its window.
        /// Coordinates may be negative or exceed Screen.width/height; they are not clamped.
        /// Windows Player uses the OS cursor without requiring focus. Editor/non-Windows use focused Unity input.
        /// </summary>
        public static bool TryGetUnboundedCursorPosition(out Vector2 position) => ReadCursorPosition(out position, true);

        private static bool ReadCursorPosition(out Vector2 position, bool allowOutsideWindow)
        {
            position = default;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return cursorSource != null && cursorSource.TryGetNativeWindow(out _) &&
                cursorSource.TryGetPointerPosition(out position, allowOutsideWindow);
#else
            if (!Application.isFocused) return false;
            Vector2 cursor;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return false;
            cursor = Mouse.current.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
            cursor = Input.mousePosition;
#else
            return false;
#endif
#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!allowOutsideWindow &&
                (cursor.x < 0f || cursor.y < 0f || cursor.x >= Screen.width || cursor.y >= Screen.height))
                return false;
            position = cursor;
            return true;
#endif
#endif
        }

        private EventSystem pointerEventSystem;
        private PointerEventData pointerEvent;
        private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();

        /// <summary>Fresh UI hit testing also works while the Player is unfocused.</summary>
        public bool IsPointerOverUI(Vector2 screenPosition)
        {
            EventSystem current = EventSystem.current;
            if (current == null || !current.isActiveAndEnabled) return false;
            if (pointerEventSystem != current || pointerEvent == null)
            {
                pointerEventSystem = current;
                pointerEvent = new PointerEventData(current);
            }
            pointerEvent.Reset();
            pointerEvent.position = screenPosition;
            pointerHits.Clear();
            current.RaycastAll(pointerEvent, pointerHits);
            // Physics raycasters do not make desktop input opaque. Only uGUI
            // graphics participate; their masks and CanvasGroups are respected.
            foreach (RaycastResult hit in pointerHits)
                if (hit.module is GraphicRaycaster) return true;
            return false;
        }

        public bool IsPointerOverInteractiveArea(Vector2 screenPosition)
        {
            if (IsPointerOverUI(screenPosition)) return true;
            Camera camera = targetCamera != null ? targetCamera : Camera.main;
            return WindowPointerHitbox.ContainsAny(camera, screenPosition);
        }

        // The input adapter must not interpret clicks in Explorer (or UI) as BEC actions.
        public bool AllowsGameplayMouse
        {
            get
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (isActiveAndEnabled && clickThroughEmptySpace)
                    return IsOurPlayerWindow(window) && pointerGestureCaptured && !pointerGestureStartedOverUI;
#endif
                return true;
            }
        }

        /// <summary>Returns only this controller's validated Player HWND, never another application's window.</summary>
        internal bool TryGetNativeWindow(out IntPtr handle)
        {
            handle = IntPtr.Zero;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (isActiveAndEnabled && Screen.fullScreenMode == FullScreenMode.Windowed && IsOurPlayerWindow(window))
                handle = window;
#endif
            return handle != IntPtr.Zero;
        }

        /// <summary>Resize the Player, then restore its borderless transparent native window.</summary>
        public void SetWindowSize(int width, int height)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            requestedWindowSize = new Vector2Int(Mathf.Max(1, width), Mathf.Max(1, height));
            resizeVersion++;
            if (isActiveAndEnabled && resizeRoutine == null)
                resizeRoutine = StartCoroutine(ResizeWindow());
#elif !UNITY_EDITOR
            Screen.SetResolution(Mathf.Max(1, width), Mathf.Max(1, height), FullScreenMode.Windowed);
#endif
        }

        /// <summary>Start moving this HWND from a local UI drag gesture.</summary>
        public bool BeginWindowDrag()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!isActiveAndEnabled || !IsOurPlayerWindow(window))
                return false;
            if (!GetCursorPos(out dragStartCursor) || !GetWindowRect(window, out NativeRect rectangle))
            {
                LogWin32Failure("BeginWindowDrag");
                return false;
            }
            dragStartWindow = new NativePoint { x = rectangle.left, y = rectangle.top };
            dragging = true;
            SetClickThrough(false);
            return true;
#else
            return false;
#endif
        }

        /// <summary>Stop on pointer release, focus loss, or disabled drag handle.</summary>
        public void EndWindowDrag()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            dragging = false;
#endif
        }

        /// <summary>Call after changing options in code. Inspector changes are also detected.</summary>
        public void ApplySettings()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = transparentBackground
                    ? (transparencyMode == TransparencyMode.ColorKey
                        ? new Color(colorKey.r, colorKey.g, colorKey.b, 1f)
                        : Color.clear)
                    : new Color(0.08f, 0.08f, 0.08f, 1f);
                // Some HDR render targets have no alpha channel. Start without
                // HDR, MSAA or post effects; the test scene disables URP post too.
                targetCamera.allowHDR = false;
                targetCamera.allowMSAA = false;
            }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Screen.fullScreenMode != FullScreenMode.Windowed || !IsOurPlayerWindow(window))
                return;

            // WS_POPUP means an unframed TOP-LEVEL window, not a desktop child.
            // Keep the other original bits, including WS_VISIBLE / WS_SYSMENU.
            // No SetParent, WS_EX_TOOLWINDOW or activation/focus manipulation.
            int currentStyle = GetWindowLongW(window, GWL_STYLE);
            int style = GetBorderlessStyle(currentStyle);
            bool frameChanged = currentStyle != style;
            if (frameChanged && !WriteStyle(GWL_STYLE, style))
                return;

            bool useColorKey = transparentBackground && transparencyMode == TransparencyMode.ColorKey;
            // Keep LAYERED stable across hover changes. Cross-application mouse
            // passthrough requires LAYERED + TRANSPARENT, including on the DWM path.
            int extendedStyle = GetWindowLongW(window, GWL_EXSTYLE);
            bool useLayered = useColorKey || clickThroughEmptySpace;
            // Color-key attributes persist. Reset them only when explicitly
            // leaving that render mode, never on hover or focus changes.
            if (nativeSettingsApplied && appliedTransparency && appliedMode == TransparencyMode.ColorKey &&
                !useColorKey && (extendedStyle & WS_EX_LAYERED) != 0)
            {
                if (!WriteStyle(GWL_EXSTYLE, extendedStyle & ~WS_EX_LAYERED)) return;
                extendedStyle &= ~WS_EX_LAYERED;
            }
            int desiredExtendedStyle = useLayered ? extendedStyle | WS_EX_LAYERED : extendedStyle & ~WS_EX_LAYERED;
            if (!clickThroughEmptySpace) desiredExtendedStyle &= ~WS_EX_TRANSPARENT;
            bool layeringChanged = ((extendedStyle ^ desiredExtendedStyle) & WS_EX_LAYERED) != 0;
            if (extendedStyle != desiredExtendedStyle && !WriteStyle(GWL_EXSTYLE, desiredExtendedStyle))
                return;

            bool clientChanged = GetClientRect(window, out NativeRect client) &&
                (appliedClientSize.x != client.right - client.left || appliedClientSize.y != client.bottom - client.top);
            bool renderSettingsChanged = !nativeSettingsApplied || frameChanged || layeringChanged || clientChanged ||
                appliedTransparency != transparentBackground || appliedMode != transparencyMode || appliedColorKey != colorKey ||
                appliedScreenSize != new Vector2Int(Screen.width, Screen.height);
            if (renderSettingsChanged)
            {
                var margins = new Margins(transparentBackground && !useColorKey ? -1 : 0);
                int result = DwmExtendFrameIntoClientArea(window, ref margins);
                if (result < 0)
                    UnityEngine.Debug.LogWarning($"DWM frame extension failed: HRESULT 0x{result:X8}. " +
                        "Check DX11/BitBlt settings or explicitly select ColorKey fallback.", this);

                if (useColorKey)
                {
                    Color32 rgb = colorKey;
                    uint key = (uint)(rgb.r | (rgb.g << 8) | (rgb.b << 16));
                    // DWM alpha keeps its own render path; layered color-key
                    // attributes are only used for the explicit fallback mode.
                    if (!SetLayeredWindowAttributes(window, key, 255, LWA_COLORKEY))
                    {
                        LogWin32Failure("SetLayeredWindowAttributes");
                        return;
                    }
                }
            }

            // FRAMECHANGED refreshes cached non-client styles. NOACTIVATE avoids
            // stealing focus when changing topmost or recovering after Alt+Tab.
            // Preserve position and outer size, including negative monitor coords.
            if ((!nativeSettingsApplied || frameChanged || appliedTopmost != alwaysOnTop) &&
                !SetWindowPos(window, alwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST,
                    0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | (frameChanged ? SWP_FRAMECHANGED : 0)))
            {
                LogWin32Failure("SetWindowPos");
                return;
            }

            appliedTopmost = alwaysOnTop;
            appliedTransparency = transparentBackground;
            appliedMode = transparencyMode;
            appliedColorKey = colorKey;
            appliedClickThrough = clickThroughEmptySpace;
            nativeSettingsApplied = true;
            appliedScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (GetClientRect(window, out client))
                appliedClientSize = new Vector2Int(client.right - client.left, client.bottom - client.top);
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static TransparentWindowController cursorSource;
        private IntPtr window;
        private uint processId;
        private int originalStyle, originalExtendedStyle;
        private bool originalRunInBackground;
        private bool appliedTopmost, appliedTransparency;
        private bool appliedClickThrough, nativeSettingsApplied;
        private bool isClickThrough, pointerGestureCaptured, pointerGestureStartedOverUI;
        private int previousPointerButtons;
        private TransparencyMode appliedMode;
        private Color appliedColorKey;
        private float nextWindowCheck;
        private Vector2Int appliedScreenSize, appliedClientSize;
        private Vector2Int requestedWindowSize;
        private uint resizeVersion;
        private Coroutine resizeRoutine;
        private bool dragging;
        private NativePoint dragStartCursor, dragStartWindow;
        private static TransparentWindowController enumerationTarget;
        private static IntPtr enumerationResult;
        private static readonly EnumWindowsCallback enumerateCallback = EnumeratePlayerWindow;

        private void OnEnable()
        {
            cursorSource = this;
            processId = GetCurrentProcessId();
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            StartCoroutine(InitializeWindow());
        }

        private IEnumerator InitializeWindow()
        {
            // The fullscreen transition is asynchronous and can recreate HWND.
            // Never apply desktop styles to an exclusive/fullscreen swapchain.
            if (Screen.fullScreenMode != FullScreenMode.Windowed)
                Screen.fullScreenMode = FullScreenMode.Windowed;
            yield return null;
            ApplySettings();

            float warningAt = Time.realtimeSinceStartup + 10f;
            while (window == IntPtr.Zero)
            {
                if (Screen.fullScreenMode == FullScreenMode.Windowed)
                    window = FindPlayerWindow();
                if (window != IntPtr.Zero)
                    break;
                if (Time.realtimeSinceStartup >= warningAt)
                {
                    UnityEngine.Debug.LogWarning("Waiting for a visible Unity Player HWND owned by this process.", this);
                    warningAt = float.PositiveInfinity;
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }

            originalStyle = GetWindowLongW(window, GWL_STYLE);
            originalExtendedStyle = GetWindowLongW(window, GWL_EXSTYLE);
            nativeSettingsApplied = false;
            pointerGestureCaptured = false;
            previousPointerButtons = GetPointerButtons();
            ApplySettings();
            UpdatePointerRouting();
            UnityEngine.Debug.Log($"Transparent window HWND=0x{window.ToInt64():X}, " +
                $"mode={transparencyMode}, graphics={SystemInfo.graphicsDeviceType}. " +
                "A successful DWM call does not verify desktop alpha; inspect the test scene.", this);
        }

        private IEnumerator ResizeWindow()
        {
            while (isActiveAndEnabled)
            {
                // Startup and HWND recreation are owned by InitializeWindow.
                while (!IsOurPlayerWindow(window))
                    yield return null;

                uint version = resizeVersion;
                Vector2Int size = requestedWindowSize;
                EndWindowDrag();
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);

                // Unity applies SetResolution at the END of this frame and may
                // restore the native caption/styles even if the HWND survives.
                yield return null;
                while (Screen.fullScreenMode != FullScreenMode.Windowed || !IsOurPlayerWindow(window))
                    yield return null;
                ApplySettings();

                // Removing a caption changes client size while preserving the
                // outer rectangle. In a borderless window the two must match
                // the requested pixel dimensions, without the old frame padding.
                ResizeBorderlessWindow(size);

                // Reapply DWM after the resulting client/backbuffer resize too.
                yield return null;
                while (!IsOurPlayerWindow(window))
                    yield return null;
                ApplySettings();
                if (version == resizeVersion)
                    break;
            }
            resizeRoutine = null;
        }

        private void ResizeBorderlessWindow(Vector2Int size)
        {
            if (!IsOurPlayerWindow(window)) return;
            if (!GetWindowRect(window, out NativeRect rectangle))
            {
                LogWin32Failure("GetWindowRect for resize");
                return;
            }
            int x = rectangle.left, y = rectangle.top;
            var monitorInfo = new MonitorInfo { size = (uint)Marshal.SizeOf<MonitorInfo>() };
            IntPtr monitor = MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero && GetMonitorInfoW(monitor, ref monitorInfo))
            {
                // Use full monitor bounds, not the taskbar work area. A 1080px
                // square on Full HD must also start at the monitor's top edge.
                NativeRect bounds = monitorInfo.monitor;
                x = Mathf.Clamp(x, bounds.left, Mathf.Max(bounds.left, bounds.right - size.x));
                y = Mathf.Clamp(y, bounds.top, Mathf.Max(bounds.top, bounds.bottom - size.y));
            }
            if (!SetWindowPos(window, IntPtr.Zero, x, y, size.x, size.y, SWP_NOZORDER | SWP_NOACTIVATE))
                LogWin32Failure("Resize borderless window");
        }

        private static int GetBorderlessStyle(int style)
        {
            return (style & ~WindowFrameStyleMask) | WS_POPUP;
        }

        private void LateUpdate()
        {
            if (Screen.fullScreenMode != FullScreenMode.Windowed || !IsOurPlayerWindow(window))
                return;

            // Also recover from an external SetResolution or Unity restoring
            // styles on this SAME HWND; handle validity alone cannot detect it.
            int style = GetWindowLongW(window, GWL_STYLE);
            bool frameReturned = (style & (WindowFrameStyleMask | WS_POPUP)) != WS_POPUP;
            bool screenChanged = appliedScreenSize.x != Screen.width || appliedScreenSize.y != Screen.height;
            bool clientChanged = GetClientRect(window, out NativeRect client) &&
                (appliedClientSize.x != client.right - client.left || appliedClientSize.y != client.bottom - client.top);
            bool useColorKey = transparentBackground && transparencyMode == TransparencyMode.ColorKey;
            bool layered = (GetWindowLongW(window, GWL_EXSTYLE) & WS_EX_LAYERED) != 0;
            if (frameReturned || screenChanged || clientChanged || layered != (useColorKey || clickThroughEmptySpace))
                ApplySettings();
        }

        private void Update()
        {
            if (window == IntPtr.Zero)
                return;
            UpdatePointerRouting();
            if (dragging)
            {
                // Only read cursor coordinates DURING a UI-initiated gesture.
                // Unity's client coordinates move with the window and would
                // cause feedback/jitter; use Win32 screen coordinates instead.
                if (!IsOurPlayerWindow(window) || !GetCursorPos(out NativePoint cursor))
                    EndWindowDrag();
                else if (!SetWindowPos(window, IntPtr.Zero,
                    dragStartWindow.x + cursor.x - dragStartCursor.x,
                    dragStartWindow.y + cursor.y - dragStartCursor.y,
                    0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE))
                {
                    LogWin32Failure("MoveWindow");
                    EndWindowDrag();
                }
            }
            if (Time.realtimeSinceStartup >= nextWindowCheck)
            {
                nextWindowCheck = Time.realtimeSinceStartup + 1f;
                if (!IsOurPlayerWindow(window))
                {
                    window = IntPtr.Zero;
                    StartCoroutine(InitializeWindow());
                    return;
                }
            }
            if (appliedTopmost != alwaysOnTop || appliedTransparency != transparentBackground ||
                appliedMode != transparencyMode || appliedColorKey != colorKey || appliedClickThrough != clickThroughEmptySpace)
                ApplySettings();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                EndWindowDrag();
                pointerGestureCaptured = false;
                pointerGestureStartedOverUI = false;
                previousPointerButtons = GetPointerButtons();
            }
            // LateUpdate checks for actual restored styles/sizes. Focus alone
            // must not rebuild DWM or send FRAMECHANGED (visible hover flicker).
        }

        private void OnDisable()
        {
            if (cursorSource == this) cursorSource = null;
            EndWindowDrag();
            StopAllCoroutines();
            resizeRoutine = null;
            if (IsOurPlayerWindow(window))
            {
                var margins = new Margins(0);
                DwmExtendFrameIntoClientArea(window, ref margins);
                WriteStyle(GWL_STYLE, originalStyle);
                WriteStyle(GWL_EXSTYLE, originalExtendedStyle);
                bool wasTopmost = (originalExtendedStyle & WS_EX_TOPMOST) != 0;
                SetWindowPos(window, wasTopmost ? HWND_TOPMOST : HWND_NOTOPMOST,
                    0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }
            window = IntPtr.Zero;
            nativeSettingsApplied = false;
            pointerGestureCaptured = false;
            previousPointerButtons = 0;
            Application.runInBackground = originalRunInBackground;
        }

        private void UpdatePointerRouting()
        {
            if (!nativeSettingsApplied || Screen.fullScreenMode != FullScreenMode.Windowed || !IsOurPlayerWindow(window)) return;
            if (!clickThroughEmptySpace)
            {
                SetClickThrough(false);
                previousPointerButtons = GetPointerButtons();
                pointerGestureCaptured = false;
                return;
            }

            bool inside = TryGetPointerPosition(out Vector2 position);
            bool overUI = inside && IsPointerOverUI(position);
            Camera camera = targetCamera != null ? targetCamera : Camera.main;
            bool overInteractive = inside && (overUI || WindowPointerHitbox.ContainsAny(camera, position));
            int buttons = GetPointerButtons();
            if (previousPointerButtons == 0 && buttons != 0)
            {
                // A press that began in Explorer stays there even if its drag
                // later crosses a game hitbox. Only retain our own native press.
                pointerGestureCaptured = overInteractive && !isClickThrough && GetForegroundWindow() == window;
                pointerGestureStartedOverUI = overUI;
            }
            if (buttons == 0)
            {
                pointerGestureCaptured = false;
                pointerGestureStartedOverUI = false;
            }
            previousPointerButtons = buttons;
            bool capture = dragging || (buttons != 0 ? pointerGestureCaptured : overInteractive);
            SetClickThrough(!capture);
        }

        private bool TryGetPointerPosition(out Vector2 position, bool allowOutsideWindow = false)
        {
            position = default;
            // Unity's mouse position may stop changing after another app gets
            // focus. Both native coordinates below use the same DPI space.
            if (!GetCursorPos(out NativePoint cursor) || !ScreenToClient(window, ref cursor) ||
                !GetClientRect(window, out NativeRect client)) return false;
            int width = client.right - client.left, height = client.bottom - client.top;
            if (width <= 0 || height <= 0) return false;
            if (!allowOutsideWindow && (cursor.x < 0 || cursor.y < 0 || cursor.x >= width || cursor.y >= height))
                return false;
            position = new Vector2(cursor.x * (float)Screen.width / width,
                (height - 1 - cursor.y) * (float)Screen.height / height);
            return true;
        }

        private void SetClickThrough(bool value)
        {
            int style = GetWindowLongW(window, GWL_EXSTYLE);
            int desired = value ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT;
            // Hover changes input ONLY: no layer resets, DWM calls or frame rebuilds.
            if (desired == style || WriteStyle(GWL_EXSTYLE, desired)) isClickThrough = value;
        }

        private static int GetPointerButtons()
        {
            return (int)DesktopMouseInput.HeldButtons;
        }

        private IntPtr FindPlayerWindow()
        {
            // GetActiveWindow can be zero during startup / loss of focus. Do not
            // use GetForegroundWindow: it could return another application's HWND.
            IntPtr active = GetActiveWindow();
            if (IsOurPlayerWindow(active))
                return active;
            enumerationTarget = this;
            enumerationResult = IntPtr.Zero;
            try
            {
                // EnumWindows is synchronous on this Unity main thread. A static
                // callback is required for IL2CPP reverse P/Invoke (no closure).
                EnumWindows(enumerateCallback, IntPtr.Zero);
                return enumerationResult;
            }
            finally { enumerationTarget = null; }
        }

        [AOT.MonoPInvokeCallback(typeof(EnumWindowsCallback))]
        private static bool EnumeratePlayerWindow(IntPtr candidate, IntPtr unused)
        {
            if (!enumerationTarget.IsOurPlayerWindow(candidate))
                return true;
            enumerationResult = candidate;
            return false;
        }

        private bool IsOurPlayerWindow(IntPtr candidate)
        {
            if (candidate == IntPtr.Zero || !IsWindow(candidate) || !IsWindowVisible(candidate))
                return false;
            GetWindowThreadProcessId(candidate, out uint ownerProcessId);
            if (ownerProcessId != processId || GetWindow(candidate, GW_OWNER) != IntPtr.Zero)
                return false;
            var className = new StringBuilder(64);
            return GetClassNameW(candidate, className, className.Capacity) > 0 &&
                className.ToString() == "UnityWndClass";
        }

        private bool WriteStyle(int index, int value)
        {
            // A previous style of zero is valid: clear last error before testing.
            SetLastError(0);
            int previous = SetWindowLongW(window, index, value);
            if (previous != 0 || Marshal.GetLastWin32Error() == 0)
                return true;
            LogWin32Failure("SetWindowLongW");
            return false;
        }

        private void LogWin32Failure(string operation)
        {
            UnityEngine.Debug.LogWarning($"{operation} failed: Win32 error {Marshal.GetLastWin32Error()}.", this);
        }

        // GWL_STYLE / GWL_EXSTYLE select the 32-bit window style bitfields.
        // Get/SetWindowLongW are safe on x64 for these fields; HWND stays IntPtr.
        // Pointer fields such as GWLP_WNDPROC would instead require LongPtr APIs.
        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const int WS_CAPTION = 0x00C00000; // Title bar + dialog frame.
        private const int WS_THICKFRAME = 0x00040000; // Standard resizable border.
        private const int WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000;
        private const int WindowFrameStyleMask = WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX;
        private const int WS_POPUP = unchecked((int)0x80000000); // Borderless top-level window.
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020; // Input passthrough on a layered window.
        private const int WS_EX_TOPMOST = 0x00000008; // Saved to restore original z-order.
        private const uint LWA_COLORKEY = 0x00000001; // Exact RGB transparency, no partial alpha.
        private const uint GW_OWNER = 4; // Exclude owned dialogs from HWND lookup.
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004; // Moving must preserve alwaysOnTop and z-order.
        private const uint SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1); // Above ordinary windows.
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2); // Remove topmost status.

        [StructLayout(LayoutKind.Sequential)]
        private struct Margins
        {
            public int left, right, top, bottom;
            public Margins(int value) { left = right = top = bottom = value; }
        }

        // Signed desktop coordinates support monitors left/above the primary.
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint { public int x, y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public uint size;
            public NativeRect monitor, work;
            public uint flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

        // Get desktop cursor position for dragging and unfocused hit testing.
        // This is position sampling, not a global input hook.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(IntPtr hwnd, ref NativePoint point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        // Save the HWND's initial screen position at the start of a UI gesture.
        // Both position and cursor use the same Win32 DPI coordinate space.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rectangle);

        // Track actual client changes even before Unity reports a new Screen size.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rectangle);

        // Negative margins extend DWM glass over the whole client area. HRESULT
        // success alone does not mean Unity's swapchain supplied usable alpha.
        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

        // Thread-local active window: fast lookup, then PID-checked enumeration.
        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        // Enumerates top-level windows, including our Player when it is unfocused.
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private delegate bool EnumWindowsCallback(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr lParam);

        // Reject stale handles before touching styles, including after HWND recreation.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hwnd);

        // Ignore hidden helper windows during startup; minimized windows remain visible.
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        // PID ownership check prevents changing another application's window.
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        // GW_OWNER identifies dialogs / popups owned by another top-level window.
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        // Select UnityWndClass instead of splash/helper windows; title can change.
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetClassNameW(IntPtr hwnd, StringBuilder className, int maxCount);

        // Read original STYLE/EXSTYLE so unrelated bits survive and can be restored.
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int GetWindowLongW(IntPtr hwnd, int index);

        // Write STYLE (caption/border) or EXSTYLE (optional layered flag).
        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern int SetWindowLongW(IntPtr hwnd, int index, int newValue);

        // Apply frame changes and topmost z-order without moving/resizing/activating.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        // Only the optional color-key mode uses layered RGB attributes. The
        // DWM alpha path must not switch to SetLayeredWindowAttributes rendering.
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

        // Native PID avoids Process.MainWindowHandle caching / focus assumptions.
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        // Clear native last error to disambiguate SetWindowLongW's zero return.
        [DllImport("kernel32.dll")]
        private static extern void SetLastError(uint error);
#endif
    }
}
