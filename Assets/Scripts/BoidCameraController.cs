using UnityEngine;

[ExecuteAlways]
public class BoidCameraController : MonoBehaviour
{
    [Header("Camera Settings")]
    public Camera cam;
    public BoidSimulator simulator;

    [Header("Zoom")]
    public float zoomSensitivity = 5f;  // mouse vertical drag speed
    public float zoomSmooth = 0.1f;

    [Header("Rotation")]
    public float rotationSensitivity = 5f;
    public float rotationSmooth = 0.1f;

    private float distance;
    private float targetDistance;
    private Vector2 currentRotation;
    private Vector2 targetRotation;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (simulator == null) return;

        // Initial rotation (pitch, yaw)
        currentRotation = targetRotation = new Vector2(30f, 45f);

        // Initial distance: just a fraction of world size
        targetDistance = distance = simulator.worldSize.magnitude * 0.5f;
        UpdateCamera(true);
    }

    void Update()
    {
        if (cam == null || simulator == null) return;

        HandleMouseInput();
        SmoothUpdate();
    }

    private void HandleMouseInput()
    {
        // Vertical drag moves camera forward/backward
        float scroll = -Input.GetAxis("Mouse Y") * zoomSensitivity;
        targetDistance += scroll;

        // Right mouse drag rotates
        if (Input.GetMouseButton(1))
        {
            targetRotation.x += -Input.GetAxis("Mouse Y") * rotationSensitivity;
            targetRotation.y += Input.GetAxis("Mouse X") * rotationSensitivity;
            targetRotation.x = Mathf.Clamp(targetRotation.x, -89f, 89f);
        }
    }

    private void SmoothUpdate()
    {
        distance = Mathf.Lerp(distance, targetDistance, zoomSmooth);
        currentRotation = Vector2.Lerp(currentRotation, targetRotation, rotationSmooth);
        UpdateCamera();
    }

    private void UpdateCamera(bool instant = false)
    {
        float radPitch = Mathf.Deg2Rad * currentRotation.x;
        float radYaw = Mathf.Deg2Rad * currentRotation.y;

        Vector3 dir = new Vector3(
            Mathf.Cos(radPitch) * Mathf.Sin(radYaw),
            Mathf.Sin(radPitch),
            Mathf.Cos(radPitch) * Mathf.Cos(radYaw)
        );

        Vector3 pos = dir * distance;
        if (instant)
            cam.transform.position = pos;
        else
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, 0.5f);

        cam.transform.LookAt(Vector3.zero);
    }
}
