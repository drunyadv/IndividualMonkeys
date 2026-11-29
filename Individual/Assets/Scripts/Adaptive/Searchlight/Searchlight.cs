using System;
using UnityEngine;

namespace OopsAllMonkeys.Adaptive
{
    public sealed class Searchlight : MonoBehaviour
    {
        [SerializeField, Tooltip("Emitter on the portable searchlight stand.")] private Light beam;
        [SerializeField, Tooltip("Illuminated load segments, from lowest to highest.")] private GameObject[] loadSegments;
        [SerializeField, Tooltip("Spring-loaded flash switch on the back of the stand.")] private Transform trigger;
        [SerializeField, Min(0), Tooltip("Local travel of the pressed switch.")] private float triggerTravel = .065f;
        private Vector3 restingPosition;
        [SerializeField, Min(.05f), Tooltip("Pulse duration in seconds.")] private float duration = .65f;
        [SerializeField, Min(.01f), Tooltip("Load per pulse.")] private float cost = 1;
        [SerializeField, Min(.01f), Tooltip("Maximum accumulated load.")] private float capacity = 8;
        [SerializeField, Min(.1f), Tooltip("Rest after a pulse to cool the converter, in seconds.")] private float coolingTime = 8;
        [SerializeField, Min(0), Tooltip("Peak intensity of a fresh lamp.")] private float ratedIntensity = 32;
        [SerializeField, Range(0,1), Tooltip("Fraction of output at maximum load.")] private float minimumOutput = .25f;

        private readonly WearRule wear = new WearRule();
        private double cooledAt;
        public event Action<float,float> Pulsed;
        public float Wear => Time.timeAsDouble >= cooledAt ? 0f : wear.Load / capacity;

        private void Awake()
        {
            if (!beam) { Debug.LogError("Assign the searchlight emitter.", this); enabled = false; }
            ShowLoad(0);
            if (trigger) restingPosition = trigger.localPosition;
        }
        public void Pulse()
        {
            if (!isActiveAndEnabled) return;
            double now = Time.timeAsDouble;
            if (now >= cooledAt) wear.Service();
            float previous = Wear;
            if (!wear.TryPulse(now, duration, cost, capacity)) return;
            cooledAt = now + duration + coolingTime;
            beam.intensity = ratedIntensity * Mathf.Lerp(1, minimumOutput, Wear);
            beam.enabled = true;
            if (trigger) trigger.localPosition = restingPosition + Vector3.forward * triggerTravel;
            ShowLoad(Wear);
            Pulsed?.Invoke(previous, Wear);
        }
        private void Update()
        {
            if (beam.enabled && !wear.Lit(Time.timeAsDouble)) ReleaseTrigger();
            if (wear.Load > 0 && Time.timeAsDouble >= cooledAt)
            {
                wear.Service();
                ShowLoad(0);
            }
        }
        private void ShowLoad(float load)
        {
            if (loadSegments == null) return;
            int lit = Mathf.CeilToInt(load * loadSegments.Length);
            for (int i = 0; i < loadSegments.Length; i++)
                if (loadSegments[i]) loadSegments[i].SetActive(i < lit);
        }
        private void ReleaseTrigger()
        {
            if (beam) beam.enabled = false;
            if (trigger) trigger.localPosition = restingPosition;
        }
        private void OnDisable() => ReleaseTrigger();
#if UNITY_EDITOR
        [SerializeField, Tooltip("Show load, beam output and remaining cooling time in Scene view.")] private bool diagnostics;
        private void OnDrawGizmosSelected()
        {
            if (diagnostics && Application.isPlaying && beam)
                UnityEditor.Handles.Label(transform.position, $"Нагрузка {Wear:P0} · луч {beam.intensity:F0} · охлаждение {Math.Max(0, cooledAt - Time.timeAsDouble):F1} с");
        }
#endif
    }

    public sealed class WearRule
    {
        private double readyAt;
        public float Load { get; private set; }
        public bool TryPulse(double now, float duration, float cost, float capacity)
        {
            if (now < readyAt) return false;
            readyAt = now + duration;
            Load = Math.Min(capacity, Load + cost);
            return true;
        }
        public bool Lit(double now) => now < readyAt;
        public void Service() { Load = 0; readyAt = 0; }
    }
}
