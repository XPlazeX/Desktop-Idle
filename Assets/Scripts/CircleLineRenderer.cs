using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class CircleLineRenderer : MonoBehaviour
{
    [SerializeField] private int _dotCount = 20;
    [SerializeField] private float _startRadius = 5f;
    [SerializeField] private bool _autoStart = true;

    private LineRenderer _lr;
    
    public float radius {get; private set;}
    public Vector3 center => transform.position;

    private void Start() {
        if (_autoStart)
            SetRadius(_startRadius);
    }

    public void SetRadius(float r)
    {
        radius = r;
        UpdateRender();
    }

    [ContextMenu("Update Circle Line Renderer")]
    private void UpdateCircleLineRenderer()
    {
        if (_lr == null)
            _lr = GetComponent<LineRenderer>();

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(_lr, "Update Circle Line Renderer");
#endif

        radius = _startRadius;
        UpdateRender();

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(_lr);
#endif
    }

    private void UpdateRender()
    {
        if (_lr == null)
            _lr = GetComponent<LineRenderer>();

        int dotCount = Mathf.Max(3, _dotCount);
        Vector3[] positions = new Vector3[dotCount];
        float theta = 0f;

        for (int i = 0; i < dotCount; i++)
        {
            Vector3 position = new Vector3(Mathf.Sin(theta) * radius, Mathf.Cos(theta) * radius, 0f);
            positions[i] = _lr.useWorldSpace ? transform.TransformPoint(position) : position;

            theta += (2f * Mathf.PI) / dotCount;
        }

        _lr.positionCount = dotCount;
        _lr.loop = true;
        _lr.SetPositions(positions);
    }

    public void SetColor(Color c)
    {
        if (_lr == null)
            _lr = GetComponent<LineRenderer>();
            
        _lr.startColor = c;
        _lr.endColor = c;
    }
}
