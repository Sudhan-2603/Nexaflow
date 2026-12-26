using System.Collections.Generic;
using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Attaches rich interactive inspection metadata and highlight feedback to any 3D part.
    /// Clicking the part in Play Mode highlights it and displays its info card in PartInspectorUI.
    /// </summary>
    public class InspectablePart : MonoBehaviour
    {
        [Header("Part Identity")]
        public string partName = "Component";
        public string category = "EQUIPMENT";
        [TextArea(2, 4)]
        public string description = "Industrial oil tanker & terminal component.";
        [TextArea(2, 4)]
        public string specs = "Material: Marine-Grade Steel";

        [Header("Optional Interactive Links")]
        public PipelineValveController linkedValve;
        public TransparentPipeController linkedPipe;
        public bool isCargoTank;
        public bool isShipHull;
        public bool isLoadingArm;
        public bool isSensorNode;
        public bool isObstacle;
        public int tankIndex = -1;

        private readonly List<Renderer> cachedRenderers = new List<Renderer>();
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color HighlightTint = new Color(0.95f, 0.58f, 0.12f);

        private MaterialPropertyBlock propBlock;

        private void Awake()
        {
            propBlock = new MaterialPropertyBlock();
            CollectRenderers();
        }

        public void CollectRenderers()
        {
            cachedRenderers.Clear();
            GatherRecursive(transform, true);
        }

        private void GatherRecursive(Transform t, bool isRoot)
        {
            if (!isRoot && t.GetComponent<InspectablePart>() != null) return;
            var r = t.GetComponent<Renderer>();
            if (r != null) cachedRenderers.Add(r);
            foreach (Transform c in t) GatherRecursive(c, false);
        }

        public void SetSelected(bool selected)
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            if (cachedRenderers.Count == 0) CollectRenderers();

            for (int i = 0; i < cachedRenderers.Count; i++)
            {
                var r = cachedRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(EmissionColorId, selected ? HighlightTint * 0.55f : Color.black);
                r.SetPropertyBlock(propBlock);
            }
        }

        public string GetLiveStatus()
        {
            var mgr = OilCargoDeliveryManager.Instance;
            var dt = DigitalTwinMonitor.Instance;
            if (linkedValve != null)
            {
                string state = linkedValve.openingPercent <= 2 ? "CLOSED" : (linkedValve.openingPercent < 85 ? "THROTTLED" : "OPEN");
                return $"{linkedValve.valveId} [{state} {linkedValve.openingPercent}%]  |  Up: {linkedValve.LiveUpstreamPsi:F0} PSI  |  Flow: {linkedValve.LiveFlowRateBblHr:N0} BBL/h";
            }
            if (linkedPipe != null)
            {
                string mode = linkedPipe.isTransparent ? "GLASS CUTAWAY" : "OPAQUE STEEL";
                return $"View: {mode}  |  Flow Factor: {Mathf.RoundToInt(linkedPipe.flowFactor * 100f)}%  |  Leak: {(linkedPipe.hasActiveLeak ? "DETECTED!" : "None")}";
            }
            if (isSensorNode && dt != null)
            {
                return $"Live IoT Feed: {dt.linePressurePsi:F0} PSI  |  {dt.pipeTempC:F1}°C  |  Acoustic: {dt.acousticDb:F1} dB";
            }
            if (isObstacle && dt != null)
            {
                return $"AI Health: {Mathf.RoundToInt(dt.healthScore)}%  |  Risk: {dt.riskLevel}  |  RUL: {dt.remainingUsefulLifeDays:F0} d";
            }
            if (isShipHull && mgr != null)
            {
                float spd = mgr.tanker != null ? Mathf.Abs(mgr.tanker.currentSpeed) * 1.9438f : 0f;
                return $"Cargo: {mgr.currentOilBarrels:N0} / {mgr.cargoCapacityBarrels:N0} BBL ({Mathf.RoundToInt(mgr.FillNormalized * 100f)}%)  |  Speed: {spd:F1} KT";
            }
            if (isCargoTank && mgr != null)
            {
                float pct = Mathf.Clamp01(0.45f + (tankIndex == 0 ? 0.35f : tankIndex == 1 ? 0.22f : 0.14f) - (mgr.FillNormalized * 0.25f));
                return $"Level: {Mathf.RoundToInt(pct * 100f)}%  |  Capacity: 45,000 BBL  |  Temp: {(dt != null ? dt.pipeTempC : 32f):F1}°C";
            }
            if (isLoadingArm && mgr != null)
            {
                return $"Phase: {mgr.phase}  |  Coupled Arms: Active Transfer Ready";
            }
            return "";
        }
    }
}
