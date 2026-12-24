using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Crisp, sleek maritime HUD rendered via IMGUI (zero font/Canvas asset dependency issues).
    /// Displays PETRO TITAN cargo oil level, delivery earnings, ship telemetry,
    /// camera presets, and interactive Load / Auto-Deliver controls.
    /// </summary>
    public class DeliveryHUD : MonoBehaviour
    {
        public OilCargoDeliveryManager manager;
        public OilTankerController tanker;
        public OrbitCameraController camController;

        private GUIStyle cardStyle;
        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle statusStyle;
        private GUIStyle buttonStyle;
        private GUIStyle buttonActiveStyle;
        private Texture2D darkTex;
        private Texture2D accentTex;
        private Texture2D barBgTex;
        private Texture2D oilFillTex;
        private Texture2D btnTex;
        private Texture2D btnActiveTex;
        private bool stylesReady;

        private void EnsureStyles()
        {
            if (stylesReady) return;
            darkTex      = MakeTex(new Color(0.05f, 0.09f, 0.14f, 0.82f));
            accentTex    = MakeTex(new Color(0.95f, 0.45f, 0.12f, 1.0f));
            barBgTex     = MakeTex(new Color(0.14f, 0.20f, 0.28f, 0.95f));
            oilFillTex   = MakeTex(new Color(0.96f, 0.62f, 0.14f, 1.0f));
            btnTex       = MakeTex(new Color(0.11f, 0.22f, 0.34f, 0.92f));
            btnActiveTex = MakeTex(new Color(0.92f, 0.44f, 0.10f, 0.96f));

            cardStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = darkTex },
                padding = new RectOffset(14, 14, 10, 10),
                border = new RectOffset(4, 4, 4, 4)
            };
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.97f, 0.98f, 1.0f) }
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.70f, 0.78f, 0.86f) }
            };
            valueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.98f, 0.78f, 0.32f) }
            };
            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { background = btnTex, textColor = Color.white },
                hover  = { background = btnActiveTex, textColor = Color.white },
                active = { background = btnActiveTex, textColor = Color.white },
                margin = new RectOffset(3, 3, 2, 2)
            };
            buttonActiveStyle = new GUIStyle(buttonStyle)
            {
                normal = { background = btnActiveTex, textColor = Color.white }
            };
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
            if (manager == null) manager = OilCargoDeliveryManager.Instance;
            if (manager == null) return;
            if (tanker == null) tanker = manager.tanker;

            // TOP-LEFT: Cargo & Telemetry Card
            Rect cargoRect = new Rect(16, 16, 305, 138);
            GUI.Box(cargoRect, GUIContent.none, cardStyle);
            GUI.DrawTexture(new Rect(16, 16, 305, 3), accentTex);

            GUI.Label(new Rect(30, 26, 280, 22), "PETRO TITAN  •  OIL TANKER", titleStyle);
            GUI.Label(new Rect(30, 48, 220, 18), $"OIL CARGO  ({Mathf.RoundToInt(manager.FillNormalized * 100f)}% FULL)", labelStyle);
            GUI.Label(new Rect(190, 47, 120, 18), $"{manager.currentOilBarrels:N0} / {manager.cargoCapacityBarrels:N0} BBL", valueStyle);

            // Oil level progress bar
            Rect bgBar = new Rect(30, 68, 275, 14);
            GUI.DrawTexture(bgBar, barBgTex);
            GUI.DrawTexture(new Rect(30, 68, 275 * manager.FillNormalized, 14), oilFillTex);

            float speedKnots = tanker != null ? Mathf.Abs(tanker.currentSpeed) * 1.9438f : 0f;
            GUI.Label(new Rect(30, 90, 130, 18), $"SPEED: {speedKnots:F1} KT", labelStyle);
            GUI.Label(new Rect(165, 90, 145, 18), $"DELIVERIES: {manager.deliveriesCompleted}", labelStyle);
            GUI.Label(new Rect(30, 112, 275, 22), $"REVENUE: ${manager.totalRevenueUSD:N0}  |  {manager.totalDeliveredBarrels:N0} BBL", valueStyle);

            // TOP-CENTER: Live Status Banner
            Rect statusRect = new Rect(Screen.width * 0.5f - 230, 16, 460, 34);
            GUI.Box(statusRect, GUIContent.none, cardStyle);
            GUI.Label(statusRect, manager.statusBanner, statusStyle);

            // TOP-RIGHT: Action Controls
            Rect ctrlRect = new Rect(Screen.width - 252, 16, 236, 138);
            GUI.Box(ctrlRect, GUIContent.none, cardStyle);
            GUI.DrawTexture(new Rect(Screen.width - 252, 16, 236, 3), accentTex);
            GUI.Label(new Rect(Screen.width - 238, 24, 210, 20), "CARGO DELIVERY CONTROLS", labelStyle);

            if (GUI.Button(new Rect(Screen.width - 238, 46, 208, 26),
                manager.autoLoopDemo ? "■ STOP AUTO-DELIVER [G]" : "▶ AUTO-DELIVER LOOP [G]",
                manager.autoLoopDemo ? buttonActiveStyle : buttonStyle))
            {
                manager.ToggleAutoDelivery();
            }

            if (GUI.Button(new Rect(Screen.width - 238, 76, 208, 26), "LOAD / UNLOAD OIL [E]", buttonStyle))
            {
                manager.TriggerLoadOrUnloadAction();
            }

            if (GUI.Button(new Rect(Screen.width - 238, 106, 102, 26), "→ REFINERY", buttonStyle))
            {
                manager.SailToRefinery();
            }
            if (GUI.Button(new Rect(Screen.width - 132, 106, 102, 26), "→ PORT B", buttonStyle))
            {
                manager.SailToDeliveryPort();
            }

            // BOTTOM-LEFT: Camera Presets
            if (camController != null)
            {
                Rect camRect = new Rect(16, Screen.height - 56, 410, 40);
                GUI.Box(camRect, GUIContent.none, cardStyle);
                string[] labels = { "1 HERO", "2 CHASE", "3 MANIFOLD", "4 HARBOR" };
                for (int i = 0; i < 4; i++)
                {
                    bool isAct = (int)camController.activePreset == i;
                    if (GUI.Button(new Rect(24 + i * 98, Screen.height - 48, 92, 24), labels[i],
                        isAct ? buttonActiveStyle : buttonStyle))
                    {
                        camController.ApplyPreset((CameraPreset)i);
                    }
                }
            }

            // BOTTOM-RIGHT: Compact Key Legend
            Rect hintRect = new Rect(Screen.width - 332, Screen.height - 52, 316, 36);
            GUI.Box(hintRect, GUIContent.none, cardStyle);
            GUI.Label(hintRect, "WASD / Arrows: Sail  •  Drag: Orbit  •  Scroll: Zoom", statusStyle);
        }
    }
}
