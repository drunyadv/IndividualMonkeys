using UnityEngine;

/// <summary>Connects existing movement and pickup systems to the humanoid visual.</summary>
[RequireComponent(typeof(Animator))]
public sealed class MonkeyPresentation : MonoBehaviour
{
    [SerializeField] private Rigidbody playerBody;
    [SerializeField] private Transform orientation;
    [SerializeField] private PickupController pickup;
    [SerializeField] private float speedForRun = 7f;
    [SerializeField] private float gripBlendSpeed = 5f;
    [Tooltip("Distance from a contact surface to the centre of the mitten.")]
    [SerializeField] private float palmClearance = 0.025f;
    private Animator animator;
    private float gripWeight;
    private Rigidbody cachedHeld;
    private Collider[] heldColliders;
    private Collider[] playerColliders;
    private bool[,] priorCollisionIgnores;
    private PickupGrip authoredGrip;
    private Vector3 leftTarget, rightTarget;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        playerColliders = playerBody.GetComponentsInChildren<Collider>();
    }

    private void OnDisable() { RestoreCollisions(); }

    private void RestoreCollisions()
    {
        if (heldColliders == null || priorCollisionIgnores == null) return;
        for (int i = 0; i < playerColliders.Length; i++)
            for (int j = 0; j < heldColliders.Length; j++)
                if (playerColliders[i] != null && heldColliders[j] != null)
                    Physics.IgnoreCollision(playerColliders[i], heldColliders[j], priorCollisionIgnores[i, j]);
        priorCollisionIgnores = null;
    }

    private void Update()
    {
        Vector3 velocity = playerBody.linearVelocity;
        velocity.y = 0f;
        animator.SetFloat("Speed", Mathf.Clamp01(velocity.magnitude / speedForRun), 0.12f, Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, orientation.eulerAngles.y, 0f);

        Rigidbody held = pickup.HeldRigidbody;
        if (held != cachedHeld)
        {
            RestoreCollisions();
            cachedHeld = held;
            heldColliders = held != null ? held.GetComponentsInChildren<Collider>() : null;
            authoredGrip = held != null ? held.GetComponentInChildren<PickupGrip>() : null;
            if (heldColliders != null)
            {
                priorCollisionIgnores = new bool[playerColliders.Length, heldColliders.Length];
                for (int i = 0; i < playerColliders.Length; i++)
                    for (int j = 0; j < heldColliders.Length; j++)
                        if (playerColliders[i] != null && heldColliders[j] != null)
                        {
                            priorCollisionIgnores[i, j] = Physics.GetIgnoreCollision(playerColliders[i], heldColliders[j]);
                            Physics.IgnoreCollision(playerColliders[i], heldColliders[j], true);
                        }
            }
        }
        gripWeight = Mathf.MoveTowards(gripWeight, held != null ? 1f : 0f, gripBlendSpeed * Time.deltaTime);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (cachedHeld != null && heldColliders != null)
        {
            Bounds bounds = new Bounds(cachedHeld.worldCenterOfMass, Vector3.zero);
            bool hasCollider = false;
            foreach (Collider c in heldColliders)
            {
                if (!c.enabled || c.isTrigger) continue;
                if (!hasCollider) { bounds = c.bounds; hasCollider = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (hasCollider)
            {
                leftTarget = Contact(bounds, -1f, authoredGrip != null ? authoredGrip.leftContact : null);
                rightTarget = Contact(bounds, 1f, authoredGrip != null ? authoredGrip.rightContact : null);
            }
        }

        SetHand(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, leftTarget, -1f);
        SetHand(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, rightTarget, 1f);
    }

    private Vector3 Contact(Bounds bounds, float side, Transform marker)
    {
        if (marker != null && Vector3.Dot(marker.forward, orientation.forward) < -0.5f)
        {
            Transform upper = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 authored = marker.position + marker.forward * palmClearance;
            if (upper != null && lower != null && hand != null)
            {
                float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                if (Vector3.Distance(upper.position, authored) <= reach * 0.98f) return authored;
            }
        }

        Vector3 right = orientation.right;
        Vector3 forward = orientation.forward;
        float width = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z)));
        float spread = Mathf.Min(width * 0.65f, 0.24f);
        Vector3 target = bounds.center + right * side * spread;
        float distance = bounds.extents.magnitude + 1f;
        Ray ray = new Ray(target - forward * distance, forward);
        float nearest = float.PositiveInfinity;
        Vector3 point = target;
        foreach (Collider c in heldColliders)
        {
            if (!c.enabled || c.isTrigger) continue;
            if (c.Raycast(ray, out RaycastHit hit, distance * 2f) && hit.distance < nearest)
            {
                nearest = hit.distance;
                point = hit.point + hit.normal * palmClearance;
            }
        }
        if (float.IsPositiveInfinity(nearest))
        {
            foreach (Collider c in heldColliders)
            {
                if (!c.enabled || c.isTrigger) continue;
                Vector3 candidate = c.ClosestPoint(ray.origin);
                float d = (candidate - ray.origin).sqrMagnitude;
                if (d < nearest)
                {
                    nearest = d;
                    Vector3 normal = (ray.origin - candidate).normalized;
                    point = candidate + normal * palmClearance;
                }
            }
        }
        return point;
    }

    private void SetHand(AvatarIKGoal hand, AvatarIKHint elbow, Vector3 point, float side)
    {
        animator.SetIKPositionWeight(hand, gripWeight);
        animator.SetIKHintPositionWeight(elbow, gripWeight * 0.7f);
        if (gripWeight <= 0f) return;
        animator.SetIKPosition(hand, point);
        Transform upper = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        if (upper != null)
            animator.SetIKHintPosition(elbow, upper.position + orientation.right * side * 0.3f - orientation.up * 0.3f - orientation.forward * 0.12f);
    }
}
