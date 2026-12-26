using System.Collections.Generic;
using UnityEngine;

namespace OilTankerDelivery
{
    public enum PipeFluidType
    {
        CrudeOil = 0,
        Petrol = 1,
        MarineFuel = 2
    }

    /// <summary>
    /// Converts connecting oil pipes (tank links, bund header, trestle, loading arms, ship manifold)
    /// into transparent glass cutaway pipes displaying realistic Crude Oil, Petrol, or Marine Fuel flow!
    /// Responds continuously to manual valve opening (0..1) and blockage/leak faults.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TransparentPipeController : MonoBehaviour
    {
        public static readonly List<TransparentPipeController> AllPipes = new List<TransparentPipeController>();

        public string pipeName = "Connecting Oil Pipe";
        public PipeFluidType fluidType = PipeFluidType.CrudeOil;
        public Material opaqueMaterial;
        public Material transparentFlowMaterial;
        public Color oilColor = new Color(0.96f, 0.52f, 0.08f, 1f);
        public float baseFlowSpeed = 2.6f;

        [Header("Live Hydraulic State")]
        public bool autoTransparentWhenRunning = true;
        public bool isTransparent = false;
        [Range(0f, 1f)] public float flowFactor = 1.0f;
        public bool hasActiveLeak = false;
        public bool isPumpTransferActive = true;

        public bool IsActivelyFlowing => isPumpTransferActive && flowFactor > 0.04f;

        private Renderer[] targetRenderers;
        private Material instancedGlassMat;
        private static readonly int FlowActiveId = Shader.PropertyToID("_FlowActive");
        private static readonly int FlowSpeedId  = Shader.PropertyToID("_FlowSpeed");
        private static readonly int OilColorId   = Shader.PropertyToID("_OilColor");
        private static readonly int FluidTypeId  = Shader.PropertyToID("_FluidType");

        private void OnEnable()
        {
            if (!AllPipes.Contains(this)) AllPipes.Add(this);
        }

        private void OnDisable()
        {
            AllPipes.Remove(this);
        }

        private void Awake()
        {
            targetRenderers = GetComponentsInChildren<Renderer>(true);
            if (opaqueMaterial == null && targetRenderers.Length > 0 && targetRenderers[0] != null)
            {
                opaqueMaterial = targetRenderers[0].sharedMaterial;
            }
            if (transparentFlowMaterial != null)
            {
                instancedGlassMat = new Material(transparentFlowMaterial);
                instancedGlassMat.SetColor(OilColorId, oilColor);
                instancedGlassMat.SetFloat(FluidTypeId, (float)fluidType);
            }
        }

        private void Start()
        {
            if (autoTransparentWhenRunning)
                SetTransparent(true);
        }

        public void SetFlowFactor(float normalizedFlow, bool leak)
        {
            flowFactor = Mathf.Clamp01(normalizedFlow);
            hasActiveLeak = leak;
        }

        public void SetValvePermitted(bool open)
        {
            flowFactor = open ? 1f : 0f;
        }

        public void SetPumpActive(bool active)
        {
            isPumpTransferActive = active;
            RefreshMaterial();
        }

        public void SetTransparent(bool transparent)
        {
            isTransparent = transparent;
            RefreshMaterial();
        }

        public void ToggleTransparent()
        {
            SetTransparent(!isTransparent);
        }

        public static void SetAllTransparent(bool transparent)
        {
            foreach (var p in AllPipes)
            {
                if (p != null) p.SetTransparent(transparent);
            }
        }

        private void Update()
        {
            if (isTransparent && instancedGlassMat != null)
            {
                float activeVal = isPumpTransferActive ? Mathf.Lerp(0.06f, 1.0f, flowFactor) : 0.06f;
                float speed = baseFlowSpeed * (isPumpTransferActive ? flowFactor : 0f);
                Color tint = hasActiveLeak
                    ? Color.Lerp(oilColor, new Color(1.0f, 0.22f, 0.14f, 1f), Mathf.PingPong(Time.time * 2.5f, 0.55f))
                    : oilColor;

                instancedGlassMat.SetFloat(FlowActiveId, activeVal);
                instancedGlassMat.SetFloat(FlowSpeedId, speed);
                instancedGlassMat.SetColor(OilColorId, tint);
                instancedGlassMat.SetFloat(FluidTypeId, (float)fluidType);
            }
        }

        private void RefreshMaterial()
        {
            if (targetRenderers == null) return;
            Material useMat = (isTransparent && instancedGlassMat != null) ? instancedGlassMat : opaqueMaterial;
            if (useMat == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                var r = targetRenderers[i];
                if (r != null) r.sharedMaterial = useMat;
            }
        }
    }
}
