using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#elif ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DesktopWindowPrototype
{
    [Flags]
    public enum MouseButtons
    {
        None = 0,
        Left = 1,
        Right = 2,
        Middle = 4,
        Back = 8,
        Forward = 16,
        All = Left | Right | Middle | Back | Forward
    }

    /// <summary>Physical mouse buttons. Windows reads the OS, independent of Player focus.</summary>
    public static class DesktopMouseInput
    {
        public static MouseButtons HeldButtons
        {
            get
            {
                MouseButtons buttons = MouseButtons.None;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                for (int i = 0; i < virtualKeys.Length; i++)
                    if ((GetAsyncKeyState(virtualKeys[i]) & 0x8000) != 0)
                        buttons |= (MouseButtons)(1 << i);
#elif ENABLE_INPUT_SYSTEM
                if (!Application.isFocused || Mouse.current == null) return buttons;
                if (Mouse.current.leftButton.isPressed) buttons |= MouseButtons.Left;
                if (Mouse.current.rightButton.isPressed) buttons |= MouseButtons.Right;
                if (Mouse.current.middleButton.isPressed) buttons |= MouseButtons.Middle;
                if (Mouse.current.backButton.isPressed) buttons |= MouseButtons.Back;
                if (Mouse.current.forwardButton.isPressed) buttons |= MouseButtons.Forward;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (!Application.isFocused) return buttons;
                for (int i = 0; i < 5; i++)
                    if (Input.GetMouseButton(i)) buttons |= (MouseButtons)(1 << i);
#endif
                return buttons;
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static readonly int[] virtualKeys = { 0x01, 0x02, 0x04, 0x05, 0x06 };

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
#endif
    }
}
