using UnityEngine;
using OopsAllMonkeys.Multiplayer;
using OopsAllMonkeys.Adaptive;

[DisallowMultipleComponent]
public class PickupController : MonoBehaviour, OopsAllMonkeys.Adaptive.IPanelInputLock
{
    [Header("Pickup Settings")]
    [SerializeField] private Transform holdArea;
    [SerializeField] private float pickupRange = 5.0f;
    [SerializeField] private float maxPickupMass = 50.0f;
    [SerializeField] private LayerMask pickupMask = ~0;

    [Header("Hold Settings")]
    [Tooltip("Как резко объект тянется к holdArea")]
    [SerializeField] private float followSpeed = 15.0f;
    [SerializeField] private float maxHoldSpeed = 20.0f;
    [Tooltip("Если объект дальше этого расстояния от holdArea — он выпадает (застрял за стеной)")]
    [SerializeField] private float breakDistance = 2.5f;

    [Header("Throw Settings")]
    [SerializeField] private float throwForce = 15.0f;
    [SerializeField] private float throwUpForce = 2.0f;
    [Tooltip("Optional forward direction when the camera moves during a hold.")]
    [SerializeField] private Transform throwDirection;

    [Header("Input")]
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private KeyCode throwKey = KeyCode.Mouse0;
    [SerializeField] private KeyCode rotateKey = KeyCode.Mouse1;

    [Header("Rotate Settings")]
    [SerializeField] private float rotateSensitivity = 2.5f;

    public static bool IsRotatingHeldObject { get; private set; }

    private Rigidbody heldRb;
    public Rigidbody HeldRigidbody => heldRb;
    public event System.Action<Rigidbody> PickedUp;
    public event System.Action<Rigidbody> Released;
    public event System.Action<Rigidbody> AimChanged;
    public bool InputLocked { get; set; }
    private Quaternion pendingRotation = Quaternion.identity;

    // Исходные настройки Rigidbody, чтобы вернуть их при отпускании
    private bool origUseGravity;
    private float origDamping;
    private float origAngularDamping;
    private RigidbodyInterpolation origInterpolation;
    private CollisionDetectionMode origCollisionMode;

    [SerializeField, Tooltip("Allow this operator to use targeted ship controls with the pickup key.")]
    private bool useShipControls;
    private Collider aimedCollider;
    private ServicePanel aimedPanel;

    private void UpdatePanelFocus()
    {
        Collider collider = null;
        if (useShipControls && !IsHolding && !InputLocked && !PauseMenu.isPaused &&
            Physics.Raycast(transform.position, transform.forward, out var hit, pickupRange, pickupMask, QueryTriggerInteraction.Ignore))
            collider = hit.collider;
        if (collider == aimedCollider) return;
        ClearPanelFocus();
        aimedCollider = collider;
        if (collider) aimedPanel = collider.GetComponentInParent<ServicePanel>();
        if (aimedPanel) aimedPanel.Focus(true);
        if (collider && collider.attachedRigidbody) AimChanged?.Invoke(collider.attachedRigidbody);
    }

    private void ClearPanelFocus()
    {
        if (aimedPanel) aimedPanel.Focus(false);
        if (aimedCollider && aimedCollider.attachedRigidbody) AimChanged?.Invoke(null);
        aimedPanel = null;
        aimedCollider = null;
    }

    private bool IsHolding => heldRb != null; // учитывает уничтоженный объект
    private NetworkPlayer networkPlayer;
    private NetworkPickup networkHeld;
    private Vector2 networkRotation;
    private float nextRotationSend;
    private float nextNetworkAction;

