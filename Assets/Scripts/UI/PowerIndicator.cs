using UnityEngine;

public class PowerIndicator : MonoBehaviour
{
    [SerializeField] private BigEtherCollider colliderLogic;
    [SerializeField] private EtherPreaccelerator preaccelerator;

    [Header("Effective range: 0..1.5")]
    [SerializeField] private Transform effectiveRangeArrow;
    [SerializeField, Range(0f, 180f)] private float effectiveRangeMinAngle = 90f;
    [SerializeField, Range(0f, 180f)] private float effectiveRangeMaxAngle = 90f;
    [SerializeField] private SpriteRenderer effectiveRangeIndicator;

    [Header("Output effectiveness: 0.1..1")]
    [SerializeField] private Transform outputEffectivenessArrow;
    [SerializeField, Range(0f, 180f)] private float outputMinAngle = 90f;
    [SerializeField, Range(0f, 180f)] private float outputMaxAngle = 90f;
    [SerializeField] private SpriteRenderer outputEffectivenessIndicator;

    [Header("Preaccelerator progress: 0..1")]
    [SerializeField] private Transform preacceleratorArrow;
    [SerializeField, Range(0f, 180f)] private float preacceleratorMinAngle = 90f;
    [SerializeField, Range(0f, 180f)] private float preacceleratorMaxAngle = 90f;
    [SerializeField] private SpriteRenderer preacceleratorIndicator;

    [Header("Appearance")]
    [SerializeField] private Color goodColor = new Color(0.3f, 1f, 0.5f);
    [SerializeField] private Color warningColor = new Color(1f, 0.8f, 0.25f);
    [SerializeField] private Color badColor = new Color(1f, 0.25f, 0.25f);
    [SerializeField, Min(0f), Tooltip("Seconds to travel the entire arc. Zero applies values immediately.")]
    private float fullSweepERDuration = 1.66f;
    [SerializeField] private float fullSweepOEDuration = 0.88f;
    [SerializeField, Min(0f)] private float fullSweepPADuration = 0.88f;

    private BigEtherCollider _subscribedCollider;
    private float _effectivePosition;
    private float _outputPosition;
    private float _preacceleratorPosition;
    private bool _returningToMinimum;

    private void OnEnable()
    {
        Subscribe();
        _effectivePosition = 0f;
        _outputPosition = 0f;
        _preacceleratorPosition = 0f;
        _returningToMinimum = false;
        ApplyVisuals();
    }

    private void OnDisable() => Unsubscribe();

    private void Subscribe()
    {
        if (_subscribedCollider == colliderLogic) return;
        Unsubscribe();
        _subscribedCollider = colliderLogic;
        if (_subscribedCollider != null) _subscribedCollider.CollisionOccurred += OnCollision;
    }

    private void Unsubscribe()
    {
        if (_subscribedCollider != null) _subscribedCollider.CollisionOccurred -= OnCollision;
        _subscribedCollider = null;
    }

    private void OnCollision(CollisionResult result) => _returningToMinimum = true;

    private void LateUpdate()
    {
        Subscribe();
        bool working = colliderLogic != null && colliderLogic.CurrentPair != null &&
            (colliderLogic.State == BECState.Accelerating || colliderLogic.State == BECState.Colliding);
        float effectiveTarget = 0f;
        float outputTarget = 0f;
        if (working && !_returningToMinimum)
        {
            effectiveTarget = Mathf.Clamp01(colliderLogic.CurrentPower / colliderLogic.EffectiveRange / 1.5f);
            outputTarget = Mathf.InverseLerp(0.1f, 1f, colliderLogic.CalculateEfficiency());
        }

        float stepER = fullSweepERDuration > 0f ? Time.unscaledDeltaTime / fullSweepERDuration : 1f;
        float stepOE = fullSweepOEDuration > 0f ? Time.unscaledDeltaTime / fullSweepOEDuration : 1f;
        float preacceleratorTarget = preaccelerator != null ? preaccelerator.PreparationProgress : 0f;
        float stepPA = fullSweepPADuration > 0f ? Time.unscaledDeltaTime / fullSweepPADuration : 1f;
        _effectivePosition = Mathf.MoveTowards(_effectivePosition, effectiveTarget, stepER);
        _outputPosition = Mathf.MoveTowards(_outputPosition, outputTarget, stepOE);
        _preacceleratorPosition = Mathf.MoveTowards(_preacceleratorPosition, preacceleratorTarget, stepPA);
        ApplyVisuals();

        // Even an immediately buffered next pair must allow the collision reset to finish.
        if (_returningToMinimum && _effectivePosition == 0f && _outputPosition == 0f)
            _returningToMinimum = false;
    }

    private void ApplyVisuals()
    {
        RotateArrow(effectiveRangeArrow, effectiveRangeMinAngle, effectiveRangeMaxAngle, _effectivePosition);
        RotateArrow(outputEffectivenessArrow, outputMinAngle, outputMaxAngle, _outputPosition);
        RotateArrow(preacceleratorArrow, preacceleratorMinAngle, preacceleratorMaxAngle, _preacceleratorPosition);
        if (effectiveRangeIndicator != null)
            effectiveRangeIndicator.color = _effectivePosition >= 1f ? badColor :
                _effectivePosition <= (1f / 3f * 2f) ? goodColor : warningColor;
        if (outputEffectivenessIndicator != null)
            outputEffectivenessIndicator.color = _outputPosition <= 0f ? badColor :
                _outputPosition >= 1f ? goodColor : warningColor;
        if (preacceleratorIndicator != null)
            preacceleratorIndicator.color = _preacceleratorPosition <= 0f ? badColor :
                _preacceleratorPosition >= 1f ? goodColor : warningColor;
    }

    private static void RotateArrow(Transform arrow, float minAngle, float maxAngle, float position)
    {
        // An unrotated arrow points up; positive Z turns left, negative Z turns right.
        if (arrow != null) arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(minAngle, -maxAngle, position));
    }
}
