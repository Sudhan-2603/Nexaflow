using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    public enum DeliveryPhase
    {
        DockedAtRefinery,
        LoadingOil,
        TransitToPort,
        UnloadingOil,
        TransitToRefinery,
        OpenWater
    }

    /// <summary>
    /// Orchestrates the complete Oil Ship & Cargo Delivery Loop between
    /// Refinery A (Oil Load Dock) and Port Depot B (Oil Delivery Depot).
    /// Handles docking detection, mooring lines, articulated loading arm coupling,
    /// animated oil flow pulses, tanker cargo draft changes, and auto-delivery demo mode.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class OilCargoDeliveryManager : MonoBehaviour
    {
        public static OilCargoDeliveryManager Instance { get; private set; }

        [Header("Scene References")]
        public OilTankerController tanker;
        public BuoyancyFloat tankerBuoyancy;
        public Transform refineryBerthMarker;
        public Transform deliveryBerthMarker;
        public LoadingArmAnimator refineryArms;
        public LoadingArmAnimator deliveryArms;
        public Renderer refineryZoneRing;
        public Renderer deliveryZoneRing;
        public LineRenderer[] mooringLines;

        [Header("Cargo Specs")]
        public float cargoCapacityBarrels = 12000f;
        public float currentOilBarrels = 0f;
        public float transferRateBarrelsPerSec = 2400f;
        public float revenuePerDelivery = 480000f;
        public float loadedDraftMeters = -0.82f;    // Ship sinks deeper when full!
        public float emptyDraftMeters = 0.12f;

        [Header("Docking Settings")]
        public float berthRadius = 15.0f;
        public float refineryBerthYaw = 0f;
        public float deliveryBerthYaw = 180f;

        [Header("Live Delivery State")]
        public DeliveryPhase phase = DeliveryPhase.DockedAtRefinery;
        public bool autoLoopDemo = false;
        public int deliveriesCompleted = 0;
        public float totalDeliveredBarrels = 0f;
        public float totalRevenueUSD = 0f;
        public string statusBanner = "Docked at Refinery A — Press [E] or click Load Oil";

        private float phaseTimer = 0f;

        // World coordinates for mooring line anchors
        private static readonly Vector3[] ShipBollardOffsets = new Vector3[]
        {
            new Vector3(4.6f, 4.65f,  11.5f),
            new Vector3(4.6f, 4.65f,   5.5f),
            new Vector3(4.6f, 4.65f,  -5.0f),
            new Vector3(4.6f, 4.65f, -11.0f),
        };

        private static readonly Vector3[] JettyBollardOffsets = new Vector3[]
        {
            new Vector3(1.35f, 4.05f,  11.5f),
            new Vector3(1.35f, 4.05f,   6.5f),
            new Vector3(1.35f, 4.05f,  -6.5f),
            new Vector3(1.35f, 4.05f, -11.5f),
        };

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            UpdateDraft();
            if (refineryArms != null)
            {
                refineryArms.targetCoupled = true;
                refineryArms.couplingProgress = 1.0f;
                refineryArms.oilFlowActive = true;
                refineryArms.flowColor = new Color(1.0f, 0.62f, 0.12f, 1f);
                refineryArms.flowDirection = 1f;
            }
            if (deliveryArms != null)
            {
                deliveryArms.targetCoupled = false;
                deliveryArms.oilFlowActive = false;
                deliveryArms.flowColor = new Color(0.16f, 0.94f, 0.56f, 1f);
                deliveryArms.flowDirection = -1f;
            }
            UpdateMooringLines(refineryBerthMarker, true);
            statusBanner = "Refinery A — Click Part • [T] Glass Pipes • [P] Report";
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame) TriggerLoadOrUnloadAction();
                if (kb.gKey.wasPressedThisFrame) ToggleAutoDelivery();
            }

            UpdateDraft();
            PulseZoneRings();

            switch (phase)
            {
                case DeliveryPhase.DockedAtRefinery:
                    UpdateMooringLines(refineryBerthMarker, IsNear(refineryBerthMarker, berthRadius));
                    if (!IsNear(refineryBerthMarker, berthRadius))
                    {
                        if (refineryArms != null) refineryArms.targetCoupled = false;
                        phase = DeliveryPhase.OpenWater;
                        statusBanner = currentOilBarrels > 100f
                            ? "Sail to Port Depot B to deliver oil cargo!"
                            : "Return to Refinery A to load crude oil.";
                    }
                    else if (autoLoopDemo)
                    {
                        StartLoading();
                    }
                    break;

                case DeliveryPhase.LoadingOil:
                    UpdateMooringLines(refineryBerthMarker, true);
                    if (refineryArms != null)
                    {
                        refineryArms.targetCoupled = true;
                        refineryArms.oilFlowActive = refineryArms.couplingProgress > 0.85f;
                    }
                    if (refineryArms == null || refineryArms.couplingProgress > 0.85f)
                    {
                        currentOilBarrels = Mathf.MoveTowards(currentOilBarrels, cargoCapacityBarrels, transferRateBarrelsPerSec * Time.deltaTime);
                        int pct = Mathf.RoundToInt(100f * currentOilBarrels / cargoCapacityBarrels);
                        statusBanner = $"Pumping Crude Oil into PETRO TITAN... {pct}%";
                        if (currentOilBarrels >= cargoCapacityBarrels - 0.1f)
                        {
                            currentOilBarrels = cargoCapacityBarrels;
                            if (refineryArms != null)
                            {
                                refineryArms.oilFlowActive = false;
                                refineryArms.targetCoupled = false;
                            }
                            if (tanker != null) tanker.engineLocked = false;
                            phase = DeliveryPhase.TransitToPort;
                            statusBanner = "Cargo FULL (12,000 BBL) — Sail to Port Depot B!";
                            if (autoLoopDemo) SailToDeliveryPort();
                        }
                    }
                    else
                    {
                        statusBanner = "Coupling Marine Loading Arms at Refinery A...";
                    }
                    break;

                case DeliveryPhase.TransitToPort:
                    UpdateMooringLines(null, false);
                    if (IsNear(deliveryBerthMarker, berthRadius) && tanker != null && Mathf.Abs(tanker.currentSpeed) < 2.2f)
                    {
                        if (!tanker.autopilotActive)
                        {
                            StartUnloading();
                        }
                    }
                    break;

                case DeliveryPhase.UnloadingOil:
                    UpdateMooringLines(deliveryBerthMarker, true);
                    if (deliveryArms != null)
                    {
                        deliveryArms.targetCoupled = true;
                        deliveryArms.oilFlowActive = deliveryArms.couplingProgress > 0.85f;
                    }
                    if (deliveryArms == null || deliveryArms.couplingProgress > 0.85f)
                    {
                        float prev = currentOilBarrels;
                        currentOilBarrels = Mathf.MoveTowards(currentOilBarrels, 0f, transferRateBarrelsPerSec * Time.deltaTime);
                        totalDeliveredBarrels += (prev - currentOilBarrels);
                        int pct = Mathf.RoundToInt(100f * currentOilBarrels / cargoCapacityBarrels);
                        statusBanner = $"Delivering Oil to Port Depot B... {100 - pct}% complete";
                        if (currentOilBarrels <= 0.1f)
                        {
                            currentOilBarrels = 0f;
                            deliveriesCompleted++;
                            totalRevenueUSD += revenuePerDelivery;
                            if (deliveryArms != null)
                            {
                                deliveryArms.oilFlowActive = false;
                                deliveryArms.targetCoupled = false;
                            }
                            if (tanker != null) tanker.engineLocked = false;
                            phase = DeliveryPhase.TransitToRefinery;
                            phaseTimer = 0f;
                            statusBanner = $"Delivery #{deliveriesCompleted} COMPLETE! +${revenuePerDelivery:N0}";
                            if (autoLoopDemo) SailToRefinery();
                        }
                    }
                    else
                    {
                        statusBanner = "Coupling Marine Loading Arms at Port Depot B...";
                    }
                    break;

                case DeliveryPhase.TransitToRefinery:
                    UpdateMooringLines(null, false);
                    phaseTimer += Time.deltaTime;
                    if (IsNear(refineryBerthMarker, berthRadius) && tanker != null && Mathf.Abs(tanker.currentSpeed) < 2.2f && !tanker.autopilotActive)
                    {
                        phase = DeliveryPhase.DockedAtRefinery;
                        statusBanner = "Docked at Refinery A — Press [E] or click Load Oil";
                    }
                    break;

                case DeliveryPhase.OpenWater:
                    UpdateMooringLines(null, false);
                    if (IsNear(refineryBerthMarker, berthRadius) && currentOilBarrels < cargoCapacityBarrels * 0.9f && tanker != null && Mathf.Abs(tanker.currentSpeed) < 2.5f)
                    {
                        phase = DeliveryPhase.DockedAtRefinery;
                        statusBanner = "In Refinery A Berth — Press [E] to Load Oil!";
                    }
                    else if (IsNear(deliveryBerthMarker, berthRadius) && currentOilBarrels > cargoCapacityBarrels * 0.1f && tanker != null && Mathf.Abs(tanker.currentSpeed) < 2.5f)
                    {
                        statusBanner = "In Port Depot B Berth — Press [E] to Deliver Oil!";
                    }
                    break;
            }
        }

        public void TriggerLoadOrUnloadAction()
        {
            if (IsNear(refineryBerthMarker, berthRadius + 6f) && currentOilBarrels < cargoCapacityBarrels * 0.95f)
            {
                StartLoading();
            }
            else if (IsNear(deliveryBerthMarker, berthRadius + 6f) && currentOilBarrels > cargoCapacityBarrels * 0.05f)
            {
                StartUnloading();
            }
            else if (currentOilBarrels < cargoCapacityBarrels * 0.5f)
            {
                SailToRefinery();
            }
            else
            {
                SailToDeliveryPort();
            }
        }

        public void ToggleAutoDelivery()
        {
            autoLoopDemo = !autoLoopDemo;
            if (autoLoopDemo)
            {
                if (currentOilBarrels < cargoCapacityBarrels * 0.5f)
                {
                    if (IsNear(refineryBerthMarker, berthRadius + 4f)) StartLoading();
                    else SailToRefinery();
                }
                else
                {
                    if (IsNear(deliveryBerthMarker, berthRadius + 4f)) StartUnloading();
                    else SailToDeliveryPort();
                }
            }
            else
            {
                tanker?.CancelAutopilot();
                statusBanner = "Manual Mode — WASD/Arrows to steer, [E] to transfer oil";
            }
        }

        public void StartLoading()
        {
            if (tanker != null && refineryBerthMarker != null)
            {
                tanker.CancelAutopilot();
                tanker.SetHeadingAndPosition(refineryBerthMarker.position, refineryBerthYaw);
                tanker.StopShipImmediately();
                tanker.engineLocked = true;
            }
            phase = DeliveryPhase.LoadingOil;
            statusBanner = "Coupling Marine Loading Arms at Refinery A...";
        }

        public void StartUnloading()
        {
            if (tanker != null && deliveryBerthMarker != null)
            {
                tanker.CancelAutopilot();
                tanker.SetHeadingAndPosition(deliveryBerthMarker.position, deliveryBerthYaw);
                tanker.StopShipImmediately();
                tanker.engineLocked = true;
            }
            phase = DeliveryPhase.UnloadingOil;
            statusBanner = "Coupling Marine Loading Arms at Port Depot B...";
        }

        public void SailToDeliveryPort()
        {
            if (tanker == null || deliveryBerthMarker == null) return;
            if (refineryArms != null) { refineryArms.oilFlowActive = false; refineryArms.targetCoupled = false; }
            tanker.engineLocked = false;
            phase = DeliveryPhase.TransitToPort;
            statusBanner = "Autopilot → Sailing across harbor to Port Depot B...";

            Vector3 pA = refineryBerthMarker.position;
            Vector3 pB = deliveryBerthMarker.position;
            Vector3[] route = new Vector3[]
            {
                new Vector3(pA.x - 16f, 0f, pA.z + 44f),
                new Vector3((pA.x + pB.x) * 0.5f - 8f, 0f, (pA.z + pB.z) * 0.5f + 22f),
                new Vector3(pB.x + 18f, 0f, pB.z + 36f),
                new Vector3(pB.x + 14f, 0f, pB.z + 24f),
                new Vector3(pB.x, 0f, pB.z)
            };
            tanker.CommandAutopilotRoute(route, deliveryBerthYaw, () => StartUnloading());
        }

        public void SailToRefinery()
        {
            if (tanker == null || refineryBerthMarker == null) return;
            if (deliveryArms != null) { deliveryArms.oilFlowActive = false; deliveryArms.targetCoupled = false; }
            tanker.engineLocked = false;
            phase = DeliveryPhase.TransitToRefinery;
            statusBanner = "Autopilot → Returning to Refinery A Load Dock...";

            Vector3 pA = refineryBerthMarker.position;
            Vector3 pB = deliveryBerthMarker.position;
            Vector3[] route = new Vector3[]
            {
                new Vector3(pB.x + 18f, 0f, pB.z - 42f),
                new Vector3((pA.x + pB.x) * 0.5f + 10f, 0f, (pA.z + pB.z) * 0.5f - 22f),
                new Vector3(pA.x - 18f, 0f, pA.z - 36f),
                new Vector3(pA.x - 12f, 0f, pA.z - 24f),
                new Vector3(pA.x, 0f, pA.z)
            };
            tanker.CommandAutopilotRoute(route, refineryBerthYaw, () => StartLoading());
        }

        private bool IsNear(Transform marker, float radius)
        {
            if (tanker == null || marker == null) return false;
            Vector3 a = tanker.transform.position;
            Vector3 b = marker.position;
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b) <= radius;
        }

        private void UpdateDraft()
        {
            if (tankerBuoyancy == null) return;
            float fill = Mathf.Clamp01(currentOilBarrels / Mathf.Max(1f, cargoCapacityBarrels));
            tankerBuoyancy.targetDraftOffset = Mathf.Lerp(emptyDraftMeters, loadedDraftMeters, fill);
        }

        private void PulseZoneRings()
        {
            float pulse = 1.0f + Mathf.Sin(Time.time * 2.5f) * 0.05f;
            if (refineryZoneRing != null)
            {
                refineryZoneRing.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
            if (deliveryZoneRing != null)
            {
                deliveryZoneRing.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
        }

        private void UpdateMooringLines(Transform berth, bool active)
        {
            if (mooringLines == null || mooringLines.Length == 0) return;
            Transform jettyRoot = (berth == refineryBerthMarker && refineryArms != null)
                ? refineryArms.transform
                : (berth == deliveryBerthMarker && deliveryArms != null ? deliveryArms.transform : null);

            for (int i = 0; i < mooringLines.Length; i++)
            {
                var lr = mooringLines[i];
                if (lr == null) continue;
                lr.enabled = active && tanker != null && jettyRoot != null;
                if (!lr.enabled) continue;

                int idx = i % ShipBollardOffsets.Length;
                Vector3 pShip = tanker.transform.TransformPoint(ShipBollardOffsets[idx]);
                Vector3 pDock = jettyRoot.TransformPoint(JettyBollardOffsets[idx]);
                lr.positionCount = 7;
                for (int s = 0; s < 7; s++)
                {
                    float u = s / 6f;
                    Vector3 pt = Vector3.Lerp(pShip, pDock, u);
                    // Gentle catenary rope sag
                    pt.y -= Mathf.Sin(u * Mathf.PI) * 0.45f;
                    lr.SetPosition(s, pt);
                }
            }
        }

        public float FillNormalized => Mathf.Clamp01(currentOilBarrels / Mathf.Max(1f, cargoCapacityBarrels));
    }
}
