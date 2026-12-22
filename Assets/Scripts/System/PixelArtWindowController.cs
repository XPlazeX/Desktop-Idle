using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DesktopWindowPrototype
{
    /// <summary>
    /// Renders directly into the window: one art pixel occupies an integer square
    /// of screen pixels. The square window fits the monitor; oversized art is cropped.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class PixelArtWindowController : MonoBehaviour
    {
        public Camera targetCamera;
        [Tooltip("World-space centre of the art canvas. Sprite and parent scale must be 1, without rotation.")]
        public Transform canvasCenter;
        public Vector2Int artResolution = new Vector2Int(512, 512);
        [Min(1)] public int pixelsPerUnit = 64;
        [Tooltip("Total window size relative to the art, not padding on each side. 1.5 = 128 extra art pixels per side for a 512 canvas.")]
        [Min(1f)] public float windowPadding = 1.5f;
        [Range(1, 3)] public int pixelScale = 1;

        public int CurrentScale { get; private set; } = 2;

        private Vector2 fallbackCenter;
        private Camera fallbackCamera;
        private Vector2Int lastDisplaySize;
        private float nextDisplayCheck;
        private bool settingsDirty;
        private bool initialized;
        private Camera configuredCamera;
        private UniversalAdditionalCameraData cameraData;
        private TransparentWindowController transparentWindowController;
        private struct PipelineSettings
        {
            public float renderScale;
            public UpscalingFilterSelection upscalingFilter;
        }
        private readonly Dictionary<UniversalRenderPipelineAsset, PipelineSettings> originalPipelineSettings =
            new Dictionary<UniversalRenderPipelineAsset, PipelineSettings>();

        private IEnumerator Initialize()
        {
            // Let TransparentWindowController remove the native window frame first.
            yield return null;
            initialized = true;
            ApplySettings();
        }

        private void OnEnable()
        {
            SanitizeSettings();
            FindTransparentWindowController();
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null)
            {
                UnityEngine.Debug.LogError("Pixel art window needs a Target Camera.", this);
                enabled = false;
                return;
            }
            // Preserve the unsnapped centre across disable/enable cycles.
            if (fallbackCamera != targetCamera)
            {
                fallbackCamera = targetCamera;
                fallbackCenter = targetCamera.transform.position;
            }
            settingsDirty = true;
            StartCoroutine(Initialize());
        }

        private void OnValidate()
        {
            SanitizeSettings();
            settingsDirty = true;
        }

        private void SanitizeSettings()
        {
            artResolution.x = Mathf.Clamp(artResolution.x, 1, 16384);
            artResolution.y = Mathf.Clamp(artResolution.y, 1, 16384);
            pixelsPerUnit = Mathf.Max(1, pixelsPerUnit);
            windowPadding = float.IsNaN(windowPadding) || float.IsInfinity(windowPadding)
                ? 1.5f : Mathf.Clamp(windowPadding, 1f, 8f);
            pixelScale = Mathf.Clamp(pixelScale, 1, 3);
        }

        /// <summary>All three integer scales remain available, including when the art is cropped.</summary>
        public bool CanUseScale(int scale)
        {
            return scale >= 1 && scale <= 3;
        }

        public Vector2Int GetWindowSize(int scale)
        {
            return CalculateWindowSize(artResolution, windowPadding, Mathf.Clamp(scale, 1, 3), GetDisplaySize());
        }

        // Pure layout calculation, also used by the checks in Assets/Tests/Editor.
        // Cap the window, not the art scale. Camera alignment handles odd pixel sizes.
        public static Vector2Int CalculateWindowSize(Vector2Int art, float padding, int scale, Vector2Int available)
        {
            int paddedWidth = art.x + 2 * Mathf.CeilToInt(art.x * (padding - 1f) * 0.5f);
            int paddedHeight = art.y + 2 * Mathf.CeilToInt(art.y * (padding - 1f) * 0.5f);
            int desiredSide = Mathf.Max(paddedWidth, paddedHeight) * scale;
            int side = Mathf.Max(1, Mathf.Min(desiredSide, Mathf.Min(available.x, available.y)));
            return new Vector2Int(side, side);
        }

        // These parameterless methods are also available in a UI Button's OnClick list.
        public void SetScale1() => SetScale(1);
        public void SetScale2() => SetScale(2);
        public void SetScale3() => SetScale(3);

        public void SetScale(int scale)
        {
            if (!CanUseScale(scale)) return;
            pixelScale = scale;
            ApplySettings();
        }

        [ContextMenu("Apply Pixel Art Window Settings")]
        public void ApplySettings()
        {
            SanitizeSettings();
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            lastDisplaySize = GetDisplaySize();
            CurrentScale = pixelScale;
#if !UNITY_EDITOR
            Vector2Int windowSize = GetWindowSize(CurrentScale);
            // SetResolution is asynchronous. LateUpdate uses the ACTUAL framebuffer
            // dimensions, including during the transition and after OS size limits.
            FindTransparentWindowController();
            if (transparentWindowController != null && transparentWindowController.isActiveAndEnabled)
                transparentWindowController.SetWindowSize(windowSize.x, windowSize.y);
            else
                Screen.SetResolution(windowSize.x, windowSize.y, FullScreenMode.Windowed);
#endif
            settingsDirty = false;
            ApplyCamera();
        }

        private void FindTransparentWindowController()
        {
            if (transparentWindowController != null && transparentWindowController.isActiveAndEnabled) return;
            transparentWindowController = GetComponent<TransparentWindowController>();
            if (transparentWindowController == null || !transparentWindowController.isActiveAndEnabled)
                transparentWindowController = FindAnyObjectByType<TransparentWindowController>();
            if (transparentWindowController != null && transparentWindowController.isActiveAndEnabled) return;
            // FindAnyObjectByType can return a disabled component on an active object.
            foreach (var candidate in FindObjectsByType<TransparentWindowController>())
                if (candidate.isActiveAndEnabled)
                {
                    transparentWindowController = candidate;
                    return;
                }
        }

        private static Vector2Int GetDisplaySize()
        {
#if UNITY_EDITOR
            // Game View dimensions are not the desktop monitor's resolution.
            return new Vector2Int(int.MaxValue, int.MaxValue);
#else
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            // Use the entire monitor, including the taskbar area: Full HD caps at 1080.
            return new Vector2Int(Mathf.Max(1, display.width), Mathf.Max(1, display.height));
#endif
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            if (Time.unscaledTime >= nextDisplayCheck)
            {
                nextDisplayCheck = Time.unscaledTime + 0.5f;
                if (GetDisplaySize() != lastDisplaySize) settingsDirty = true;
            }
            if (settingsDirty) ApplySettings();
            ApplyCamera();
        }

        private void ApplyCamera()
        {
            if (targetCamera == null) return;
            if (configuredCamera != targetCamera)
            {
                configuredCamera = targetCamera;
                targetCamera.TryGetComponent(out cameraData);
                if (targetCamera.TryGetComponent(out PixelPerfectCamera other) && other.enabled)
                    UnityEngine.Debug.LogWarning("Disable Pixel Perfect Camera: PixelArtWindowController owns this camera's projection.", this);
            }

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                if (!originalPipelineSettings.ContainsKey(pipeline))
                    originalPipelineSettings.Add(pipeline, new PipelineSettings
                    {
                        renderScale = pipeline.renderScale,
                        upscalingFilter = pipeline.upscalingFilter
                    });
                // URP's final up/downsampling would undo integer screen-pixel mapping.
                if (pipeline.renderScale != 1f) pipeline.renderScale = 1f;
                // FSR sharpening and STP/TAA can run even at Render Scale 1.
                if (pipeline.upscalingFilter != UpscalingFilterSelection.Point)
                    pipeline.upscalingFilter = UpscalingFilterSelection.Point;
            }
            targetCamera.orthographic = true;
            targetCamera.rect = new Rect(0, 0, 1, 1);
            targetCamera.ResetAspect();
            targetCamera.allowHDR = false;
            targetCamera.allowMSAA = false;
            targetCamera.allowDynamicResolution = false;
            if (cameraData != null)
            {
                cameraData.renderPostProcessing = false;
                cameraData.antialiasing = AntialiasingMode.None;
            }

            // A smaller window crops the scene; it never changes the selected scale.
            CurrentScale = pixelScale;
            float screenPixelsPerUnit = pixelsPerUnit * (float)CurrentScale;
            int width = targetCamera.pixelWidth;
            int height = targetCamera.pixelHeight;
            targetCamera.orthographicSize = Mathf.Max(1, height) / (2f * screenPixelsPerUnit);

            Vector2 center = canvasCenter != null ? (Vector2)canvasCenter.position : fallbackCenter;
            // Half a screen pixel compensates an odd viewport during manual/Game
            // View resizing. The art's lower-left edge still lands on whole pixels.
            center.x += ((width - artResolution.x * CurrentScale) & 1) * 0.5f / screenPixelsPerUnit;
            center.y += ((height - artResolution.y * CurrentScale) & 1) * 0.5f / screenPixelsPerUnit;
            targetCamera.transform.position = new Vector3(center.x, center.y, targetCamera.transform.position.z);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            initialized = false;
            foreach (var entry in originalPipelineSettings)
                if (entry.Key != null)
                {
                    entry.Key.renderScale = entry.Value.renderScale;
                    entry.Key.upscalingFilter = entry.Value.upscalingFilter;
                }
            originalPipelineSettings.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = canvasCenter != null ? canvasCenter.position : transform.position;
            Vector3 size = new Vector3(artResolution.x / (float)pixelsPerUnit, artResolution.y / (float)pixelsPerUnit, 0);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(center, size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(center, size * windowPadding);
        }
    }
}
