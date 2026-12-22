using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TypingAnimatedText : MonoBehaviour, ILayoutElement
{
    public enum LayoutSizeMode
    {
        InstantLayoutSize = 0,
        DynamicLayoutVerticalSize = 1
    }

    [SerializeField] private TMP_Text label;
    [Tooltip("Applies to the next ShowText call. Dynamic mode lays out the printed text, including word wrapping and Auto Size.")]
    [SerializeField] private LayoutSizeMode layoutSizeMode = LayoutSizeMode.InstantLayoutSize;

    private Coroutine animationCoroutine;
    private Color32[][] originalVertexColors;
    private int characterCount;
    private int visibleCharacterCount;
    private LayoutSizeMode currentLayoutSizeMode;
    private string fullMessage = string.Empty;
    private int[] characterEndIndices;
    private float fullMessagePreferredWidth;
    private TMP_Text subscribedLabel;
    private bool isPreparingText;

    public bool IsComplete => animationCoroutine == null;
    public TMP_Text Label => label != null ? label : GetComponent<TMP_Text>();

    // Preserve the original horizontal layout requirement while TMP supplies
    // the preferred height of the printed prefix. Instant mode overrides nothing.
    float ILayoutElement.preferredWidth => currentLayoutSizeMode == LayoutSizeMode.DynamicLayoutVerticalSize
        && characterEndIndices != null && label != null && label.gameObject == gameObject
        ? fullMessagePreferredWidth : -1f;
    float ILayoutElement.minWidth => -1f;
    float ILayoutElement.minHeight => -1f;
    float ILayoutElement.preferredHeight => -1f;
    float ILayoutElement.flexibleWidth => -1f;
    float ILayoutElement.flexibleHeight => -1f;
    int ILayoutElement.layoutPriority => 1;

    public float maxWidth => LayoutUtility.DefaultMaxSize;

    public float maxHeight => LayoutUtility.DefaultMaxSize;


    void ILayoutElement.CalculateLayoutInputHorizontal() { }
    void ILayoutElement.CalculateLayoutInputVertical() { }

    private void OnEnable()
    {
        SubscribeToLabel();
    }

    void OnValidate()
    {
        TMP_Text t = GetComponent<TMP_Text>();
        if (t != null)
        {
            label = t;
        }       
    }

    public void ShowText(string message, float symbolsPerSecond)
    {
        StopAnimation();
        SubscribeToLabel();
        currentLayoutSizeMode = layoutSizeMode;
        fullMessage = message ?? string.Empty;
        visibleCharacterCount = 0;
        originalVertexColors = null;
        characterEndIndices = null;
        isPreparingText = true;

        // Hide the old and the new text before TMP gets a chance to render it.
        label.maxVisibleCharacters = 0;
        label.text = fullMessage;

        if (currentLayoutSizeMode == LayoutSizeMode.DynamicLayoutVerticalSize)
        {
            // Parse the full message once to obtain TMP character boundaries.
            // Overflow must not truncate this map to the current container size.
            TextOverflowModes overflowMode = label.overflowMode;
            try
            {
                label.overflowMode = TextOverflowModes.Overflow;
                label.ForceMeshUpdate();
                characterCount = label.textInfo.characterCount;
                characterEndIndices = new int[characterCount];
                for (int i = 0; i < characterCount; i++)
                {
                    TMP_CharacterInfo characterInfo = label.textInfo.characterInfo[i];
                    characterEndIndices[i] = Mathf.Clamp(characterInfo.index + characterInfo.stringLength, 0, fullMessage.Length);
                }
                fullMessagePreferredWidth = label.preferredWidth;
            }
            finally
            {
                label.overflowMode = overflowMode;
                isPreparingText = false;
            }

            label.maxVisibleCharacters = int.MaxValue;
        }
        else
        {
            label.ForceMeshUpdate();

            characterCount = label.textInfo.characterCount;

            // Generate the complete geometry so alignment is calculated from the
            // whole string, then hide its vertices before the end of this frame.
            label.maxVisibleCharacters = int.MaxValue;
            label.ForceMeshUpdate();
            CacheVertexColors();
            isPreparingText = false;
        }

        SetVisibleCharacterCount(0);

        if (symbolsPerSecond <= 0f || characterCount == 0)
        {
            SetVisibleCharacterCount(characterCount);
            return;
        }

        animationCoroutine = StartCoroutine(ShowTextRoutine(characterCount, symbolsPerSecond));
    }

    private void OnDisable()
    {
        StopAnimation();
        ClearImmediately();
        UnsubscribeFromLabel();
    }

    public void Clear(float symbolsPerSecond)
    {
        StopAnimation();

        if (symbolsPerSecond <= 0f || visibleCharacterCount == 0)
        {
            ClearImmediately();
            return;
        }

        animationCoroutine = StartCoroutine(ClearRoutine(visibleCharacterCount, symbolsPerSecond));
    }

    public void Complete()
    {
        StopAnimation();
        SetVisibleCharacterCount(characterCount);
    }

    public void ClearImmediately()
    {
        StopAnimation();
        if (label != null)
        {
            label.text = string.Empty;
            label.maxVisibleCharacters = int.MaxValue;
        }
        characterCount = 0;
        visibleCharacterCount = 0;
        originalVertexColors = null;
        fullMessage = string.Empty;
        characterEndIndices = null;
    }

    private IEnumerator ShowTextRoutine(int characterCount, float symbolsPerSecond)
    {
        float visibleCharacters = 0f;

        while (visibleCharacterCount < characterCount)
        {
            visibleCharacters += symbolsPerSecond * Time.deltaTime;
            int count = Mathf.Min(Mathf.FloorToInt(visibleCharacters), characterCount);
            if (count != visibleCharacterCount)
                SetVisibleCharacterCount(count);
            yield return null;
        }

        animationCoroutine = null;
    }

    private IEnumerator ClearRoutine(int characterCount, float symbolsPerSecond)
    {
        float visibleCharacters = characterCount;

        while (visibleCharacterCount > 0)
        {
            visibleCharacters -= symbolsPerSecond * Time.deltaTime;
            int count = Mathf.Max(Mathf.CeilToInt(visibleCharacters), 0);
            if (count != visibleCharacterCount)
                SetVisibleCharacterCount(count);
            yield return null;
        }

        ClearImmediately();
        animationCoroutine = null;
    }

    private void CacheVertexColors()
    {
        TMP_MeshInfo[] meshInfo = label.textInfo.meshInfo;
        if (originalVertexColors == null || originalVertexColors.Length != meshInfo.Length)
            originalVertexColors = new Color32[meshInfo.Length][];

        for (int i = 0; i < meshInfo.Length; i++)
        {
            if (originalVertexColors[i] == null || originalVertexColors[i].Length != meshInfo[i].colors32.Length)
                originalVertexColors[i] = new Color32[meshInfo[i].colors32.Length];

            System.Array.Copy(meshInfo[i].colors32, originalVertexColors[i], meshInfo[i].colors32.Length);
        }
    }

    private void SetVisibleCharacterCount(int count)
    {
        visibleCharacterCount = count;

        if (currentLayoutSizeMode == LayoutSizeMode.DynamicLayoutVerticalSize)
        {
            // Native TMP layout now measures only the printed prefix. Using TMP's
            // source indices keeps rich-text tags, sprites and UTF-16 pairs intact.
            label.text = count == 0 ? string.Empty
                : count >= characterCount ? fullMessage
                : fullMessage.Substring(0, characterEndIndices[count - 1]);
            return;
        }

        ApplyVisibility(label.textInfo);
        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    private void ApplyVisibility(TMP_TextInfo textInfo)
    {
        if (originalVertexColors == null)
            return;

        for (int i = 0; i < Mathf.Min(characterCount, textInfo.characterCount); i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            if (!characterInfo.isVisible)
                continue;

            int materialIndex = characterInfo.materialReferenceIndex;
            int vertexIndex = characterInfo.vertexIndex;
            Color32[] colors = textInfo.meshInfo[materialIndex].colors32;
            Color32[] originals = originalVertexColors[materialIndex];

            for (int vertex = 0; vertex < 4; vertex++)
            {
                Color32 color = originals[vertexIndex + vertex];
                if (i >= visibleCharacterCount)
                    color.a = 0;

                colors[vertexIndex + vertex] = color;
            }
        }
    }

    private void SubscribeToLabel()
    {
        if (label == null)
            label = GetComponent<TMP_Text>();

        if (subscribedLabel == label)
            return;

        UnsubscribeFromLabel();
        subscribedLabel = label;
        if (subscribedLabel != null)
            subscribedLabel.OnPreRenderText += OnTextMeshRebuilt;
    }

    private void UnsubscribeFromLabel()
    {
        if (subscribedLabel != null)
            subscribedLabel.OnPreRenderText -= OnTextMeshRebuilt;
        subscribedLabel = null;
    }

    private void OnTextMeshRebuilt(TMP_TextInfo textInfo)
    {
        if (isPreparingText || currentLayoutSizeMode != LayoutSizeMode.InstantLayoutSize || originalVertexColors == null)
            return;

        // TMP regenerates colors when layout or styling changes. Reapply the
        // reveal before it uploads the mesh so future characters cannot flash.
        CacheVertexColors();
        ApplyVisibility(textInfo);
    }

    private void StopAnimation()
    {
        if (animationCoroutine == null)
            return;

        StopCoroutine(animationCoroutine);
        animationCoroutine = null;
    }

}
