using System;
using UnityEngine;

namespace OopsAllMonkeys.Adaptive
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FragileCargo : MonoBehaviour
    {
        [SerializeField, Tooltip("Body whose direct push counts as handling.")] private Rigidbody operatorBody;
        [SerializeField, Tooltip("Loose lid showing physical damage.")] private Transform lid;
        [SerializeField, Tooltip("Repair key on the latch, visible while carrying damaged cargo.")] private GameObject repairMark;
        [SerializeField, Tooltip("Pickup prompt printed on the lid when targeted.")] private GameObject pickupMark;
        [SerializeField, Tooltip("Release and throw controls while carrying intact cargo.")] private GameObject carryMark;
        [SerializeField, Min(0), Tooltip("Impulse tolerated without damage, N·s.")] private float safeImpulse = 2f;
        [SerializeField, Min(.001f), Tooltip("Fraction damaged per excess N·s.")] private float damagePerImpulse = .07f;
        [SerializeField, Min(0), Tooltip("Ignore secondary contact reports for this many seconds.")] private float contactCooldown = .18f;
        [SerializeField, Range(0,90), Tooltip("Lid tilt at maximum damage.")] private float looseAngle = 45;
        private readonly ImpactRule rule = new ImpactRule();
        private Quaternion closed;
        private Rigidbody body;
        private bool handled, carried, aimed;
        public float Damage => rule.Damage;
        public float LastImpulse { get; private set; }
        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (lid) closed = lid.localRotation;
            Refresh();
        }
        public void SetCarried(bool value)
        {
            carried = value;
            handled = true;
            Refresh();
        }
        public void SetAimed(bool value)
        {
            aimed = value;
            Refresh();
        }
        private void FixedUpdate() { if (!carried && handled && body.IsSleeping()) handled = false; }
        private void OnCollisionEnter(Collision hit)
        {
            if (!isActiveAndEnabled) return;
            if (operatorBody && hit.rigidbody == operatorBody) handled = true;
            if (!handled) return;
            float impulse = hit.impulse.magnitude;
            if (!rule.Strike(impulse, safeImpulse, damagePerImpulse, Time.timeAsDouble, contactCooldown)) return;
            LastImpulse = impulse;
            Refresh();
        }
        public void Repair()
        {
            rule.Repair();
            LastImpulse = 0;
            handled = carried;
            Refresh();
        }
        private void Refresh()
        {
            if (lid) lid.localRotation = closed * Quaternion.Euler(-looseAngle * Damage, 0, 0);
            if (repairMark) repairMark.SetActive(carried && Damage > 0);
            if (pickupMark) pickupMark.SetActive(aimed && !carried);
            if (carryMark) carryMark.SetActive(carried && Damage <= 0);
        }
#if UNITY_EDITOR
        [SerializeField, Tooltip("Show the last damaging impulse on the cargo in Scene view.")] private bool diagnostics;
        private void OnDrawGizmosSelected()
        {
            if (diagnostics) UnityEditor.Handles.Label(transform.position, $"Импульс {LastImpulse:F1} Н·с · урон {Damage:P0}");
        }
#endif
    }

    public sealed class ImpactRule
    {
        private double nextImpact;
        public float Damage { get; private set; }
        public bool Strike(float impulse, float safeImpulse, float scale, double now, float cooldown)
        {
            if (now < nextImpact || impulse <= safeImpulse || Damage >= 1f) return false;
            nextImpact = now + cooldown;
            Damage = Math.Min(1f, Damage + (impulse - safeImpulse) * scale);
            return true;
        }
        public void Repair() { Damage = 0; nextImpact = 0; }
    }
}
