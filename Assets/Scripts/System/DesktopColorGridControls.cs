using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DesktopWindowPrototype
{
    /// <summary>Temporary, fixed-screen-pixel controls for desktop color sampling.</summary>
    [DisallowMultipleComponent]
    public sealed class DesktopColorGridControls : MonoBehaviour
    {
        public DesktopColorGrid colorGrid;
        [Tooltip("Use the transparent window's premultiplied UI material.")]
        public Material uiMaterial;

        private static readonly int[] GridSizes = { 4, 8, 16 };
        private GameObject ownedCanvas;
        private GameObject ownedEventSystem;
        private readonly Button[] buttons = new Button[4];
        private readonly Text[] labels = new Text[4];
        private Slider saturationSlider;
        private Slider lightSizeSlider;
        private Text saturationValue;
        private Text lightSizeValue;
        private Text status;
        private float nextRefresh;

        private void OnEnable()
        {
            if (colorGrid == null)
                colorGrid = FindAnyObjectByType<DesktopColorGrid>();
            CreateControls();
            RefreshControls();
            nextRefresh = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            RefreshControls();
        }

        private void CreateControls()
        {
            ownedCanvas = new GameObject("Desktop Color Grid Controls", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownedCanvas.transform.SetParent(transform, false);
            var canvas = ownedCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = ownedCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var panel = new GameObject("Desktop Color Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(ownedCanvas.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 8f);
            panelRect.sizeDelta = new Vector2(340f, 100f);
            ConfigureGraphic(panel.GetComponent<Image>(), new Color(0.06f, 0.09f, 0.12f, 0.9f));

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < buttons.Length; i++)
            {
                int buttonIndex = i;
                var buttonObject = new GameObject(i < GridSizes.Length ? "Grid " + GridSizes[i] : "Toggle Squares",
                    typeof(RectTransform), typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(panel.transform, false);
                var rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2((i - (buttons.Length - 1) * 0.5f) * 78f, -6f);
                rect.sizeDelta = new Vector2(72f, 26f);
                var image = buttonObject.GetComponent<Image>();
                ConfigureGraphic(image, new Color(0.22f, 0.3f, 0.38f, 1f));
                buttons[i] = buttonObject.GetComponent<Button>();
                buttons[i].targetGraphic = image;
                buttons[i].onClick.AddListener(() => SelectControl(buttonIndex));
                labels[i] = CreateLabel(buttonObject.transform, string.Empty, font, 14);
            }

            saturationSlider = CreateSliderRow(panel.transform, "Saturation", -35f, 1f, font, out saturationValue);
            saturationSlider.onValueChanged.AddListener(SetSaturation);
            lightSizeSlider = CreateSliderRow(panel.transform, "Light size", -57f, 3f, font, out lightSizeValue);
            lightSizeSlider.onValueChanged.AddListener(SetLightSize);

            status = CreateLabel(panel.transform, string.Empty, font, 10);
            var statusRect = status.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 0f);
            statusRect.anchorMax = new Vector2(1f, 0f);
            statusRect.pivot = new Vector2(0.5f, 0f);
            statusRect.offsetMin = new Vector2(6f, 3f);
            statusRect.offsetMax = new Vector2(-6f, 21f);

            if (FindAnyObjectByType<EventSystem>() != null) return;
            ownedEventSystem = new GameObject("Desktop Color Grid EventSystem", typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            ownedEventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private Slider CreateSliderRow(Transform parent, string title, float top, float maximum,
            Font font, out Text valueLabel)
        {
            var row = new GameObject(title + " Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = Vector2.one;
            rowRect.offsetMin = new Vector2(0f, top - 20f);
            rowRect.offsetMax = new Vector2(0f, top);

            Text titleLabel = CreateLabel(row.transform, title, font, 11);
            titleLabel.alignment = TextAnchor.MiddleLeft;
            titleLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
            titleLabel.rectTransform.offsetMin = new Vector2(10f, 0f);
            titleLabel.rectTransform.offsetMax = new Vector2(105f, 0f);

            valueLabel = CreateLabel(row.transform, string.Empty, font, 12);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.rectTransform.anchorMin = new Vector2(1f, 0f);
            valueLabel.rectTransform.offsetMin = new Vector2(-57f, 0f);
            valueLabel.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var sliderObject = new GameObject(title + " Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
            sliderObject.transform.SetParent(row.transform, false);
            var sliderRect = sliderObject.GetComponent<RectTransform>();
            sliderRect.anchorMin = Vector2.zero;
            sliderRect.anchorMax = Vector2.one;
            sliderRect.offsetMin = new Vector2(112f, 0f);
            sliderRect.offsetMax = new Vector2(-62f, 0f);
            // Keep the whole 20px row clickable, including above/below the thin track.
            ConfigureGraphic(sliderObject.GetComponent<Image>(), new Color(0.12f, 0.18f, 0.24f, 0.5f));

            var track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(sliderObject.transform, false);
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0.5f);
            trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.sizeDelta = new Vector2(0f, 6f);
            var trackImage = track.GetComponent<Image>();
            ConfigureGraphic(trackImage, new Color(0.2f, 0.28f, 0.35f, 1f));
            trackImage.raycastTarget = false;

            var handleArea = new GameObject("Handle Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObject.transform, false);
            var handleAreaRect = handleArea.GetComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(7f, 0f);
            handleAreaRect.offsetMax = new Vector2(-7f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = handleRect.anchorMax = new Vector2(0f, 0.5f);
            handleRect.sizeDelta = new Vector2(14f, 14f);
            var handleImage = handle.GetComponent<Image>();
            ConfigureGraphic(handleImage, new Color(0.65f, 0.85f, 1f, 1f));

            var slider = sliderObject.GetComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.handleRect = handleRect;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = maximum;
            slider.wholeNumbers = false;
            return slider;
        }

        private void SetSaturation(float value)
        {
            if (colorGrid == null) return;
            colorGrid.colorSaturation = Mathf.Round(value * 100f) / 100f;
            RefreshTuningControls();
        }

        private void SetLightSize(float value)
        {
            if (colorGrid == null) return;
            colorGrid.lightCellMultiplier = Mathf.Round(value * 100f) / 100f;
            RefreshTuningControls();
        }

        private void RefreshTuningControls()
        {
            bool available = colorGrid != null;
            saturationSlider.interactable = lightSizeSlider.interactable = available;
            if (!available)
            {
                saturationValue.text = lightSizeValue.text = "--";
                return;
            }
            // Reflect Inspector/code changes without firing slider callbacks.
            saturationSlider.SetValueWithoutNotify(colorGrid.colorSaturation);
            lightSizeSlider.maxValue = Mathf.Max(lightSizeSlider.maxValue, colorGrid.lightCellMultiplier);
            lightSizeSlider.SetValueWithoutNotify(colorGrid.lightCellMultiplier);
            saturationValue.text = colorGrid.colorSaturation.ToString("F2");
            lightSizeValue.text = colorGrid.lightCellMultiplier.ToString("F2") + "x";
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

        private void SelectControl(int index)
        {
            if (colorGrid == null) return;
            if (index < GridSizes.Length)
                colorGrid.SetGridSize(GridSizes[index]);
            else
                colorGrid.SetDebugVisible(!colorGrid.debugSquares);
            RefreshControls();
        }

        private void RefreshControls()
        {
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].interactable = colorGrid != null;

            for (int i = 0; i < GridSizes.Length; i++)
            {
                string label = GridSizes[i] + "x" + GridSizes[i];
                labels[i].text = colorGrid != null && colorGrid.gridSize == GridSizes[i]
                    ? "[" + label + "]" : label;
            }
            labels[3].text = colorGrid != null && colorGrid.debugSquares ? "Hide" : "Show";
            status.text = colorGrid != null ? colorGrid.Status : "Assign a Desktop Color Grid";
            RefreshTuningControls();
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
