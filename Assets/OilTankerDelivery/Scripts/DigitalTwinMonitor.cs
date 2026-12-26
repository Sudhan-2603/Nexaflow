using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    /// <summary>
    /// NexaFlow Digital Twin Intelligent Monitoring System for Early Detection & Prediction
    /// of Oil Pipeline Faults. Controls ALL 12 valves across BOTH Refinery A (V-101..V-106)
    /// and Port Depot B (V-201..V-206) manually (0%..100%), with animated text & shimmer bars.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class DigitalTwinMonitor : MonoBehaviour
    {
        public static DigitalTwinMonitor Instance { get; private set; }

        [Header("Monitored Isolation Valves (All 12 Across Both Ports)")]
        public PipelineValveController[] terminalValves;  // Legacy alias -> Refinery A tank-side
        public PipelineValveController[] portAValves;     // V-101..V-106 (Refinery A)
        public PipelineValveController[] portBValves;     // V-201..V-206 (Port Depot B)

        [Header("Physical 3D Fault & Obstacle Models")]
        public GameObject blockagePlugModel;
        public GameObject corrosionCollarModel;
        public GameObject oilLeakGroup;
        public ParticleSystem oilLeakParticles;
        public GameObject droppedCrateObstacle;
        public GameObject[] sensorLedObjects;

        [Header("Active Fault States")]
        public bool blockageActive = false;
        public bool leakActive = false;
        public bool corrosionActive = false;
        public bool crateObstacleActive = false;
        public bool shipObstacleWarning = false;
        public string nearestObstacleName = "";
        public float nearestObstacleDist = 999f;

        [Header("Live Computed Digital Twin Telemetry")]
        [Range(0f, 100f)] public float healthScore = 98f;
        public string riskLevel = "LOW (NORMAL)";
        public float linePressurePsi = 148f;
        public float flowRateBblHr = 3600f;
        public float deltaPsi = 4f;
        public float pipeTempC = 31.8f;
        public float acousticDb = 42.5f;
        public float remainingUsefulLifeDays = 340f;
        public string predictionMessage = "All sensors nominal. Continuous AI monitoring active.";

        public bool showPanel = true;
        private int selectedPortTab = 0; // 0 = Port A (Refinery), 1 = Port B (Depot)
        private int selectedBankTab = 0; // 0 = Tank Valves (1-3), 1 = Ship Valves (4-6)
        private float msgChangeTime;
        private string lastRawMsg = "";

        private bool stylesReady;
        private GUIStyle panelStyle;
        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle valStyle;
        private GUIStyle btnStyle;
        private GUIStyle btnActiveStyle;
        private GUIStyle btnDangerStyle;
        private GUIStyle alertStyle;
        private Texture2D bgTex;
        private Texture2D accentTex;
        private Texture2D shimmerTex;
        private Texture2D greenTex;
        private Texture2D amberTex;
        private Texture2D redTex;
        private Texture2D btnTex;
        private Texture2D barBgTex;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId     = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock sensorBlock;

        private void Awake()
        {
            Instance = this;
            sensorBlock = new MaterialPropertyBlock();
            ApplyObstacleVisibility();
        }

        public void SetBlockage(bool active)      { blockageActive = active; ApplyObstacleVisibility(); }
        public void SetLeak(bool active)          { leakActive = active; ApplyObstacleVisibility(); }
        public void SetCorrosion(bool active)     { corrosionActive = active; ApplyObstacleVisibility(); }
        public void SetCrateObstacle(bool active) { crateObstacleActive = active; ApplyObstacleVisibility(); }

        public void ClearAllFaults()
        {
            blockageActive = false;
            leakActive = false;
            corrosionActive = false;
            crateObstacleActive = false;
            if (portAValves != null) foreach (var v in portAValves) if (v != null) v.SetOpening(1f);
            if (portBValves != null) foreach (var v in portBValves) if (v != null) v.SetOpening(1f);
            if (terminalValves != null) foreach (var v in terminalValves) if (v != null) v.SetOpening(1f);
            ApplyObstacleVisibility();
        }

        private void ApplyObstacleVisibility()
        {
            if (blockagePlugModel != null) blockagePlugModel.SetActive(blockageActive);
            if (corrosionCollarModel != null) corrosionCollarModel.SetActive(corrosionActive);
            if (oilLeakGroup != null) oilLeakGroup.SetActive(leakActive);
            if (droppedCrateObstacle != null) droppedCrateObstacle.SetActive(crateObstacleActive);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
                showPanel = !showPanel;

            ComputeTelemetry();
            UpdateLeakParticleIntensity();
            UpdateSensorBeaconColors();
        }

        private void ComputeTelemetry()
        {
            PipelineValveController vA = (portAValves != null && portAValves.Length > 0)
                ? portAValves[0]
                : (terminalValves != null && terminalValves.Length > 0 ? terminalValves[0] : null);
            float openA = vA != null ? vA.currentOpening : 1f;

            float psi = vA != null ? vA.LiveUpstreamPsi : 148f;
            float flow = vA != null ? vA.LiveFlowRateBblHr : 3600f;

            float dp = 4.2f + (1f - openA) * 42f + (blockageActive ? 54f : 0f) + (leakActive ? 29f : 0f);
            float temp = 31.5f + (1f - openA) * 9.5f + (blockageActive ? 14.2f : 0f) + (corrosionActive ? 4.8f : 0f);
            float vib = 42.0f + (openA < 0.3f && openA > 0.02f ? 24f : 0f) + (blockageActive ? 28f : 0f) + (leakActive ? 34f : 0f) + (crateObstacleActive ? 19f : 0f);

            float penalty = 0f;
            var alerts = new List<string>();

            if (leakActive)
            {
                if (openA > 0.05f) { penalty += 46f; alerts.Add("CRITICAL FAULT: Active oil leak spray at trestle flange — close Valve V-101 to 0%!"); }
                else { penalty += 18f; alerts.Add("CONTAINED: Leak isolated (Valve V-101 at 0%). Ready for flange repair."); }
            }
            if (blockageActive) { penalty += 28f; alerts.Add("EARLY DETECTION: Wax/sludge plug choking Crude Oil Line A (65% loss)."); }
            if (corrosionActive) { penalty += 18f; alerts.Add("PREDICTION: Wall-thinning corrosion detected on trestle pipe collar."); }
            if (crateObstacleActive) { penalty += 16f; alerts.Add("OBSTACLE IMPACT: Dropped cargo hazard obstructing pipe trestle!"); }
            if (openA < 0.05f && !leakActive) { penalty += 12f; alerts.Add("WARNING: Valve V-101 closed (0%) — dead-head back-pressure building!"); }
            else if (openA > 0.05f && openA < 0.32f) { penalty += 14f; alerts.Add($"PREDICTION: Cavitation risk — Valve V-101 throttled at {Mathf.RoundToInt(openA * 100f)}%."); }
            if (shipObstacleWarning) { penalty += 12f; alerts.Add($"COLLISION BLOCK: '{nearestObstacleName}' within {nearestObstacleDist:F1} m!"); }

            linePressurePsi = Mathf.Lerp(linePressurePsi, psi, Time.deltaTime * 4f);
            flowRateBblHr = Mathf.Lerp(flowRateBblHr, flow, Time.deltaTime * 4f);
            deltaPsi = Mathf.Lerp(deltaPsi, dp, Time.deltaTime * 4f);
            pipeTempC = Mathf.Lerp(pipeTempC, temp, Time.deltaTime * 3f);
            acousticDb = Mathf.Lerp(acousticDb, vib, Time.deltaTime * 4f);

            healthScore = Mathf.Lerp(healthScore, Mathf.Clamp(100f - penalty, 8f, 100f), Time.deltaTime * 4f);
            remainingUsefulLifeDays = Mathf.Clamp(Mathf.Round(340f * Mathf.Pow(healthScore / 100f, 2.1f)), 2f, 365f);

            if (healthScore >= 82f) riskLevel = "LOW (NORMAL)";
            else if (healthScore >= 60f) riskLevel = "MEDIUM (WATCH)";
            else if (healthScore >= 38f) riskLevel = "HIGH (WARNING)";
            else riskLevel = "CRITICAL (FAULT)";

            string nextMsg = alerts.Count > 0 ? alerts[0] : "All IoT pipeline sensors nominal. AI prediction healthy.";
            if (nextMsg != lastRawMsg) { lastRawMsg = nextMsg; msgChangeTime = Time.unscaledTime; }
            predictionMessage = nextMsg;
        }

        private void UpdateLeakParticleIntensity()
        {
            if (oilLeakParticles == null) return;
            PipelineValveController vA = (portAValves != null && portAValves.Length > 0) ? portAValves[0] : null;
            float openA = vA != null ? vA.currentOpening : 1f;
            var em = oilLeakParticles.emission;
            em.rateOverTime = (leakActive && openA > 0.04f) ? Mathf.Lerp(10f, 75f, openA) : 0f;
        }

        private void UpdateSensorBeaconColors()
        {
            if (sensorLedObjects == null) return;
            Color c = healthScore >= 80f ? new Color(0.14f, 0.96f, 0.36f)
                    : (healthScore >= 52f ? new Color(1.0f, 0.72f, 0.08f) : new Color(1.0f, 0.14f, 0.10f));
            float pulse = healthScore < 60f ? (0.5f + 0.5f * Mathf.Sin(Time.time * 8f)) : 1f;
            if (sensorBlock == null) sensorBlock = new MaterialPropertyBlock();

            for (int i = 0; i < sensorLedObjects.Length; i++)
            {
                var go = sensorLedObjects[i];
                if (go == null) continue;
                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                r.GetPropertyBlock(sensorBlock);
                sensorBlock.SetColor(BaseColorId, c);
                sensorBlock.SetColor(EmissionColorId, c * (3.2f * pulse));
                r.SetPropertyBlock(sensorBlock);
            }
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            bgTex      = MakeTex(new Color(0.04f, 0.08f, 0.13f, 0.88f));
            accentTex  = MakeTex(new Color(0.14f, 0.72f, 0.98f, 1.0f));
            shimmerTex = MakeTex(new Color(0.75f, 0.95f, 1.00f, 0.75f));
            greenTex   = MakeTex(new Color(0.14f, 0.82f, 0.42f, 1.0f));
            amberTex   = MakeTex(new Color(0.96f, 0.66f, 0.10f, 1.0f));
            redTex     = MakeTex(new Color(0.90f, 0.20f, 0.16f, 1.0f));
            btnTex     = MakeTex(new Color(0.11f, 0.22f, 0.34f, 0.92f));
            barBgTex   = MakeTex(new Color(0.14f, 0.20f, 0.28f, 0.95f));

            panelStyle = new GUIStyle(GUI.skin.box) { normal = { background = bgTex }, padding = new RectOffset(10, 10, 8, 8) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.42f, 0.86f, 1.0f) } };
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, normal = { textColor = new Color(0.76f, 0.82f, 0.88f) } };
            valStyle   = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            alertStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(1.0f, 0.86f, 0.38f) } };
            btnStyle   = new GUIStyle(GUI.skin.button)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                normal = { background = btnTex, textColor = Color.white },
                hover  = { background = amberTex, textColor = Color.black },
                active = { background = redTex, textColor = Color.white }
            };
            btnActiveStyle = new GUIStyle(btnStyle) { normal = { background = accentTex, textColor = Color.black } };
            btnDangerStyle = new GUIStyle(btnStyle) { normal = { background = redTex, textColor = Color.white } };
            stylesReady = true;
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            var hud = GetComponent<DeliveryHUD>();
            if (hud != null && !hud.showHUD) return;
            EnsureStyles();

            if (!showPanel)
            {
                if (GUI.Button(new Rect(12, 126, 178, 24), "OPEN DIGITAL TWIN [F]", btnStyle))
                    showPanel = true;
                return;
            }

            float w = 290f;
            float h = 356f;
            float x = 12f;
            float y = 122f;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, panelStyle);
            UIAnimations.DrawAnimatedShimmerBar(new Rect(x, y, w, 3f), accentTex, shimmerTex, 0.72f);

            GUI.Label(new Rect(x + 10, y + 5, 236, 16), "NEXAFLOW  •  DIGITAL TWIN AI [F]", titleStyle);
            if (GUI.Button(new Rect(x + w - 26, y + 4, 20, 18), "–", btnStyle)) { showPanel = false; return; }

            Color hCol = healthScore >= 80f ? Color.green : (healthScore >= 52f ? Color.yellow : UIAnimations.PulseColor(Color.red, amberTex.GetPixel(0, 0), 6f));
            Texture2D fillT = healthScore >= 80f ? greenTex : (healthScore >= 52f ? amberTex : redTex);
            GUI.Label(new Rect(x + 10, y + 21, w - 20, 16), $"HEALTH: {Mathf.RoundToInt(healthScore)}%  •  {riskLevel}",
                new GUIStyle(valStyle) { normal = { textColor = hCol } });
            GUI.DrawTexture(new Rect(x + 10, y + 37, w - 20, 7), barBgTex);
            GUI.DrawTexture(new Rect(x + 10, y + 37, (w - 20) * (healthScore / 100f), 7), fillT);

            GUI.Label(new Rect(x + 10, y + 47, 134, 14), $"PRESSURE: {linePressurePsi:F0} PSI", labelStyle);
            GUI.Label(new Rect(x + 148, y + 47, 134, 14), $"FLOW: {flowRateBblHr:N0} BBL/h", labelStyle);
            GUI.Label(new Rect(x + 10, y + 60, 134, 14), $"ΔP DROP: {deltaPsi:F1} PSI", labelStyle);
            GUI.Label(new Rect(x + 148, y + 60, 134, 14), $"TEMP: {pipeTempC:F1}°C", labelStyle);
            GUI.Label(new Rect(x + 10, y + 73, 134, 14), $"ACOUSTIC: {acousticDb:F1} dB", labelStyle);
            GUI.Label(new Rect(x + 148, y + 73, 134, 14), $"RUL: {remainingUsefulLifeDays:F0} DAYS", valStyle);

            string typedAlert = UIAnimations.Typewriter(predictionMessage, Time.unscaledTime - msgChangeTime, 88f);
            alertStyle.normal.textColor = healthScore < 55f
                ? UIAnimations.PulseColor(new Color(1f, 0.35f, 0.28f), new Color(1f, 0.85f, 0.35f), 5f)
                : new Color(1.0f, 0.86f, 0.38f);
            GUI.Label(new Rect(x + 10, y + 89, w - 20, 30), typedAlert, alertStyle);

            // ALL 12 VALVES ACROSS BOTH PORTS!
            GUI.DrawTexture(new Rect(x + 10, y + 121, w - 20, 1f), barBgTex);
            if (GUI.Button(new Rect(x + 10, y + 125, 132, 20), "PORT A: REFINERY", selectedPortTab == 0 ? btnActiveStyle : btnStyle))
                selectedPortTab = 0;
            if (GUI.Button(new Rect(x + 148, y + 125, 132, 20), "PORT B: DEPOT", selectedPortTab == 1 ? btnActiveStyle : btnStyle))
                selectedPortTab = 1;

            if (GUI.Button(new Rect(x + 10, y + 148, 132, 18), "TANK VALVES (1-3)", selectedBankTab == 0 ? btnActiveStyle : btnStyle))
                selectedBankTab = 0;
            if (GUI.Button(new Rect(x + 148, y + 148, 132, 18), "SHIP VALVES (4-6)", selectedBankTab == 1 ? btnActiveStyle : btnStyle))
                selectedBankTab = 1;

            var activeArr = selectedPortTab == 0 ? portAValves : portBValves;
            if (activeArr == null || activeArr.Length == 0) activeArr = terminalValves;
            int startIdx = selectedBankTab * 3;
            float vy = y + 170f;
            if (activeArr != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    int idx = startIdx + i;
                    if (idx >= activeArr.Length) break;
                    var v = activeArr[idx];
                    if (v == null) continue;
                    string tag = i == 0 ? "CRUDE" : (i == 1 ? "PETROL" : "FUEL");
                    GUI.Label(new Rect(x + 10, vy, 134, 16), $"{v.valveId} {tag}: {v.openingPercent}%", valStyle);
                    float next = GUI.HorizontalSlider(new Rect(x + 146, vy + 3, 134, 14), v.targetOpening, 0f, 1f);
                    if (Mathf.Abs(next - v.targetOpening) > 0.001f) v.SetOpening(next);
                    vy += 22f;
                }
            }

            GUI.DrawTexture(new Rect(x + 10, y + 240, w - 20, 1f), barBgTex);
            GUI.Label(new Rect(x + 10, y + 244, w - 20, 15), "SIMULATE FAULTS & 3D OBSTACLES", titleStyle);

            if (GUI.Button(new Rect(x + 10, y + 262, 132, 24), blockageActive ? "BLOCKAGE: ON" : "BLOCKAGE PLUG", blockageActive ? btnDangerStyle : btnStyle))
                SetBlockage(!blockageActive);
            if (GUI.Button(new Rect(x + 148, y + 262, 132, 24), leakActive ? "OIL LEAK: ON" : "OIL LEAK FAULT", leakActive ? btnDangerStyle : btnStyle))
                SetLeak(!leakActive);
            if (GUI.Button(new Rect(x + 10, y + 290, 132, 24), corrosionActive ? "CORROSION: ON" : "CORROSION RING", corrosionActive ? btnDangerStyle : btnStyle))
                SetCorrosion(!corrosionActive);
            if (GUI.Button(new Rect(x + 148, y + 290, 132, 24), crateObstacleActive ? "CRATE HAZ: ON" : "DROP CRATE OBS", crateObstacleActive ? btnDangerStyle : btnStyle))
                SetCrateObstacle(!crateObstacleActive);
            if (GUI.Button(new Rect(x + 10, y + 320, w - 20, 24), "RESET ALL FAULTS & OPEN 12 VALVES", btnStyle))
                ClearAllFaults();
        }
    }
}
