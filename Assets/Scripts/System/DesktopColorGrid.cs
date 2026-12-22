using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace DesktopWindowPrototype
{
    /// <summary>
    /// Samples the desktop behind the Player into a bottom-left-origin color grid.
    /// Drives unlit debug squares and copies of a Freeform Light2D template.
    /// Native capture is deliberately unavailable inside the Unity Editor.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class DesktopColorGrid : MonoBehaviour
    {
        public TransparentWindowController windowController;
        public Camera targetCamera;
        [Range(4, 16)] public int gridSize = 4;
        [Range(1, 30)] public int updatesPerSecond = 10;
        [Tooltip("Samples along each side of a cell after desktop downsampling; 8 means 64 samples per cell.")]
        [Range(1, 16)] public int samplesPerCellSide = 8;
        [Tooltip("Color smoothing for squares and lights in seconds. Zero applies captured colors immediately.")]
        [Range(0f, 1f)] public float smoothingSeconds = 0.15f;
        [FormerlySerializedAs("showDebugSquares")]
        public bool debugSquares = true;
        [Range(0.05f, 1f)] public float squareSizeInCell = 0.28f;
        [Tooltip("Unlit premultiplied material used by the transparent window.")]
        public Material debugMaterial;

        [Header("Cell Lights")]
        public bool disableLights;
        [Tooltip("Freeform Light2D to copy for each cell. Copies are activated even if the template is inactive.")]
        public Light2D lightTemplate;
        [Tooltip("Size of the Freeform contour relative to a grid cell. Falloff extends beyond this contour.")]
        [Min(0f)] public float lightCellMultiplier = 1f;
        [Tooltip("0 = white light, 1 = captured cell color. Does not change debug square colors.")]
        [Range(0f, 1f)] public float colorSaturation = 1f;

        public bool HasCapture { get; private set; }
        public string Status { get; private set; } = "Waiting for desktop capture";
        public event Action<DesktopColorGrid> ColorsUpdated;

        private GameObject ownedRoot;
        private GameObject squaresRoot;
        private GameObject lightsRoot;
        private Sprite squareSprite;
        private SpriteRenderer[] squares;
        private Light2D[] lights;
        private Light2D copiedTemplate;
        private bool templateWasEnabled;
        private bool templateSuppressed;
        private Color32[] capturedColors;
        private Color[] targetColors;
        private Color[] displayedColors;
        private int builtGridSize;
        private float nextCaptureAt;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private WindowsDesktopColorCapture capture;
        private bool recordingMode;
#endif

        private void OnEnable()
        {
            SanitizeSettings();
            if (windowController == null) windowController = GetComponent<TransparentWindowController>();
            if (windowController == null) windowController = FindAnyObjectByType<TransparentWindowController>();
            if (targetCamera == null && windowController != null) targetCamera = windowController.targetCamera;
            if (targetCamera == null) targetCamera = Camera.main;
            nextCaptureAt = 0f;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            capture = new WindowsDesktopColorCapture();
            recordingMode = false;
#elif UNITY_EDITOR
            Status = "Editor: layout preview; capture in Windows build";
#else
            Status = "Desktop capture requires Windows 10 2004+";
#endif
        }

        private void OnValidate() => SanitizeSettings();

        private void SanitizeSettings()
        {
            gridSize = Mathf.Clamp(gridSize, 4, 16);
            updatesPerSecond = Mathf.Clamp(updatesPerSecond, 1, 30);
            samplesPerCellSide = Mathf.Clamp(samplesPerCellSide, 1, 16);
            smoothingSeconds = Mathf.Clamp(smoothingSeconds, 0f, 1f);
            squareSizeInCell = Mathf.Clamp(squareSizeInCell, 0.05f, 1f);
            lightCellMultiplier = float.IsNaN(lightCellMultiplier) || float.IsInfinity(lightCellMultiplier)
                ? 1f : Mathf.Max(0f, lightCellMultiplier);
            colorSaturation = float.IsNaN(colorSaturation) ? 1f : Mathf.Clamp01(colorSaturation);
        }

        public void SetGridSize(int size)
        {
            gridSize = Mathf.Clamp(size, 4, 16);
            if (builtGridSize != gridSize)
            {
                HasCapture = false;
                nextCaptureAt = 0f;
            }
        }

        public void SetDebugVisible(bool visible) => debugSquares = visible;

        /// <summary>Latest averaged color in Unity's active color space. (0,0) is the bottom-left cell.</summary>
        public bool TryGetCellColor(int x, int y, out Color color)
        {
            color = Color.clear;
            if (!HasCapture || builtGridSize != gridSize || x < 0 || y < 0 || x >= builtGridSize || y >= builtGridSize)
                return false;
            color = targetColors[x + y * builtGridSize];
            return color.a > 0f;
        }

        public Vector3 GetCellWorldPosition(int x, int y)
        {
            if (targetCamera == null) return transform.position;
            // Match the full client window, including art/VFX padding, after the pixel-art camera updates.
            float depth = Mathf.Lerp(targetCamera.nearClipPlane, targetCamera.farClipPlane, 0.01f);
            return targetCamera.ViewportToWorldPoint(new Vector3((x + 0.5f) / gridSize, (y + 0.5f) / gridSize, depth));
        }

        private void LateUpdate()
        {
            SanitizeSettings();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var keyboard = Keyboard.current;
            if (Application.isFocused && keyboard != null && keyboard.ctrlKey.isPressed &&
                keyboard.shiftKey.isPressed && keyboard.f10Key.wasPressedThisFrame)
                ToggleRecordingMode();
#endif
            if (targetCamera == null || !targetCamera.orthographic)
            {
                HasCapture = false;
                Status = "Assign an orthographic Target Camera";
                if (ownedRoot != null) ownedRoot.SetActive(false);
                return;
            }
            if (builtGridSize != gridSize || ownedRoot == null) RebuildGrid();
            ownedRoot.SetActive(true);

            if (Time.unscaledTime >= nextCaptureAt)
            {
                nextCaptureAt = Time.unscaledTime + 1f / updatesPerSecond;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (recordingMode)
                {
                    Status = HasCapture ? "Recording mode | desktop colors frozen" : "Recording mode | no cached desktop colors";
                }
                else if (windowController == null || !windowController.TryGetNativeWindow(out IntPtr handle))
                {
                    HasCapture = false;
                    Status = "Waiting for transparent Player window";
                }
                else if (capture.TryCapture(handle, gridSize, samplesPerCellSide, capturedColors, out string error))
                {
                    ApplyCapturedColors();
                }
                else
                {
                    HasCapture = false;
                    Status = error;
                    nextCaptureAt = Time.unscaledTime + 1f;
                }
#endif
            }
            UpdateCellColors();
            UpdateSquares();
            UpdateLights();
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private void ToggleRecordingMode()
        {
            if (!recordingMode && !capture.TryRestoreAffinity(out string error))
            {
                UnityEngine.Debug.LogWarning(error, this);
                return;
            }

            // While external capture is allowed, reuse our last valid desktop
            // colors instead of feeding the Player's own pixels back into its lights.
            recordingMode = !recordingMode;
            nextCaptureAt = 0f;
            UnityEngine.Debug.Log(recordingMode
                ? "Recording mode enabled. Desktop color sampling paused."
                : "Recording mode disabled. Resuming live desktop colors.", this);
        }
#endif

        private void ApplyCapturedColors()
        {
            bool snap = !HasCapture;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < capturedColors.Length; i++)
            {
                Color color = capturedColors[i];
                targetColors[i] = linear ? color.linear : color;
                if (snap) displayedColors[i] = targetColors[i];
            }
            HasCapture = true;
            Status = gridSize + " x " + gridSize + " | desktop colors | " + updatesPerSecond + " Hz";
            ColorsUpdated?.Invoke(this);
        }

        private void RebuildGrid()
        {
            DestroyGrid();
            builtGridSize = gridSize;
            HasCapture = false;
            nextCaptureAt = 0f;
            int count = gridSize * gridSize;
            capturedColors = new Color32[count];
            targetColors = new Color[count];
            displayedColors = new Color[count];
            // Separate runtime root avoids inheriting a controller object's scale/rotation.
            ownedRoot = new GameObject("Desktop Color Grid (runtime)");
            SceneManager.MoveGameObjectToScene(ownedRoot, gameObject.scene);
            for (int i = 0; i < count; i++)
                displayedColors[i] = new Color(0.4f, 0.4f, 0.4f, 1f);
        }

        private void CreateSquares()
        {
            squaresRoot = new GameObject("Debug Squares");
            squaresRoot.transform.SetParent(ownedRoot.transform, false);
            squares = new SpriteRenderer[gridSize * gridSize];
            Texture2D white = Texture2D.whiteTexture;
            squareSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one * 0.5f, white.width);
            squareSprite.name = "Desktop Color Square";
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                {
                    int index = x + y * gridSize;
                    var square = new GameObject("Cell " + x + ", " + y, typeof(SpriteRenderer));
                    square.transform.SetParent(squaresRoot.transform, false);
                    var renderer = square.GetComponent<SpriteRenderer>();
                    renderer.sprite = squareSprite;
                    if (debugMaterial != null) renderer.sharedMaterial = debugMaterial;
                    renderer.sortingOrder = 32000;
                    renderer.enabled = false;
                    squares[index] = renderer;
                }
        }

        private void UpdateCellColors()
        {
            if (!HasCapture) return;
            float blend = smoothingSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothingSeconds);
            for (int i = 0; i < displayedColors.Length; i++)
                displayedColors[i] = Color.Lerp(displayedColors[i], targetColors[i], blend);
        }

        private bool CanShowCells()
        {
#if UNITY_EDITOR
            return true;
#else
            return HasCapture;
#endif
        }

        private void UpdateSquares()
        {
            if (!debugSquares)
            {
                DestroySquares();
                return;
            }
            if (squaresRoot == null) CreateSquares();
            bool visible = CanShowCells();
            squaresRoot.SetActive(visible);
            if (!visible) return;
            float cellSide = 2f * targetCamera.orthographicSize * Mathf.Min(1f, targetCamera.aspect) / gridSize;
            float side = cellSide * squareSizeInCell;
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                {
                    int index = x + y * gridSize;
                    var renderer = squares[index];
                    renderer.transform.SetPositionAndRotation(GetCellWorldPosition(x, y), targetCamera.transform.rotation);
                    renderer.transform.localScale = new Vector3(side, side, 1f);
                    renderer.color = displayedColors[index];
                    renderer.enabled = renderer.color.a > 0f;
                }
        }

        private void UpdateLights()
        {
            if (lightTemplate == null || lightTemplate.lightType != Light2D.LightType.Freeform)
            {
                DestroyLights();
                return;
            }
            if (copiedTemplate != lightTemplate)
            {
                DestroyLights();
                copiedTemplate = lightTemplate;
                // Keep the source suppressed even while Disable Lights is on.
                // Prefab assets are copied without modifying their enabled state.
                templateSuppressed = copiedTemplate.gameObject.scene.IsValid();
                templateWasEnabled = copiedTemplate.enabled;
                if (templateSuppressed) copiedTemplate.enabled = false;
            }
            if (disableLights)
            {
                DestroyLightInstances();
                return;
            }
            if (lightsRoot == null) CreateLights();

            bool visible = CanShowCells() && lightCellMultiplier > 0f;
            lightsRoot.SetActive(visible);
            if (!visible) return;
            if (!TryGetLightShapeBounds(lightTemplate.shapePath, out Vector2 shapeCenter, out Vector2 shapeSize))
            {
                lightsRoot.SetActive(false);
                return;
            }

            float cellHeight = 2f * targetCamera.orthographicSize / gridSize;
            Vector3 scale = new Vector3(cellHeight * targetCamera.aspect * lightCellMultiplier / shapeSize.x,
                cellHeight * lightCellMultiplier / shapeSize.y, 1f);
            Quaternion rotation = targetCamera.transform.rotation;
            Vector3 offset = rotation * Vector3.Scale(new Vector3(shapeCenter.x, shapeCenter.y, 0f), scale);
            float depth = Vector3.Dot(lightTemplate.transform.position - targetCamera.transform.position,
                targetCamera.transform.forward);
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                {
                    int index = x + y * gridSize;
                    Light2D light = lights[index];
                    Color cellColor = displayedColors[index];
                    bool available = !HasCapture || targetColors[index].a > 0f;
                    light.enabled = available;
                    Vector3 center = targetCamera.ViewportToWorldPoint(new Vector3(
                        (x + 0.5f) / gridSize, (y + 0.5f) / gridSize, depth));
                    light.transform.SetPositionAndRotation(center - offset, rotation);
                    light.transform.localScale = scale;
                    light.color = GetLightColor(cellColor, colorSaturation);
                }
        }

        private void CreateLights()
        {
            lightsRoot = new GameObject("Cell Lights");
            lightsRoot.transform.SetParent(ownedRoot.transform, false);
            lightsRoot.SetActive(false);
            lights = new Light2D[gridSize * gridSize];
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                {
                    Light2D light = Instantiate(copiedTemplate, lightsRoot.transform, false);
                    light.name = "Cell Light " + x + ", " + y;
                    light.gameObject.SetActive(true);
                    light.enabled = true;
                    lights[x + y * gridSize] = light;
                }
        }

        internal static Color GetLightColor(Color cellColor, float saturation)
        {
            Color color = Color.Lerp(Color.white, cellColor, saturation);
            color.a = 1f;
            return color;
        }

        internal static bool TryGetLightShapeBounds(Vector3[] path, out Vector2 center, out Vector2 size)
        {
            center = size = Vector2.zero;
            if (path == null || path.Length < 3) return false;
            Vector2 minimum = path[0];
            Vector2 maximum = minimum;
            for (int i = 1; i < path.Length; i++)
            {
                minimum = Vector2.Min(minimum, path[i]);
                maximum = Vector2.Max(maximum, path[i]);
            }
            center = (minimum + maximum) * 0.5f;
            size = maximum - minimum;
            return size.x > 0.00001f && size.y > 0.00001f;
        }

        private void OnDisable()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            capture?.Dispose();
            capture = null;
#endif
            HasCapture = false;
            DestroyGrid();
        }

        private void DestroyGrid()
        {
            DestroySquares();
            DestroyLights();
            if (ownedRoot != null)
            {
                ownedRoot.SetActive(false);
                Destroy(ownedRoot);
            }
            ownedRoot = null;
            builtGridSize = 0;
        }

        private void DestroySquares()
        {
            if (squaresRoot != null)
            {
                squaresRoot.SetActive(false);
                Destroy(squaresRoot);
            }
            if (squareSprite != null) Destroy(squareSprite);
            squaresRoot = null;
            squareSprite = null;
            squares = null;
        }

        private void DestroyLights()
        {
            DestroyLightInstances();
            if (templateSuppressed && copiedTemplate != null) copiedTemplate.enabled = templateWasEnabled;
            copiedTemplate = null;
            templateSuppressed = false;
        }

        private void DestroyLightInstances()
        {
            if (lightsRoot != null)
            {
                lightsRoot.SetActive(false);
                Destroy(lightsRoot);
            }
            lightsRoot = null;
            lights = null;
        }
    }
}
