using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DesktopWindowPrototype
{
    /// <summary>Temporary, fixed-screen-pixel controls for the three integer art scales.</summary>
    [DisallowMultipleComponent]
    public sealed class PixelArtScaleButtons : MonoBehaviour
    {
        public PixelArtWindowController windowController;
        [Tooltip("Use the transparent window's premultiplied UI material.")]
        public Material uiMaterial;

        private GameObject ownedCanvas;
        private GameObject ownedEventSystem;
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] labels = new Text[3];
        private Text status;
        private float nextRefresh;

        private void OnEnable()
        {
            if (windowController == null)
                windowController = FindAnyObjectByType<PixelArtWindowController>();
            CreateControls();
            RefreshControls();
        }

        private void Update()
        {
            // Refresh dimensions after moving or resizing the window.
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            RefreshControls();
        }

        private void CreateControls()
        {
            ownedCanvas = new GameObject("Pixel Art Scale Controls", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownedCanvas.transform.SetParent(transform, false);
            var canvas = ownedCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = ownedCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var panel = new GameObject("Scale Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(ownedCanvas.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -8f);
            panelRect.sizeDelta = new Vector2(300f, 65f);
            ConfigureGraphic(panel.GetComponent<Image>(), new Color(0.06f, 0.09f, 0.12f, 0.9f));

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < buttons.Length; i++)
            {
                int scale = i + 1;
                var buttonObject = new GameObject("Scale x" + scale, typeof(RectTransform),
                    typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(panel.transform, false);
                var rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2((i - (buttons.Length - 1) * 0.5f) * 84f, -6f);
                rect.sizeDelta = new Vector2(78f, 30f);
                var image = buttonObject.GetComponent<Image>();
                ConfigureGraphic(image, new Color(0.22f, 0.3f, 0.38f, 1f));
                buttons[i] = buttonObject.GetComponent<Button>();
                buttons[i].targetGraphic = image;
                buttons[i].onClick.AddListener(() => SelectScale(scale));
                labels[i] = CreateLabel(buttonObject.transform, "1 : " + scale, font, 16);
            }

            status = CreateLabel(panel.transform, string.Empty, font, 12);
            var statusRect = status.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 0f);
            statusRect.anchorMax = new Vector2(1f, 0f);
            statusRect.pivot = new Vector2(0.5f, 0f);
            statusRect.offsetMin = new Vector2(5f, 3f);
            statusRect.offsetMax = new Vector2(-5f, 25f);

            if (FindAnyObjectByType<EventSystem>() != null) return;
            ownedEventSystem = new GameObject("Pixel Art Scale EventSystem", typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            ownedEventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private Text CreateLabel(Transform parent, string text, Font font, int size)
        {
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.GetComponent<Text>();
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = text;
            label.raycastTarget = false;
            ConfigureGraphic(label, Color.white);
            return label;
        }

        private void ConfigureGraphic(Graphic graphic, Color color)
        {
            graphic.color = color;
            if (uiMaterial != null) graphic.material = uiMaterial;
        }

        private void SelectScale(int scale)
        {
            if (windowController == null) return;
            windowController.SetScale(scale);
            RefreshControls();
        }

        private void RefreshControls()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = windowController != null && windowController.CurrentScale == i + 1;
                buttons[i].interactable = windowController != null && windowController.CanUseScale(i + 1);
                labels[i].text = selected ? "[1 : " + (i + 1) + "]" : "1 : " + (i + 1);
            }
            if (windowController == null)
            {
                status.text = "Assign a Pixel Art Window Controller";
                return;
            }
            status.text = "x" + windowController.CurrentScale + "  |  " + Screen.width + " x " + Screen.height +
#if UNITY_EDITOR
                " px Game View (preview)";
#else
                " px";
#endif
            if (Screen.width < windowController.artResolution.x * windowController.CurrentScale ||
                Screen.height < windowController.artResolution.y * windowController.CurrentScale)
                status.text += " | art cropped";
        }

        private void OnDisable()
        {
            // Existing scene UI and its EventSystem remain owned by the scene.
            if (ownedCanvas != null)
            {
                ownedCanvas.SetActive(false);
                Destroy(ownedCanvas);
            }
            if (ownedEventSystem != null)
            {
                ownedEventSystem.SetActive(false);
                Destroy(ownedEventSystem);
            }
            ownedCanvas = ownedEventSystem = null;
        }
    }
}