    private void Awake()
    {
        networkPlayer = GetComponentInParent<NetworkPlayer>();
        if (holdArea == null)
        {
            Debug.LogError($"{nameof(PickupController)}: holdArea не назначен!", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        ClearPanelFocus();
        if (networkHeld != null && networkPlayer != null && networkPlayer.IsLocal)
            networkHeld.RequestRelease(networkPlayer, false);
        if (IsHolding) Release();
        if (networkPlayer == null || networkPlayer.IsLocal) IsRotatingHeldObject = false;
    }

    private void Update()
    {
        if (networkPlayer != null) { UpdateNetworkPickup(); return; }
        if (useShipControls) UpdatePanelFocus();
        if (PauseMenu.isPaused)
        {
            if (IsHolding) Release();
            IsRotatingHeldObject = false;
            return;
        }
        // Объект могли уничтожить, пока мы его держали
        if (InputLocked)
        {
            IsRotatingHeldObject = false;
            return;
        }
        if (!IsHolding)
        {
            heldRb = null;
            IsRotatingHeldObject = false;
        }

        if (Input.GetKeyDown(pickupKey))
        {
            if (IsHolding) Release();
            else if (aimedPanel)
            {
                aimedPanel.Use();
                return;
            }
            else TryPickup();
        }

        if (!IsHolding) return;

        if (Input.GetKeyDown(throwKey))
        {
            Throw();
            return;
        }

        IsRotatingHeldObject = Input.GetKey(rotateKey);

        if (IsRotatingHeldObject)
            AccumulateRotation();
    }

    private void FixedUpdate()
    {
        if (networkPlayer != null) return;
        if (!IsHolding) return;

        // Объект застрял или слишком далеко — отпускаем
        Vector3 toTarget = holdArea.position - heldRb.position;
        if (toTarget.magnitude > breakDistance)
        {
            Release();
            return;
        }

        MoveHeldObject(toTarget);
        ApplyRotation();
    }

    private void UpdateNetworkPickup()
    {
        networkHeld = NetworkPickup.FindHeldBy(networkPlayer.photonView.ViewID);
        if (PauseMenu.isPaused)
        {
            IsRotatingHeldObject = false;
            networkRotation = Vector2.zero;
            if (networkHeld != null && Time.unscaledTime >= nextNetworkAction)
            {
                networkHeld.RequestRelease(networkPlayer, false);
                nextNetworkAction = Time.unscaledTime + 0.2f;
            }
            return;
        }
        if (Time.unscaledTime >= nextNetworkAction)
        {
            bool pickup = Input.GetKeyDown(pickupKey);
            bool throwing = networkHeld != null && Input.GetKeyDown(throwKey);
            if (pickup || throwing)
            {
                nextNetworkAction = Time.unscaledTime + 0.15f;
                if (networkHeld != null) networkHeld.RequestRelease(networkPlayer, throwing);
                else if (Physics.Raycast(transform.position, transform.forward, out var hit,
                             pickupRange, pickupMask, QueryTriggerInteraction.Ignore) && hit.rigidbody != null)
                    hit.rigidbody.GetComponent<NetworkPickup>()?.RequestPickup(networkPlayer);
            }
        }
        IsRotatingHeldObject = networkHeld != null && Input.GetKey(rotateKey);
        if (!IsRotatingHeldObject) { networkRotation = Vector2.zero; return; }
        networkRotation += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * rotateSensitivity;
        if (Time.unscaledTime < nextRotationSend) return;
        nextRotationSend = Time.unscaledTime + 0.05f;
        if (networkRotation.sqrMagnitude > 0.001f) networkHeld.RequestRotation(networkPlayer, networkRotation);
        networkRotation = Vector2.zero;
    }

    // ---------- Pickup ----------

    private void TryPickup()
    {
        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit,
                pickupRange, pickupMask, QueryTriggerInteraction.Ignore))
            return;

        // hit.rigidbody найдёт Rigidbody даже если попали в дочерний коллайдер
        Rigidbody rb = hit.rigidbody;

        if (rb == null || rb.isKinematic || rb.mass > maxPickupMass)
            return;

        PickUp(rb);
    }

    private void PickUp(Rigidbody rb)
    {
        heldRb = rb;
        PickedUp?.Invoke(rb);

        origUseGravity = rb.useGravity;
        origDamping = rb.linearDamping;
        origAngularDamping = rb.angularDamping;
        origInterpolation = rb.interpolation;
        origCollisionMode = rb.collisionDetectionMode;

        rb.useGravity = false;
        rb.linearDamping = 0f;           // скоростью управляем сами
        rb.angularDamping = 10f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        pendingRotation = Quaternion.identity;
    }

    // ---------- Hold ----------

    private void MoveHeldObject(Vector3 toTarget)
    {
        // Задаём скорость напрямую: не зависит от массы, нет раскачки и дрейфа
        Vector3 desiredVelocity = Vector3.ClampMagnitude(toTarget * followSpeed, maxHoldSpeed);
        heldRb.linearVelocity = desiredVelocity;
    }

    private void AccumulateRotation()
    {
        float mouseX = Input.GetAxisRaw("Mouse X") * rotateSensitivity;
        float mouseY = Input.GetAxisRaw("Mouse Y") * rotateSensitivity;

        Quaternion yaw = Quaternion.AngleAxis(mouseX, transform.up);
        Quaternion pitch = Quaternion.AngleAxis(-mouseY, transform.right);

        pendingRotation = yaw * pitch * pendingRotation;
    }

    private void ApplyRotation()
    {
        heldRb.angularVelocity = Vector3.zero; // гасим вращение от столкновений

        if (pendingRotation != Quaternion.identity)
        {
            heldRb.MoveRotation(pendingRotation * heldRb.rotation);
            pendingRotation = Quaternion.identity;
        }
    }

    // ---------- Release / Throw ----------

    private void Release()
    {
        if (!IsHolding) return;

        heldRb.useGravity = origUseGravity;
        heldRb.linearDamping = origDamping;
        heldRb.angularDamping = origAngularDamping;
        heldRb.interpolation = origInterpolation;
        heldRb.collisionDetectionMode = origCollisionMode;

        // Не даём объекту вылететь с накопленной скоростью удержания
        heldRb.linearVelocity = Vector3.ClampMagnitude(heldRb.linearVelocity, 3f);

        var released = heldRb;
        heldRb = null;
        Released?.Invoke(released);
        pendingRotation = Quaternion.identity;
        IsRotatingHeldObject = false;
    }

    private void Throw()
    {
        if (!IsHolding) return;

        Rigidbody rb = heldRb;
        Release();

        Vector3 forward = throwDirection != null ? throwDirection.forward : transform.forward;
        Vector3 velocity = forward * throwForce + Vector3.up * throwUpForce;
        rb.linearVelocity = Vector3.zero;
        // VelocityChange — одинаковая скорость броска независимо от массы.
        // Если нужна «тяжесть» — замените на ForceMode.Impulse.
        rb.AddForce(velocity, ForceMode.VelocityChange);
    }
}
