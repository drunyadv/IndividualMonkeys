using UnityEngine;


namespace OopsAllMonkeys.Adaptive
{
    public sealed class CargoHandlingLink : MonoBehaviour
    {
        [SerializeField, Tooltip("Local carry controller to observe.")] private PickupController pickup;
        [SerializeField, Tooltip("Close a damaged lid while carrying this crate.")] private KeyCode repairKey = KeyCode.R;
        private FragileCargo heldCargo;
        private FragileCargo aimedCargo;

        private void Update()
        {
            if (heldCargo && pickup.HeldRigidbody && !pickup.InputLocked && Input.GetKeyDown(repairKey))
                heldCargo.Repair();
        }

        private void OnEnable()
        {
            if (pickup)
            {
                pickup.PickedUp += OnPickedUp;
                pickup.Released += OnReleased;
                pickup.AimChanged += OnAimChanged;
                if (pickup.HeldRigidbody) OnPickedUp(pickup.HeldRigidbody);
            }
            else { Debug.LogError("Assign the carry controller.", this); enabled = false; }
        }
        private void OnDisable()
        {
            if (pickup)
            {
                pickup.PickedUp -= OnPickedUp;
                pickup.Released -= OnReleased;
                pickup.AimChanged -= OnAimChanged;
            }
            if (heldCargo) heldCargo.SetCarried(false);
            heldCargo = null;
            OnAimChanged(null);
        }
        private void OnAimChanged(Rigidbody body)
        {
            if (aimedCargo) aimedCargo.SetAimed(false);
            aimedCargo = body ? body.GetComponent<FragileCargo>() : null;
            if (aimedCargo) aimedCargo.SetAimed(true);
        }
        private void OnPickedUp(Rigidbody body)
        {
            heldCargo = body.GetComponent<FragileCargo>();
            if (heldCargo) heldCargo.SetCarried(true);
        }
        private void OnReleased(Rigidbody body)
        {
            if (heldCargo) heldCargo.SetCarried(false);
            heldCargo = null;
        }
    }
}
