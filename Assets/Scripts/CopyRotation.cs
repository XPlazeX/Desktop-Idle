using UnityEngine;

public class CopyRotation : MonoBehaviour
{
    [SerializeField] private Transform rotationSample;

    void LateUpdate()
    {
        transform.rotation = rotationSample.rotation;
    }
}
