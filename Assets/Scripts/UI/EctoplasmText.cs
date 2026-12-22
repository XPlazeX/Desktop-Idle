using TMPro;
using UnityEngine;

/// <summary>Attach to each currency TMP object; pointer events can call ShowRaw/HideRaw.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(TMP_Text))]
public class EctoplasmText : MonoBehaviour
{
    [SerializeField] private Color goodColor = new Color(0.3f, 1f, 0.5f);
    [SerializeField] private Color spendColor = new Color(1f, 0.8f, 0.25f);
    [SerializeField] private Color notEnoughColor = new Color(1f, 0.25f, 0.25f);
    [SerializeField, Min(0f)] private float returnDuration = 0.5f;

    private TMP_Text _label;
    private Color _baseColor;
    private Color _flashColor;
    private double _value;
    private float _elapsed;
    private bool _showRaw;
    private bool _animating;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (_label != null) return;
        _label = GetComponent<TMP_Text>();
        _baseColor = _label.color;
    }

    public void SetValue(double value)
    {
        _value = value;
        Refresh();
    }

    public void ShowRaw()
    {
        _showRaw = true;
        Refresh();
    }

    public void HideRaw()
    {
        _showRaw = false;
        Refresh();
    }

    private void Refresh()
    {
        Initialize();
        string formatted = _showRaw ? EctoplasmNumberFormatter.Raw(_value) : EctoplasmNumberFormatter.Compact(_value);
        if (_label.text != formatted) _label.text = formatted;
    }

    public void GoodAnimation() => Flash(goodColor);
    public void SpendAnimation() => Flash(spendColor);
    // Keep the spelling requested for UnityEvent bindings as well.
    public void SpendAnimaton() => SpendAnimation();
    public void NotEnoughAnimation() => Flash(notEnoughColor);

    private void Flash(Color color)
    {
        Initialize();
        _flashColor = color;
        _elapsed = 0f;
        _animating = true;
        _label.color = color;
    }

    private void Update()
    {
        if (!_animating) return;
        _elapsed += Time.unscaledDeltaTime;
        float t = returnDuration > 0f ? Mathf.Clamp01(_elapsed / returnDuration) : 1f;
        _label.color = Color.Lerp(_flashColor, _baseColor, t);
        if (t >= 1f) _animating = false;
    }

    private void OnDisable()
    {
        _animating = false;
        _showRaw = false;
        if (_label == null) return;
        _label.color = _baseColor;
        Refresh();
    }
}
