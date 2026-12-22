using UnityEngine;

public class OrientateByCamera : MonoBehaviour
{
    private Transform cameraTransform;

    void Start()
    {
        cameraTransform = Camera.main.transform;
    }

    void Update()
    {
        transform.rotation = cameraTransform.rotation;
    }
}
