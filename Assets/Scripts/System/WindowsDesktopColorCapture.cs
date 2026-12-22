#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DesktopWindowPrototype
{
    /// <summary>
    /// Captures a small desktop color grid without capturing our Player window.
    /// Windows 10 2004+ and an active DWM compositor are required. This object
    /// owns GDI resources and must be disposed on the Unity main thread.
    /// </summary>
    internal sealed class WindowsDesktopColorCapture : IDisposable
    {
        public RectInt LastClientRect { get; private set; }

        private readonly uint processId = GetCurrentProcessId();
        private bool platformChecked;
        private string platformError;
        private bool disposed;
        private IntPtr excludedWindow;
        private uint previousAffinity;
        private bool changedAffinity;
        private bool exclusionInstalled;
        private bool compositionReady;
        private IntPtr memoryDc;
        private IntPtr bitmap;
        private IntPtr oldBitmap;
        private IntPtr bitmapBits;
        private int bufferSide;
        private byte[] pixels;

        /// <summary>
        /// Colors use bottom-left row-major order (x + y * gridSize). Alpha zero
        /// means that a cell has no on-screen samples. HALFTONE is a practical
        /// approximation: its filtering and the final averages use 8-bit sRGB,
        /// not physically correct linear-light integration.
        /// </summary>
        public bool TryCapture(IntPtr hwnd, int gridSize, int samplesPerCellSide,
            Color32[] colors, out string error)
        {
            error = null;
            LastClientRect = default;
            if (colors != null)
                Array.Clear(colors, 0, colors.Length);
            if (disposed)
                return Fail("Desktop capture has been disposed.", out error);
            if (gridSize < 1 || gridSize > 16 || samplesPerCellSide < 1 ||
                samplesPerCellSide > 16 || colors == null || colors.Length < gridSize * gridSize)
                return Fail("Desktop capture needs a 1..16 grid, 1..16 samples per cell side, and a matching color buffer.", out error);

            if (!CheckPlatform(out error))
                return false;
            if (!IsOurTopLevelWindow(hwnd))
            {
                if (!TryRestoreAffinity(out error))
                    return false;
                return Fail("Waiting for an owned top-level Player window.", out error);
            }
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd))
                return Fail("Desktop capture is paused while the Player window is hidden or minimized.", out error);
            int compositionResult = DwmIsCompositionEnabled(out bool compositionEnabled);
            if (compositionResult < 0 || !compositionEnabled)
                return Fail("Desktop capture requires desktop composition (DWM).", out error);
            if (!EnsureExcluded(hwnd, out error))
                return false;

            if (!GetClientRect(hwnd, out NativeRect client))
                return NativeFailure("GetClientRect", out error);
            var origin = new NativePoint { x = client.left, y = client.top };
            if (!ClientToScreen(hwnd, ref origin))
                return NativeFailure("ClientToScreen", out error);
            int width = client.right - client.left;
            int height = client.bottom - client.top;
            if (width <= 0 || height <= 0)
                return Fail("The Player client area is empty.", out error);
            LastClientRect = new RectInt(origin.x, origin.y, width, height);

            int side = gridSize * samplesPerCellSide;
            long virtualLeft = GetSystemMetrics(SM_XVIRTUALSCREEN);
            long virtualTop = GetSystemMetrics(SM_YVIRTUALSCREEN);
            long virtualRight = virtualLeft + GetSystemMetrics(SM_CXVIRTUALSCREEN);
            long virtualBottom = virtualTop + GetSystemMetrics(SM_CYVIRTUALSCREEN);
            long visibleLeft = Math.Max((long)origin.x, virtualLeft);
            long visibleTop = Math.Max((long)origin.y, virtualTop);
            long visibleRight = Math.Min((long)origin.x + width, virtualRight);
            long visibleBottom = Math.Min((long)origin.y + height, virtualBottom);
            if (visibleRight <= visibleLeft || visibleBottom <= visibleTop)
                return Fail("The Player window is outside the virtual desktop.", out error);

            // Keep the grid anchored to the FULL client area when a window is
            // partly off-screen. Only capture sample bins wholly on the desktop;
            // stretching the visible rectangle over the full grid would shift
            // colors to the wrong cells and include invalid desktop pixels.
            int sampleLeft = DivideCeiling((visibleLeft - origin.x) * side, width);
            int sampleTop = DivideCeiling((visibleTop - origin.y) * side, height);
            int sampleRight = (int)((visibleRight - origin.x) * side / width);
            int sampleBottom = (int)((visibleBottom - origin.y) * side / height);
            if (sampleLeft >= sampleRight || sampleTop >= sampleBottom)
                return Fail("No complete desktop samples are visible in the Player window.", out error);

            // Integer source edges can differ from the ideal sampling transform
            // by less than one desktop pixel. Both edges stay inside the valid
            // source rectangle; partially visible sample bins remain invalid.
            int sourceLeft = origin.x + DivideCeiling((long)sampleLeft * width, side);
            int sourceTop = origin.y + DivideCeiling((long)sampleTop * height, side);
            int sourceRight = origin.x + (int)((long)sampleRight * width / side);
            int sourceBottom = origin.y + (int)((long)sampleBottom * height / side);
            if (sourceRight <= sourceLeft || sourceBottom <= sourceTop)
                return Fail("The visible desktop sampling area is empty.", out error);

            IntPtr screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero)
                return NativeFailure("GetDC(desktop)", out error);
            try
            {
                if (!EnsureBuffer(screenDc, side, out error))
                    return false;
                if (!StretchBlt(memoryDc, sampleLeft, sampleTop,
                    sampleRight - sampleLeft, sampleBottom - sampleTop,
                    screenDc, sourceLeft, sourceTop,
                    sourceRight - sourceLeft, sourceBottom - sourceTop, SRCCOPY | CAPTUREBLT))
                    return NativeFailure("StretchBlt(desktop)", out error);
                // Required before using CreateDIBSection's bits pointer. A GDI
                // drawing call can otherwise still be queued on this thread.
                if (!GdiFlush())
                    return NativeFailure("GdiFlush", out error);
                Marshal.Copy(bitmapBits, pixels, 0, pixels.Length);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }

            AverageCells(pixels, gridSize, samplesPerCellSide,
                new RectInt(sampleLeft, sampleTop, sampleRight - sampleLeft, sampleBottom - sampleTop), colors);
            return true;
        }

        // Pure managed reduction, kept separate so channel order, Y inversion,
        // partial visibility and all graphics quality sizes can be verified
        // without a live desktop or any native calls. validSamples is top-down.
        internal static void AverageCells(byte[] sourcePixels, int gridSize, int samplesPerCellSide,
            RectInt validSamples, Color32[] colors)
        {
            if (gridSize < 1 || gridSize > 16 || samplesPerCellSide < 1 || samplesPerCellSide > 16)
                throw new ArgumentOutOfRangeException(nameof(gridSize));
            int side = gridSize * samplesPerCellSide;
            if (sourcePixels == null || sourcePixels.Length < side * side * 4)
                throw new ArgumentException("The BGRA buffer is smaller than the sampling grid.", nameof(sourcePixels));
            if (colors == null || colors.Length < gridSize * gridSize)
                throw new ArgumentException("The color buffer is smaller than the cell grid.", nameof(colors));
            int sampleLeft = Math.Max(0, validSamples.xMin);
            int sampleTop = Math.Max(0, validSamples.yMin);
            int sampleRight = Math.Min(side, validSamples.xMax);
            int sampleBottom = Math.Min(side, validSamples.yMax);
            Array.Clear(colors, 0, colors.Length);
            for (int cellY = 0; cellY < gridSize; cellY++)
            {
                int topY = (gridSize - 1 - cellY) * samplesPerCellSide;
                int y0 = Math.Max(topY, sampleTop);
                int y1 = Math.Min(topY + samplesPerCellSide, sampleBottom);
                for (int cellX = 0; cellX < gridSize; cellX++)
                {
                    int x0 = Math.Max(cellX * samplesPerCellSide, sampleLeft);
                    int x1 = Math.Min((cellX + 1) * samplesPerCellSide, sampleRight);
                    int count = Math.Max(0, x1 - x0) * Math.Max(0, y1 - y0);
                    if (count == 0)
                        continue;
                    int red = 0, green = 0, blue = 0;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            int offset = (x + y * side) * 4;
                            blue += sourcePixels[offset];
                            green += sourcePixels[offset + 1];
                            red += sourcePixels[offset + 2];
                        }
                    colors[cellX + cellY * gridSize] = new Color32(
                        (byte)((red + count / 2) / count),
                        (byte)((green + count / 2) / count),
                        (byte)((blue + count / 2) / count), 255);
                }
            }
        }

        private bool CheckPlatform(out string error)
        {
            if (!platformChecked)
            {
                platformChecked = true;
                var version = new OsVersionInfo { size = (uint)Marshal.SizeOf<OsVersionInfo>() };
                int status = RtlGetVersion(ref version);
                if (status != 0 || version.major < 10 || (version.major == 10 && version.build < 19041))
                    platformError = "Capturing colors behind the Player requires Windows 10 version 2004 (build 19041) or newer.";
                // Older Windows silently treats 0x11 as WDA_MONITOR, producing
                // an empty/black rectangle instead of the desktop behind us.
            }
            error = platformError;
            return error == null;
        }

        private bool EnsureExcluded(IntPtr hwnd, out string error)
        {
            error = null;
            if (excludedWindow != hwnd)
            {
                if (!TryRestoreAffinity(out error))
                    return false;
                // Microsoft documents the getter as layered-window-only. Our
                // DWM window can be non-layered when mouse passthrough is off.
                // This feature owns affinity for the HWND supplied by
                // TransparentWindowController, which never changes affinity.
                // Preserve the queried state when available; otherwise its
                // known initial policy is WDA_NONE. Do not change window styles
                // merely to make the optional getter succeed.
                if (!GetWindowDisplayAffinity(hwnd, out uint affinity))
                    affinity = 0;
                previousAffinity = affinity;
                excludedWindow = hwnd;
            }
            bool affinityReadable = GetWindowDisplayAffinity(hwnd, out uint currentAffinity);
            if ((affinityReadable && currentAffinity != WDA_EXCLUDEFROMCAPTURE) ||
                (!affinityReadable && !exclusionInstalled))
            {
                if (!SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE))
                    return NativeFailure("SetWindowDisplayAffinity (cannot exclude the Player from desktop capture)", out error);
                changedAffinity = true;
                exclusionInstalled = true;
                compositionReady = false;
            }
            else if (affinityReadable && currentAffinity == WDA_EXCLUDEFROMCAPTURE)
                exclusionInstalled = true;
            if (!compositionReady)
            {
                // Wait for the first DWM presentation with exclusion enabled;
                // otherwise the first sample can still contain our own sprites.
                int result = DwmFlush();
                if (result < 0)
                    return Fail($"Waiting for desktop composition: HRESULT 0x{result:X8}.", out error);
                compositionReady = true;
            }
            return true;
        }

        private bool EnsureBuffer(IntPtr screenDc, int side, out string error)
        {
            error = null;
            if (bitmap != IntPtr.Zero && bufferSide == side)
                return true;
            ReleaseBuffer();
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
                return NativeFailure("CreateCompatibleDC", out error);
            var info = new BitmapInfo
            {
                header = new BitmapInfoHeader
                {
                    size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    width = side,
                    height = -side, // Top-down rows; 32-bit BI_RGB gives B,G,R,unused.
                    planes = 1,
                    bitCount = 32,
                    compression = 0
                }
            };
            bitmap = CreateDIBSection(screenDc, ref info, 0, out bitmapBits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || bitmapBits == IntPtr.Zero)
            {
                string failure = NativeError("CreateDIBSection");
                ReleaseBuffer();
                return Fail(failure, out error);
            }
            oldBitmap = SelectObject(memoryDc, bitmap);
            if (oldBitmap == IntPtr.Zero || oldBitmap == new IntPtr(-1))
            {
                string failure = NativeError("SelectObject");
                oldBitmap = IntPtr.Zero;
                ReleaseBuffer();
                return Fail(failure, out error);
            }
            if (SetStretchBltMode(memoryDc, HALFTONE) == 0 ||
                !SetBrushOrgEx(memoryDc, 0, 0, IntPtr.Zero))
            {
                string failure = NativeError("SetStretchBltMode / SetBrushOrgEx");
                ReleaseBuffer();
                return Fail(failure, out error);
            }
            bufferSide = side;
            pixels = new byte[side * side * 4];
            return true;
        }

        /// <summary>Release our capture exclusion without disposing the sampling buffer.</summary>
        public bool TryRestoreAffinity(out string error)
        {
            error = null;
            // Never touch a destroyed/reused HWND belonging to another process.
            // A readable subsequent setting is respected; if the getter is
            // unavailable on the ordinary DWM window, the ownership policy above
            // permits restoring our saved value (WDA_NONE if initially unreadable).
            if (changedAffinity && IsOurTopLevelWindow(excludedWindow))
            {
                bool readable = GetWindowDisplayAffinity(excludedWindow, out uint current);
                if ((!readable || current == WDA_EXCLUDEFROMCAPTURE) &&
                    !SetWindowDisplayAffinity(excludedWindow, previousAffinity))
                    return NativeFailure("SetWindowDisplayAffinity (restore capture visibility)", out error);
            }
            excludedWindow = IntPtr.Zero;
            previousAffinity = 0;
            changedAffinity = false;
            exclusionInstalled = false;
            compositionReady = false;
            return true;
        }

        private bool IsOurTopLevelWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || GetAncestor(hwnd, GA_ROOT) != hwnd)
                return false;
            return GetWindowThreadProcessId(hwnd, out uint owner) != 0 && owner == processId;
        }

        private void ReleaseBuffer()
        {
            if (memoryDc != IntPtr.Zero && oldBitmap != IntPtr.Zero)
                SelectObject(memoryDc, oldBitmap);
            oldBitmap = IntPtr.Zero;
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            if (memoryDc != IntPtr.Zero)
                DeleteDC(memoryDc);
            bitmap = memoryDc = bitmapBits = IntPtr.Zero;
            bufferSide = 0;
            pixels = null;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            if (!TryRestoreAffinity(out string error))
                UnityEngine.Debug.LogWarning(error);
            ReleaseBuffer();
            LastClientRect = default;
            disposed = true;
        }

        private static int DivideCeiling(long numerator, int denominator) =>
            (int)((numerator + denominator - 1) / denominator);

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static string NativeError(string operation) =>
            $"{operation} failed: Win32 error {Marshal.GetLastWin32Error()}.";

        private static bool NativeFailure(string operation, out string error) =>
            Fail(NativeError(operation), out error);

        private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        private const uint GA_ROOT = 2;
        private const uint SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
        private const int HALFTONE = 4;
        private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint { public int x, y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public uint size;
            public int width, height;
            public ushort planes, bitCount;
            public uint compression, imageSize;
            public int pixelsPerMeterX, pixelsPerMeterY;
            public uint colorsUsed, colorsImportant;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo { public BitmapInfoHeader header; public uint color; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OsVersionInfo
        {
            public uint size, major, minor, build, platform;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string servicePack;
        }

        [DllImport("ntdll.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RtlGetVersion(ref OsVersionInfo version);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
        [DllImport("dwmapi.dll")]
        private static extern int DwmIsCompositionEnabled([MarshalAs(UnmanagedType.Bool)] out bool enabled);
        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rectangle);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClientToScreen(IntPtr hwnd, ref NativePoint point);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage,
            out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr value);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr previous);
        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool StretchBlt(IntPtr destination, int destinationX, int destinationY,
            int destinationWidth, int destinationHeight, IntPtr source, int sourceX, int sourceY,
            int sourceWidth, int sourceHeight, uint operation);
        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GdiFlush();
        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr value);
        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteDC(IntPtr dc);
    }
}
#endif
