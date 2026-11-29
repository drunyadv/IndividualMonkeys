using UnityEngine;

public class PlayerCamera : MonoBehaviour
{
    [Header("Mouse Sensitivity")]
    [SerializeField] private float sensX = 0.1f;
    [SerializeField] private float sensY = 0.1f;

    [Header("Pitch limits")]
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    [SerializeField] private Transform orientation;

    private float pitch;
    private float yaw;

    private void Start()
    {
        yaw = transform.eulerAngles.y;
        pitch = Mathf.Clamp(Mathf.DeltaAngle(0, transform.eulerAngles.x), minPitch, maxPitch);
        SetCursorLocked(true);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (isActiveAndEnabled && hasFocus && !PauseMenu.isPaused) SetCursorLocked(true);
    }

    private void Update()
    {
        if (PauseMenu.isPaused) return;

        if (PickupController.IsRotatingHeldObject) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        // Без Time.deltaTime: дельта мыши уже не зависит от FPS
        yaw   += Input.GetAxisRaw("Mouse X") * sensX;
        pitch  = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensY, minPitch, maxPitch);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        if (orientation != null)
            orientation.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
