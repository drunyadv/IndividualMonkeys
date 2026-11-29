using UnityEngine;
using UnityEngine.Rendering;

namespace OopsAllMonkeys.Adaptive
{
    public sealed class LightingCircuit : MonoBehaviour
    {
        [SerializeField, Tooltip("Begin this compartment with an open lighting circuit.")] private bool startFaulted;
        [SerializeField, Tooltip("Compartment lamps. Their authored intensities are the healthy output.")] private Light[] lamps;
        [SerializeField, Tooltip("Lit diffuser meshes shown when the circuit is repaired.")] private GameObject litDiffusers;
        [SerializeField, Tooltip("Optional local exposure volume inside the compartment.")] private Volume cabinShadows;
        [SerializeField, Range(0,1), Tooltip("Fraction of the emergency exposure applied at the first fault stage.")] private float openShadow = .45f;
        [SerializeField, Range(0,1), Tooltip("Fraction of the emergency exposure applied on overheat.")] private float hotShadow = .75f;
        [SerializeField, Tooltip("Converter drawing from this circuit.")] private Searchlight searchlight;
        [SerializeField, Tooltip("Amber emergency lamp.")] private Light aisle;
        [SerializeField, Tooltip("Red overload lamp.")] private Light beacon;
        [SerializeField, Tooltip("Amber terminal indicator for an open circuit.")] private GameObject faultIndicator;
        [SerializeField, Tooltip("Green terminal indicator for a calibrated circuit.")] private GameObject readyIndicator;
        [SerializeField, Tooltip("Fault readout on the closed terminal.")] private TextMesh faultReadout;
        [SerializeField, Tooltip("Illuminated strips along the emergency aisle.")] private GameObject aisleStrips;
        [SerializeField, Tooltip("Lit lens of the overload beacon.")] private GameObject beaconLens;
        [SerializeField, Min(.1f), Tooltip("Time until the open circuit overheats.")] private float hotAfter = 6;
        [SerializeField, Min(.2f), Tooltip("Time until the open circuit cuts out.")] private float cutoffAfter = 14;
        [SerializeField, Range(0,1), Tooltip("Lamp output on an open circuit.")] private float openOutput = .16f;
        [SerializeField, Range(0,1), Tooltip("Lamp output during overheat.")] private float hotOutput = .05f;
        [SerializeField, Range(.01f,1), Tooltip("Converter load that trips a healthy circuit.")] private float enterWear = .625f;
        [SerializeField, Range(0,1), Tooltip("Lower threshold for releasing the beacon.")] private float exitWear = .375f;
        [SerializeField, Min(.1f), Tooltip("Seconds during which a pulse affects the reserve.")] private float demandWindow = 4;
        [SerializeField, Min(0), Tooltip("Minimum time in a reserve state before stepping down.")] private float minimumHold = 5;
        [SerializeField, Min(.02f), Tooltip("Seconds between active fault checks.")] private float sampleInterval = .15f;
        private readonly FaultRule fault = new FaultRule();
        private readonly ReserveRule reserve = new ReserveRule();
        private float[] nominal;
        private bool awaitingInspection;
        private double nextCheck, lastPulse = double.NegativeInfinity;
        public bool NeedsRepair => fault.Stage != FaultStage.Healthy;
        public event System.Action Tripped;
        public FaultStage Stage => fault.Stage;
        public ReserveMode Reserve => reserve.Mode;

        private void OnValidate()
        {
            cutoffAfter = Mathf.Max(hotAfter + .1f, cutoffAfter);
            exitWear = Mathf.Min(exitWear, enterWear);
            hotOutput = Mathf.Min(openOutput, hotOutput);
        }
        private void Awake()
        {
            if (lamps == null || lamps.Length == 0 || System.Array.Exists(lamps, lamp => !lamp))
            {
                Debug.LogError("Assign compartment lamps to the lighting circuit.", this);
                enabled = false;
                return;
            }
            nominal = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) nominal[i] = lamps[i].intensity;
            awaitingInspection = startFaulted;
            if (startFaulted) fault.Open(Time.timeAsDouble);
        }
        private void OnEnable()
        {
            if (searchlight) searchlight.Pulsed += OnPulse;
            Apply();
        }
        private void OnDisable()
        {
            if (searchlight) searchlight.Pulsed -= OnPulse;
        }
        private void OnPulse(float previous, float current)
        {
            if (!NeedsRepair && previous < enterWear && current >= enterWear)
            {
                fault.Open(Time.timeAsDouble);
                Tripped?.Invoke();
            }
            if (!NeedsRepair) return;
            Inspect();
            lastPulse = Time.timeAsDouble;
            Evaluate();
            Apply();
        }
        public void Repair()
        {
            if (!NeedsRepair) return;
            fault.Repair();
            awaitingInspection = false;
            lastPulse = double.NegativeInfinity;
            Evaluate();
            Apply();
        }
        private void Update()
        {
            if (!NeedsRepair || awaitingInspection || Time.timeAsDouble < nextCheck) return;
            nextCheck = Time.timeAsDouble + sampleInterval;
            var oldStage = Stage;
            var oldReserve = Reserve;
            Evaluate();
            if (oldStage != Stage || oldReserve != Reserve) Apply();
        }
        private void Evaluate()
        {
            double now = Time.timeAsDouble;
            fault.Evaluate(now, hotAfter, cutoffAfter);
            reserve.Evaluate(Stage, searchlight ? searchlight.Wear : 0, now-lastPulse < demandWindow, now, enterWear, exitWear, minimumHold);
        }
        public void Inspect()
        {
            if (!awaitingInspection) return;
            awaitingInspection = false;
            fault.Repair();
            fault.Open(Time.timeAsDouble);
        }
        private void Apply()
        {
            float scale = Stage switch {
                FaultStage.Open => openOutput, FaultStage.Overheated => hotOutput,
                FaultStage.Cutoff => 0, _ => 1 };
            for (int i = 0; i < nominal.Length; i++) lamps[i].intensity = nominal[i] * scale;
            if (cabinShadows)
                cabinShadows.weight = Stage switch {
                    FaultStage.Open => openShadow, FaultStage.Overheated => hotShadow,
                    FaultStage.Cutoff => 1, _ => 0 };
            if (litDiffusers) litDiffusers.SetActive(!NeedsRepair);
            if (readyIndicator) readyIndicator.SetActive(!NeedsRepair);
            if (faultIndicator) faultIndicator.SetActive(NeedsRepair);
            if (aisle) aisle.enabled = Reserve == ReserveMode.AisleLight;
            if (beacon) beacon.enabled = Reserve == ReserveMode.DistressBeacon;
            if (aisleStrips) aisleStrips.SetActive(Reserve == ReserveMode.AisleLight);
            if (beaconLens) beaconLens.SetActive(Reserve == ReserveMode.DistressBeacon);
            if (faultReadout) faultReadout.text = Reserve == ReserveMode.DistressBeacon ? "ПЕРЕГРУЗ" : Stage switch {
                FaultStage.Overheated => "НАГРЕВ", FaultStage.Cutoff => "ОТКЛ.", _ => "СБОЙ" };
        }
#if UNITY_EDITOR
        [SerializeField, Tooltip("Show circuit state and cause in the Scene view.")] private bool diagnostics;
        private void OnDrawGizmosSelected()
        {
            if (diagnostics && Application.isPlaying)
                UnityEditor.Handles.Label(transform.position, $"{Stage}  {fault.Age(Time.timeAsDouble):F1}s  {Reserve}  load {searchlight?.Wear:P0}");
        }
#endif
    }
}
