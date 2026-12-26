using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    /// <summary>
    /// Generates a comprehensive, timestamped Engineering & Patent-Demo Process Report
    /// (.txt + .md document saved to ProjectRoot/Reports/) and displays it in an animated,
    /// blurred frosted-glass scrollable viewer modal.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ProcessReportGenerator : MonoBehaviour
    {
        public static ProcessReportGenerator Instance { get; private set; }

        public bool showModal;
        public string lastReportText = "";
        public string lastTxtPath = "";
        public string lastMdPath = "";
        public string toastMsg = "";

        private Vector2 scrollPos;
        private float modalOpenTime;
        private float toastTimer;
        private bool stylesReady;

        private GUIStyle cardStyle;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle badgeStyle;
        private GUIStyle btnStyle;
        private GUIStyle btnAccentStyle;
        private Texture2D bgTex;
        private Texture2D accentTex;
        private Texture2D shimmerTex;
        private Texture2D btnTex;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.pKey.wasPressedThisFrame)
                GenerateAndOpenReport();
            if (kb != null && kb.escapeKey.wasPressedThisFrame && showModal)
                showModal = false;
            if (toastTimer > 0f) toastTimer -= Time.unscaledDeltaTime;
        }

        public void GenerateAndOpenReport()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string readable = DateTime.Now.ToString("dd MMM yyyy  HH:mm:ss");
            var mgr = OilCargoDeliveryManager.Instance;
            var dt = DigitalTwinMonitor.Instance;
            var sb = new StringBuilder();

            sb.AppendLine("========================================================================");
            sb.AppendLine("   NEXAFLOW — DIGITAL TWIN OIL PIPELINE & CARGO DELIVERY PROCESS REPORT ");
            sb.AppendLine("========================================================================");
            sb.AppendLine($"Invention Title : A Digital Twin-Based Intelligent Monitoring System");
            sb.AppendLine($"                  for Early Detection & Prediction of Oil Pipeline Faults");
            sb.AppendLine($"Report Timestamp: {readable}");
            sb.AppendLine($"Unity Engine    : {Application.unityVersion} (URP 17.7, DX12)");
            sb.AppendLine("------------------------------------------------------------------------");
            sb.AppendLine();

            sb.AppendLine("[1] EXECUTIVE SUMMARY & DIGITAL TWIN AI DIAGNOSTICS");
            if (dt != null)
            {
                sb.AppendLine($"  Overall Pipeline Health Score : {Mathf.RoundToInt(dt.healthScore)}%");
                sb.AppendLine($"  Anomaly Risk Level            : {dt.riskLevel}");
                sb.AppendLine($"  Predicted Remaining Life (RUL): {dt.remainingUsefulLifeDays:F0} Days");
                sb.AppendLine($"  Active AI Diagnostic Advisory : {dt.predictionMessage}");
                sb.AppendLine();
                sb.AppendLine("  Live IoT Multi-Sensor Telemetry:");
                sb.AppendLine($"    • Pressure Transducer (PT-101)     : {dt.linePressurePsi:F1} PSI");
                sb.AppendLine($"    • Ultrasonic Flowmeter (FT-102)    : {dt.flowRateBblHr:N0} BBL/hr");
                sb.AppendLine($"    • Differential Pressure (ΔP Drop)  : {dt.deltaPsi:F1} PSI");
                sb.AppendLine($"    • IR Thermal Sensor (TT-104)       : {dt.pipeTempC:F1} °C");
                sb.AppendLine($"    • Acoustic Emission (AE-103)       : {dt.acousticDb:F1} dB");
                sb.AppendLine();
                sb.AppendLine("  Active Physical Faults & 3D Obstacles:");
                sb.AppendLine($"    • Internal Blockage / Wax Plug     : {(dt.blockageActive ? "ACTIVE FAULT (65% Flow Loss)" : "CLEAR")}");
                sb.AppendLine($"    • Pressurized Flange Oil Leak      : {(dt.leakActive ? "ACTIVE FAULT (Spill Detected)" : "CLEAR")}");
                sb.AppendLine($"    • Pipe Corrosion / Pitting Collar  : {(dt.corrosionActive ? "ACTIVE FAULT (34% Wall Loss)" : "CLEAR")}");
                sb.AppendLine($"    • Dropped Cargo Trestle Obstacle   : {(dt.crateObstacleActive ? "ACTIVE OBSTACLE (Impact Risk)" : "CLEAR")}");
                sb.AppendLine($"    • Vessel Channel Proximity Hazard  : {(dt.shipObstacleWarning ? $"{dt.nearestObstacleName} @ {dt.nearestObstacleDist:F1} m" : "CLEAR")}");
            }
            sb.AppendLine();

            sb.AppendLine("[2] VESSEL & CARGO DELIVERY TELEMETRY (PETRO TITAN)");
            if (mgr != null)
            {
                float spdKt = mgr.tanker != null ? Mathf.Abs(mgr.tanker.currentSpeed) * 1.9438f : 0f;
                float draft = mgr.tankerBuoyancy != null ? mgr.tankerBuoyancy.draftOffset : 0f;
                sb.AppendLine($"  Vessel Name          : PETRO TITAN (IMO 9842107)");
                sb.AppendLine($"  Operational Phase    : {mgr.phase}");
                sb.AppendLine($"  Current Cargo Loaded : {mgr.currentOilBarrels:N0} / {mgr.cargoCapacityBarrels:N0} BBL ({Mathf.RoundToInt(mgr.FillNormalized * 100f)}%)");
                sb.AppendLine($"  Total Oil Delivered  : {mgr.totalDeliveredBarrels:N0} BBL");
                sb.AppendLine($"  Completed Deliveries : {mgr.deliveriesCompleted}");
                sb.AppendLine($"  Cumulative Revenue   : ${mgr.totalRevenueUSD:N0}");
                sb.AppendLine($"  Vessel Speed / Draft : {spdKt:F1} KT  |  Draft Offset: {draft:+0.00;-0.00;0.00} m");
                sb.AppendLine($"  Status Banner        : {mgr.statusBanner}");
            }
            sb.AppendLine();

            sb.AppendLine("[3] ISOLATION GATE VALVE MATRIX — BOTH TERMINALS (12 VALVES)");
            AppendValveSection(sb, "REFINERY A (ORIGIN LOAD DOCK)", dt != null ? dt.portAValves : null);
            AppendValveSection(sb, "PORT DEPOT B (DELIVERY DEPOT)", dt != null ? dt.portBValves : null);
            sb.AppendLine();

            sb.AppendLine("[4] TRANSPARENT FLUID PIPELINE NETWORK");
            int crudeCnt = 0, petrolCnt = 0, fuelCnt = 0, glassCnt = 0, leakCnt = 0;
            foreach (var p in TransparentPipeController.AllPipes)
            {
                if (p == null) continue;
                if (p.fluidType == PipeFluidType.CrudeOil) crudeCnt++;
                else if (p.fluidType == PipeFluidType.Petrol) petrolCnt++;
                else fuelCnt++;
                if (p.isTransparent) glassCnt++;
                if (p.hasActiveLeak) leakCnt++;
            }
            sb.AppendLine($"  Total Monitored Pipe Segments : {TransparentPipeController.AllPipes.Count}");
            sb.AppendLine($"  Fluid Lines                   : Crude Oil ({crudeCnt}) | Petrol ({petrolCnt}) | Marine Fuel ({fuelCnt})");
            sb.AppendLine($"  Glass Cutaway Mode Enabled    : {glassCnt} / {TransparentPipeController.AllPipes.Count}");
            sb.AppendLine($"  Pipe Segments Flagged Leaking : {leakCnt}");
            sb.AppendLine();

            sb.AppendLine("[5] RECOMMENDED CORRECTIVE ENGINEERING ACTIONS");
            if (dt != null && (dt.blockageActive || dt.leakActive || dt.corrosionActive || dt.crateObstacleActive))
            {
                if (dt.leakActive) sb.AppendLine("  1. Immediately close Valve V-101 to 0% to isolate pressurized trestle leak & deploy spill boom.");
                if (dt.blockageActive) sb.AppendLine("  2. Schedule pigging / thermal flush on Crude Oil Line A to clear 65% wax/sludge plug.");
                if (dt.corrosionActive) sb.AppendLine("  3. Perform ultrasonic thickness testing & install composite wrap sleeve over corroded zone.");
                if (dt.crateObstacleActive) sb.AppendLine("  4. Lift dropped steel cargo obstacle off trestle and verify flange alignment stress.");
            }
            else
            {
                sb.AppendLine("  • All valves, storage tanks, IoT sensors, and fluid pipelines are operating nominally.");
                sb.AppendLine("  • Continue automated Digital Twin predictive monitoring & periodic ultrasonic inspection.");
            }
            sb.AppendLine();

            sb.AppendLine("[6] REAL-TIME INDUSTRIAL APPLICATIONS");
            sb.AppendLine("  • Offshore tanker-to-terminal offloading jetties (marine spill prevention)");
            sb.AppendLine("  • Refinery tank-farm manifold automation & continuous valve health diagnostics");
            sb.AppendLine("  • Cross-country crude/petrol/fuel trunklines (wax plug & impact early detection)");
            sb.AppendLine("  • Predictive maintenance scheduling driven by Remaining Useful Life (RUL)");
            sb.AppendLine("========================================================================");

            lastReportText = sb.ToString();

            // Write .txt and .md report documents into <ProjectRoot>/Reports/
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string reportsDir = Path.Combine(projectRoot, "Reports");
                Directory.CreateDirectory(reportsDir);
                lastTxtPath = Path.Combine(reportsDir, $"NexaFlow_Process_Report_{stamp}.txt");
                lastMdPath  = Path.Combine(reportsDir, $"NexaFlow_Process_Report_{stamp}.md");
                File.WriteAllText(lastTxtPath, lastReportText, Encoding.UTF8);
                File.WriteAllText(lastMdPath, "```text\n" + lastReportText + "\n```\n", Encoding.UTF8);
                toastMsg = $"Saved: Reports/NexaFlow_{stamp}.txt";
                toastTimer = 4.5f;
            }
            catch (Exception ex)
            {
                toastMsg = $"Report save error: {ex.Message}";
                toastTimer = 4.5f;
            }

            showModal = true;
            modalOpenTime = Time.unscaledTime;
            scrollPos = Vector2.zero;
        }

        private static void AppendValveSection(StringBuilder sb, string header, PipelineValveController[] valves)
        {
            sb.AppendLine($"  --- {header} ---");
            if (valves == null || valves.Length == 0)
            {
                sb.AppendLine("    (No valves registered)");
                return;
            }
            foreach (var v in valves)
            {
                if (v == null) continue;
                string st = v.openingPercent <= 2 ? "CLOSED" : (v.openingPercent < 85 ? "THROTTLED" : "OPEN");
                sb.AppendLine($"    • {v.valveId,-6} | {v.lineLabel,-20} | {st,-9} {v.openingPercent,3}% | Up: {v.LiveUpstreamPsi,5:F0} PSI | Flow: {v.LiveFlowRateBblHr,5:N0} BBL/h");
            }
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            bgTex      = MakeTex(new Color(0.04f, 0.08f, 0.14f, 0.94f));
            accentTex  = MakeTex(new Color(0.14f, 0.72f, 0.98f, 1.0f));
            shimmerTex = MakeTex(new Color(0.75f, 0.94f, 1.00f, 0.65f));
            btnTex     = MakeTex(new Color(0.12f, 0.25f, 0.40f, 0.96f));

            cardStyle = new GUIStyle(GUI.skin.box) { normal = { background = bgTex }, padding = new RectOffset(16, 16, 12, 12) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.42f, 0.88f, 1.0f) } };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = false, normal = { textColor = new Color(0.88f, 0.93f, 0.97f) } };
            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { background = btnTex, textColor = Color.white },
                hover  = { background = accentTex, textColor = Color.black },
                active = { background = accentTex, textColor = Color.black }
            };
            btnAccentStyle = new GUIStyle(btnStyle) { normal = { background = MakeTex(new Color(0.95f, 0.48f, 0.12f, 0.96f)), textColor = Color.white } };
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
            EnsureStyles();
            if (!showModal) return;

            float elapsed = Time.unscaledTime - modalOpenTime;
            float fade = Mathf.Clamp01(elapsed * 5.0f);
            float slideY = Mathf.Lerp(26f, 0f, Mathf.SmoothStep(0f, 1f, fade));

            float w = Mathf.Min(780f, Screen.width - 64f);
            float h = Mathf.Min(540f, Screen.height - 64f);
            Rect r = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f + slideY, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);

            GUI.Box(r, GUIContent.none, cardStyle);
            UIAnimations.DrawAnimatedShimmerBar(new Rect(r.x, r.y, r.width, 4f), accentTex, shimmerTex, 0.55f);

            GUI.Label(new Rect(r.x + 16, r.y + 10, w - 120, 15), "NEXAFLOW  •  AUTOMATED PROCESS & FAULT REPORT DOCUMENT", badgeStyle);
            GUI.Label(new Rect(r.x + 16, r.y + 24, w - 120, 22), "Full System Digital Twin Engineering Report", titleStyle);
            if (GUI.Button(new Rect(r.x + w - 42, r.y + 12, 28, 26), "X", btnStyle))
            {
                showModal = false;
                GUI.color = prev;
                return;
            }

            Rect viewRect = new Rect(r.x + 14, r.y + 52, w - 28, h - 102);
            string animatedText = UIAnimations.Typewriter(lastReportText, elapsed, 4200f);
            float contentH = Mathf.Max(viewRect.height, bodyStyle.CalcHeight(new GUIContent(lastReportText), viewRect.width - 24) + 18);
            scrollPos = GUI.BeginScrollView(viewRect, scrollPos, new Rect(0, 0, viewRect.width - 22, contentH));
            GUI.Label(new Rect(6, 4, viewRect.width - 32, contentH), animatedText, bodyStyle);
            GUI.EndScrollView();

            float by = r.y + h - 40f;
            if (GUI.Button(new Rect(r.x + 16, by, 140, 28), "REGENERATE", btnAccentStyle))
                GenerateAndOpenReport();
            if (GUI.Button(new Rect(r.x + 164, by, 128, 28), "COPY TEXT", btnStyle))
            {
                GUIUtility.systemCopyBuffer = lastReportText;
                toastMsg = "Copied full report to clipboard!";
                toastTimer = 3.0f;
            }
            if (GUI.Button(new Rect(r.x + 300, by, 146, 28), "OPEN REPORTS", btnStyle))
            {
                if (!string.IsNullOrEmpty(lastTxtPath))
                    Application.OpenURL("file:///" + Path.GetDirectoryName(lastTxtPath).Replace("\\", "/"));
            }
            if (GUI.Button(new Rect(r.x + w - 116, by, 100, 28), "CLOSE [ESC]", btnStyle))
                showModal = false;

            if (toastTimer > 0f && !string.IsNullOrEmpty(toastMsg))
            {
                GUI.Label(new Rect(r.x + 458, by + 6, w - 580, 20), toastMsg, badgeStyle);
            }

            GUI.color = prev;
        }
    }
}
