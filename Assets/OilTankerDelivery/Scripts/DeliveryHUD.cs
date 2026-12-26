using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    /// <summary>
    /// Compact edge-hugging frosted-glass landscape HUD with animated shimmer headers,
    /// prominent top-side REPORT generation button, and [H] hide/show toggle.
    /// </summary>
    public class DeliveryHUD : MonoBehaviour
    {
        public OilCargoDeliveryManager manager;
        public OilTankerController tanker;
        public OrbitCameraController camController;
        public bool showHUD = true;

        private GUIStyle cardStyle;
        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle statusStyle;
        private GUIStyle buttonStyle;
        private GUIStyle buttonActiveStyle;
        private GUIStyle reportBtnStyle;
        private Texture2D darkTex;
        private Texture2D accentTex;
        private Texture2D shimmerTex;
        private Texture2D barBgTex;
        private Texture2D oilFillTex;
        private Texture2D btnTex;
        private Texture2D btnActiveTex;
        private Texture2D reportTex;
        private bool stylesReady;

        private void EnsureStyles()
        {
            if (stylesReady) return;
            darkTex      = MakeTex(new Color(0.04f, 0.08f, 0.13f, 0.84f));
            accentTex    = MakeTex(new Color(0.95f, 0.48f, 0.12f, 1.0f));
            shimmerTex   = MakeTex(new Color(1.00f, 0.88f, 0.58f, 0.72f));
            barBgTex     = MakeTex(new Color(0.14f, 0.20f, 0.28f, 0.92f));
            oilFillTex   = MakeTex(new Color(0.96f, 0.62f, 0.14f, 1.0f));
            btnTex       = MakeTex(new Color(0.11f, 0.22f, 0.34f, 0.90f));
            btnActiveTex = MakeTex(new Color(0.92f, 0.44f, 0.10f, 0.96f));
            reportTex    = MakeTex(new Color(0.10f, 0.56f, 0.46f, 0.96f));

            cardStyle = new GUIStyle(GUI.skin.box) { normal = { background = darkTex }, padding = new RectOffset(10, 10, 8, 8) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.97f, 0.98f, 1.0f) } };
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, normal = { textColor = new Color(0.72f, 0.80f, 0.88f) } };
            valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.98f, 0.78f, 0.32f) } };
            statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { textColor = Color.white } };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                normal = { background = btnTex, textColor = Color.white },
                hover  = { background = btnActiveTex, textColor = Color.white },
                active = { background = btnActiveTex, textColor = Color.white }
            };
            buttonActiveStyle = new GUIStyle(buttonStyle) { normal = { background = btnActiveTex, textColor = Color.white } };
            reportBtnStyle = new GUIStyle(buttonStyle) { normal = { background = reportTex, textColor = Color.white } };
            stylesReady = true;
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
                showHUD = !showHUD;
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (!showHUD)
            {
                if (GUI.Button(new Rect(12, 12, 108, 24), "SHOW HUD [H]", buttonStyle))
                    showHUD = true;
                return;
            }

            if (manager == null) manager = OilCargoDeliveryManager.Instance;
            if (manager == null) return;
            if (tanker == null) tanker = manager.tanker;

            // TOP-LEFT: Compact Ship & Cargo Card
            Rect cargoRect = new Rect(12, 12, 272, 106);
            GUI.Box(cargoRect, GUIContent.none, cardStyle);
            UIAnimations.DrawAnimatedShimmerBar(new Rect(12, 12, 272, 3), accentTex, shimmerTex, 0.65f);
            GUI.Label(new Rect(22, 19, 250, 18), "PETRO TITAN  •  NEXAFLOW", titleStyle);
            GUI.Label(new Rect(22, 39, 150, 16), $"CARGO ({Mathf.RoundToInt(manager.FillNormalized * 100f)}%)", labelStyle);
            GUI.Label(new Rect(168, 38, 108, 16), $"{manager.currentOilBarrels:N0} BBL", valueStyle);
            GUI.DrawTexture(new Rect(22, 56, 250, 11), barBgTex);
            GUI.DrawTexture(new Rect(22, 56, 250 * manager.FillNormalized, 11), oilFillTex);
            float speedKnots = tanker != null ? Mathf.Abs(tanker.currentSpeed) * 1.9438f : 0f;
            GUI.Label(new Rect(22, 72, 115, 16), $"SPD: {speedKnots:F1} KT", labelStyle);
            GUI.Label(new Rect(138, 72, 134, 16), $"DELIVERIES: {manager.deliveriesCompleted}", labelStyle);
            GUI.Label(new Rect(22, 89, 250, 18), $"REVENUE: ${manager.totalRevenueUSD:N0}", valueStyle);

            // TOP-CENTER: Status Strip + Prominent GENERATE REPORT Button
            float centerAvail = Screen.width - 548f;
            if (centerAvail > 340f)
            {
                float repW = 128f;
                float statW = Mathf.Min(440f, centerAvail - repW - 12f);
                float totalW = statW + repW + 8f;
                float startX = Screen.width * 0.5f - totalW * 0.5f;

                Rect statusRect = new Rect(startX, 12, statW, 30);
                GUI.Box(statusRect, GUIContent.none, cardStyle);
                statusStyle.normal.textColor = UIAnimations.PulseColor(Color.white, new Color(0.75f, 0.94f, 1.0f), 2.2f);
                GUI.Label(statusRect, manager.statusBanner, statusStyle);

                if (GUI.Button(new Rect(startX + statW + 8f, 12, repW, 30), "[DOC] REPORT [P]", reportBtnStyle))
                {
                    var rep = ProcessReportGenerator.Instance;
                    if (rep != null) rep.GenerateAndOpenReport();
                }
            }
            else
            {
                if (GUI.Button(new Rect(Screen.width * 0.5f - 66f, 12, 132f, 30), "[DOC] REPORT [P]", reportBtnStyle))
                {
                    var rep = ProcessReportGenerator.Instance;
                    if (rep != null) rep.GenerateAndOpenReport();
                }
            }

            // TOP-RIGHT: Compact Controls
            Rect ctrlRect = new Rect(Screen.width - 232, 12, 220, 128);
            GUI.Box(ctrlRect, GUIContent.none, cardStyle);
            UIAnimations.DrawAnimatedShimmerBar(new Rect(Screen.width - 232, 12, 220, 3), accentTex, shimmerTex, 0.65f);

            if (GUI.Button(new Rect(Screen.width - 222, 20, 200, 24),
                manager.autoLoopDemo ? "■ STOP AUTO-DELIVER [G]" : "▶ AUTO-DELIVER [G]",
                manager.autoLoopDemo ? buttonActiveStyle : buttonStyle))
                manager.ToggleAutoDelivery();
            if (GUI.Button(new Rect(Screen.width - 222, 48, 200, 24),
                PartInspectorUI.ArePipesTransparent ? "GLASS PIPES: ON [T]" : "GLASS PIPES: OFF [T]",
                PartInspectorUI.ArePipesTransparent ? buttonActiveStyle : buttonStyle))
            {
                var insp = GetComponent<PartInspectorUI>();
                if (insp != null) insp.ToggleAllPipesTransparent();
                else TransparentPipeController.SetAllTransparent(!PartInspectorUI.ArePipesTransparent);
            }
            if (GUI.Button(new Rect(Screen.width - 222, 76, 98, 24), "LOAD/DEL [E]", buttonStyle))
                manager.TriggerLoadOrUnloadAction();
            if (GUI.Button(new Rect(Screen.width - 120, 76, 98, 24), "HIDE [H]", buttonStyle))
                showHUD = false;
            if (GUI.Button(new Rect(Screen.width - 222, 104, 98, 24), "→ REFINERY", buttonStyle))
                manager.SailToRefinery();
            if (GUI.Button(new Rect(Screen.width - 120, 104, 98, 24), "→ PORT B", buttonStyle))
                manager.SailToDeliveryPort();

            // BOTTOM-LEFT: Landscape Camera Views
            if (camController != null)
            {
                Rect camRect = new Rect(12, Screen.height - 44, 480, 32);
                GUI.Box(camRect, GUIContent.none, cardStyle);
                string[] labels = { "1 HERO", "2 VALVES", "3 MANIFOLD", "4 CHASE", "5 HARBOR" };
                for (int i = 0; i < 5; i++)
                {
                    bool isAct = (int)camController.activePreset == i;
                    if (GUI.Button(new Rect(18 + i * 94, Screen.height - 39, 90, 22), labels[i],
                        isAct ? buttonActiveStyle : buttonStyle))
                        camController.ApplyPreset((CameraPreset)i);
                }
            }

            // BOTTOM-RIGHT: Compact Legend
            Rect hintRect = new Rect(Screen.width - 356, Screen.height - 40, 344, 28);
            GUI.Box(hintRect, GUIContent.none, cardStyle);
            statusStyle.normal.textColor = new Color(0.84f, 0.90f, 0.96f);
            GUI.Label(hintRect, "Click Part: Info  •  P: Report  •  F: AI  •  T: Pipes", statusStyle);
        }
    }
}
