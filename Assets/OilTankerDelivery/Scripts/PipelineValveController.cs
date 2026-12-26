using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Continuous 0%..100% manually controllable industrial gate valve between
    /// Oil Storage Tanks and Ship Connecting Pipes.
    /// Spins the spoked handwheel smoothly across multiple turns, shifts LED
    /// RED (closed) -> AMBER (throttled) -> GREEN (open), and drives live PSI / flow!
    /// </summary>
    public class PipelineValveController : MonoBehaviour
    {
        public string valveId = "V-101";
        public string lineLabel = "Crude Oil Line A";
        public int lineIndex = 0; // 0 = Crude A, 1 = Diesel B, 2 = Fuel C
        [Range(0f, 1f)] public float targetOpening = 1.0f;   // User-controlled manual setpoint 0..1
        [Range(0f, 1f)] public float currentOpening = 1.0f;  // Smoothly interpolated stem position
        public float baseOperatingPsi = 148f;
        public float wheelMaxTurnDegrees = 720f;
        public float stemTravelMeters = 0.14f;
        public float animSpeed = 2.8f;

        [Header("References (Auto-discovered)")]
        public Transform wheelPivot;
        public Renderer statusLedRenderer;
        public TransparentPipeController[] controlledPipes;

        public bool isOpen
        {
            get => targetOpening > 0.02f;
            set => SetOpening(value ? 1f : 0f);
        }

        public float openingPercent => Mathf.RoundToInt(currentOpening * 100f);

        public float LiveUpstreamPsi { get; private set; }
        public float LiveDownstreamPsi { get; private set; }
        public float LiveFlowRateBblHr { get; private set; }

        private Quaternion wheelBaseRot;
        private Vector3 wheelBasePos;
        private static readonly Color ClosedColor    = new Color(0.98f, 0.14f, 0.10f, 1f);
        private static readonly Color ThrottledColor = new Color(1.00f, 0.68f, 0.08f, 1f);
        private static readonly Color OpenColor      = new Color(0.14f, 0.96f, 0.36f, 1f);
        private static readonly int BaseColorId      = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId  = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock ledBlock;

        private void Awake()
        {
            ledBlock = new MaterialPropertyBlock();
            if (wheelPivot == null) wheelPivot = FindDeep(transform, "ValveWheel");
            if (wheelPivot != null)
            {
                wheelBaseRot = wheelPivot.localRotation;
                wheelBasePos = wheelPivot.localPosition;
            }
            if (statusLedRenderer == null)
            {
                var ledT = FindDeep(transform, "ValveStatusLED");
                if (ledT != null) statusLedRenderer = ledT.GetComponent<Renderer>();
            }
            currentOpening = targetOpening;
            ApplyPhysicsAndVisuals();
        }

        public void SetOpening(float normalized01)
        {
            targetOpening = Mathf.Clamp01(normalized01);
        }

        public void NudgeOpening(float delta)
        {
            SetOpening(targetOpening + delta);
        }

        public void ToggleValve()
        {
            SetOpening(targetOpening > 0.05f ? 0f : 1f);
        }

        public void SetOpen(bool open)
        {
            SetOpening(open ? 1f : 0f);
        }

        private void Update()
        {
            currentOpening = Mathf.MoveTowards(currentOpening, targetOpening, Time.deltaTime * animSpeed * 0.55f);
            ApplyPhysicsAndVisuals();
        }

        private void ApplyPhysicsAndVisuals()
        {
            // Pull Digital Twin fault states if present
            float blockage = 0f;
            bool leak = false;
            var dt = DigitalTwinMonitor.Instance;
            if (dt != null && lineIndex == 0)
            {
                blockage = dt.blockageActive ? 0.65f : 0f;
                leak = dt.leakActive;
            }

            // Realistic hydraulic response: throttling raises upstream PSI & drops flow
            float effectiveOpen = currentOpening * (1f - blockage);
            float deadHeadBoost = (1f - currentOpening) * 48f; // Closed/throttled valve builds back-pressure
            float blockageBoost = blockage * 56f * currentOpening;
            float leakDrop = leak ? 38f * Mathf.Max(0.2f, currentOpening) : 0f;

            LiveUpstreamPsi = Mathf.Max(0f, baseOperatingPsi + deadHeadBoost + blockageBoost - (leak ? 12f : 0f));
            LiveDownstreamPsi = Mathf.Max(0f, baseOperatingPsi * effectiveOpen - leakDrop);
            LiveFlowRateBblHr = Mathf.Max(0f, 3600f * effectiveOpen * (leak ? 0.72f : 1f));

            if (controlledPipes != null)
            {
                for (int i = 0; i < controlledPipes.Length; i++)
                {
                    var p = controlledPipes[i];
                    if (p != null) p.SetFlowFactor(effectiveOpen, leak);
                }
            }

            if (wheelPivot != null)
            {
                // Multi-turn handwheel spin + rising stem linear lift!
                wheelPivot.localRotation = wheelBaseRot * Quaternion.Euler(0f, 0f, (1f - currentOpening) * wheelMaxTurnDegrees);
                wheelPivot.localPosition = wheelBasePos + new Vector3(0f, 0f, currentOpening * stemTravelMeters);
            }

            if (statusLedRenderer != null)
            {
                if (ledBlock == null) ledBlock = new MaterialPropertyBlock();
                Color c;
                if (currentOpening < 0.05f) c = ClosedColor;
                else if (currentOpening < 0.85f) c = Color.Lerp(ClosedColor, ThrottledColor, (currentOpening - 0.05f) / 0.80f);
                else c = Color.Lerp(ThrottledColor, OpenColor, (currentOpening - 0.85f) / 0.15f);

                statusLedRenderer.GetPropertyBlock(ledBlock);
                ledBlock.SetColor(BaseColorId, c);
                ledBlock.SetColor(EmissionColorId, c * 3.4f);
                statusLedRenderer.SetPropertyBlock(ledBlock);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
