using UnityEngine;

/// <summary>Moves the experimental camera aside while carrying, keeping the grip in view.</summary>
[RequireComponent(typeof(Camera))]
public sealed class PickupCameraFraming : MonoBehaviour
{
    [SerializeField] private PickupController pickup;
    [SerializeField] private Transform holdArea;
    [SerializeField] private Vector3 carryOffset = new Vector3(2.5f, 0.45f, -1.2f);
    [SerializeField] private float transitionSpeed = 6f;

    private Vector3 idlePosition;
    private Quaternion idleRotation;
    private float blend;

    private void Awake()
    {
        idlePosition = transform.localPosition;
        idleRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        float target = pickup.HeldRigidbody != null ? 1f : 0f;
        blend = Mathf.MoveTowards(blend, target, transitionSpeed * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(idlePosition, carryOffset, blend);
        Vector3 look = holdArea.position - transform.position;
        Quaternion carryRotation = look.sqrMagnitude > 0.0001f
            ? Quaternion.Inverse(transform.parent.rotation) * Quaternion.LookRotation(look, Vector3.up)
            : idleRotation;
        transform.localRotation = Quaternion.Slerp(idleRotation, carryRotation, blend);
    }
}