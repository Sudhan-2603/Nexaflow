using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    /// <summary>
    /// Lets the user click ANY 3D part of the Oil Tanker, Terminals, Valves, Transparent Pipes,
    /// Storage Tanks, Loading Arms, Obstacles, or Buoys to highlight it and inspect full technical
    /// details inside an animated, frosted-glass card over a blurred 3D background.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class PartInspectorUI : MonoBehaviour
    {
        public static PartInspectorUI Instance { get; private set; }

        public OrbitCameraController camController;
        public InspectablePart selectedPart;

        private Vector2 pointerDownPos;
        private bool pointerWasDown;
        private float selectOpenTime;
        private bool stylesReady;

        private GUIStyle cardStyle;
        private GUIStyle titleStyle;
        private GUIStyle badgeStyle;
        private GUIStyle bodyStyle;
        private GUIStyle statusStyle;
        private GUIStyle btnStyle;
        private GUIStyle btnActiveStyle;
        private Texture2D bgTex;
        private Texture2D accentTex;
        private Texture2D shimmerTex;
        private Texture2D greenTex;
        private Texture2D redTex;
        private Texture2D btnTex;

        private static bool allPipesTransparent = true;
        public static bool ArePipesTransparent => allPipesTransparent;

        private void Awake()
        {
            Instance = this;
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            bgTex      = MakeTex(new Color(0.04f, 0.08f, 0.14f, 0.90f));
            accentTex  = MakeTex(new Color(0.95f, 0.50f, 0.12f, 1.0f));
            shimmerTex = MakeTex(new Color(1.00f, 0.88f, 0.58f, 0.72f));
            greenTex   = MakeTex(new Color(0.12f, 0.62f, 0.30f, 0.96f));
            redTex     = MakeTex(new Color(0.76f, 0.18f, 0.14f, 0.96f));
            btnTex     = MakeTex(new Color(0.12f, 0.24f, 0.38f, 0.94f));

            cardStyle = new GUIStyle(GUI.skin.box) { normal = { background = bgTex }, padding = new RectOffset(14, 14, 10, 10) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Color.white } };
            badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1.0f, 0.72f, 0.26f) } };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = new Color(0.84f, 0.89f, 0.94f) } };
            statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.42f, 0.96f, 0.68f) } };
            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { background = btnTex, textColor = Color.white },
                hover  = { background = accentTex, textColor = Color.white },
                active = { background = accentTex, textColor = Color.white }
            };
            btnActiveStyle = new GUIStyle(btnStyle) { normal = { background = accentTex, textColor = Color.white } };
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
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) SelectPart(null);
                if (kb.tKey.wasPressedThisFrame) ToggleAllPipesTransparent();
                if (selectedPart != null && selectedPart.linkedValve != null)
                {
                    if (kb.vKey.wasPressedThisFrame) selectedPart.linkedValve.ToggleValve();
                    if (kb.qKey.wasPressedThisFrame) selectedPart.linkedValve.NudgeOpening(-0.10f);
                    if (kb.rKey.wasPressedThisFrame) selectedPart.linkedValve.NudgeOpening(0.10f);
                }
            }

            var rep = ProcessReportGenerator.Instance;
            if (rep != null && rep.showModal) return;

            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame)
            {
                pointerDownPos = mouse.position.ReadValue();
                pointerWasDown = true;
            }
            if (mouse.leftButton.wasReleasedThisFrame && pointerWasDown)
            {
                pointerWasDown = false;
                Vector2 upPos = mouse.position.ReadValue();
                if (Vector2.Distance(pointerDownPos, upPos) < 7f && !IsPointerOverUI(upPos))
                    TryPickPart(upPos);
            }
        }

        private bool IsPointerOverUI(Vector2 screenPosBottomLeft)
        {
            float guiY = Screen.height - screenPosBottomLeft.y;
            float x = screenPosBottomLeft.x;
            if (new Rect(12, 12, 272, 108).Contains(new Vector2(x, guiY))) return true;
            var dt = DigitalTwinMonitor.Instance;
            if (dt != null && dt.showPanel && new Rect(12, 122, 290, 356).Contains(new Vector2(x, guiY))) return true;
            if (new Rect(Screen.width - 232, 12, 220, 128).Contains(new Vector2(x, guiY))) return true;
            if (new Rect(Screen.width * 0.5f - 280, 10, 560, 40).Contains(new Vector2(x, guiY))) return true;
            if (new Rect(12, Screen.height - 46, 480, 36).Contains(new Vector2(x, guiY))) return true;
            if (selectedPart != null && new Rect(Screen.width - 376, Screen.height - 306, 364, 258).Contains(new Vector2(x, guiY))) return true;
            return false;
        }

        private void TryPickPart(Vector2 screenPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 520f))
            {
                InspectablePart part = hit.collider.GetComponentInParent<InspectablePart>();
                SelectPart(part);
            }
            else
            {
                SelectPart(null);
            }
        }

        public void SelectPart(InspectablePart part)
        {
            if (selectedPart != null && selectedPart != part)
                selectedPart.SetSelected(false);
            if (selectedPart != part)
                selectOpenTime = Time.unscaledTime;
            selectedPart = part;
            if (selectedPart != null)
                selectedPart.SetSelected(true);
        }

        public void ToggleAllPipesTransparent()
        {
            allPipesTransparent = !allPipesTransparent;
            TransparentPipeController.SetAllTransparent(allPipesTransparent);
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (selectedPart == null) return;

            float elapsed = Time.unscaledTime - selectOpenTime;
            float fade = Mathf.Clamp01(elapsed * 5.2f);
            float slideX = Mathf.Lerp(24f, 0f, Mathf.SmoothStep(0f, 1f, fade));

            float w = 360f;
            float h = selectedPart.linkedValve != null ? 256f : (selectedPart.linkedPipe != null ? 214f : 182f);
            Rect r = new Rect(Screen.width - w - 14f + slideX, Screen.height - h - 50f, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);

            GUI.Box(r, GUIContent.none, cardStyle);
            UIAnimations.DrawAnimatedShimmerBar(new Rect(r.x, r.y, r.width, 3.5f), accentTex, shimmerTex, 0.85f);

            badgeStyle.normal.textColor = UIAnimations.PulseColor(new Color(1.0f, 0.72f, 0.24f), new Color(1.0f, 0.90f, 0.56f), 2.8f);
            GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 48, 16), selectedPart.category.ToUpper(), badgeStyle);
            if (GUI.Button(new Rect(r.x + r.width - 32, r.y + 6, 24, 22), "X", btnStyle))
            {
                SelectPart(null);
                GUI.color = prev;
                return;
            }
            string animTitle = UIAnimations.Typewriter(selectedPart.partName, elapsed, 95f);
            string animDesc  = UIAnimations.Typewriter(selectedPart.description, Mathf.Max(0f, elapsed - 0.10f), 115f);
            string animSpecs = UIAnimations.Typewriter(selectedPart.specs, Mathf.Max(0f, elapsed - 0.22f), 130f);

            GUI.Label(new Rect(r.x + 12, r.y + 23, r.width - 24, 34), animTitle, titleStyle);
            GUI.Label(new Rect(r.x + 12, r.y + 56, r.width - 24, 42), animDesc, bodyStyle);
            GUI.Label(new Rect(r.x + 12, r.y + 99, r.width - 24, 34), animSpecs, bodyStyle);

            string live = selectedPart.GetLiveStatus();
            if (!string.IsNullOrEmpty(live))
            {
                GUI.Label(new Rect(r.x + 12, r.y + 134, r.width - 24, 34), live, statusStyle);
            }

            float btnY = r.y + h - 34f;
            if (selectedPart.linkedValve != null)
            {
                var v = selectedPart.linkedValve;
                float sy = r.y + 170f;
                GUI.Label(new Rect(r.x + 12, sy, 134, 18), $"MANUAL: {v.openingPercent}% OPEN", badgeStyle);
                float next = GUI.HorizontalSlider(new Rect(r.x + 148, sy + 4, 198, 14), v.targetOpening, 0f, 1f);
                if (Mathf.Abs(next - v.targetOpening) > 0.001f) v.SetOpening(next);

                float stepY = sy + 22f;
                if (GUI.Button(new Rect(r.x + 12, stepY, 64, 22), "0% SHUT", new GUIStyle(btnStyle) { normal = { background = redTex, textColor = Color.white } }))
                    v.SetOpening(0f);
                if (GUI.Button(new Rect(r.x + 79, stepY, 62, 22), "-10% Q", btnStyle))
                    v.NudgeOpening(-0.10f);
                if (GUI.Button(new Rect(r.x + 144, stepY, 44, 22), "50%", btnStyle))
                    v.SetOpening(0.5f);
                if (GUI.Button(new Rect(r.x + 191, stepY, 62, 22), "+10% R", btnStyle))
                    v.NudgeOpening(0.10f);
                if (GUI.Button(new Rect(r.x + 256, stepY, 92, 22), "100% OPEN", new GUIStyle(btnStyle) { normal = { background = greenTex, textColor = Color.white } }))
                    v.SetOpening(1f);

                bool open = v.isOpen;
                GUIStyle vStyle = new GUIStyle(btnStyle) { normal = { background = open ? redTex : greenTex, textColor = Color.white } };
                if (GUI.Button(new Rect(r.x + 12, btnY, 194, 26), open ? "CLOSE FULLY [V]" : "OPEN FULLY [V]", vStyle))
                    v.ToggleValve();
                if (GUI.Button(new Rect(r.x + 214, btnY, 134, 26), "FOCUS", btnStyle) && camController != null)
                    camController.FocusPoint(selectedPart.transform.position, 11f);
            }
            else if (selectedPart.linkedPipe != null)
            {
                bool tr = selectedPart.linkedPipe.isTransparent;
                if (GUI.Button(new Rect(r.x + 12, btnY, 194, 26), tr ? "MAKE OPAQUE [T]" : "TRANSPARENT [T]", tr ? btnActiveStyle : btnStyle))
                    selectedPart.linkedPipe.ToggleTransparent();
                if (GUI.Button(new Rect(r.x + 214, btnY, 134, 26), "FOCUS", btnStyle) && camController != null)
                    camController.FocusPoint(selectedPart.transform.position, 18f);
            }
            else
            {
                if (GUI.Button(new Rect(r.x + 12, btnY, 164, 26), "FOCUS VIEW", btnStyle) && camController != null)
                    camController.FocusPoint(selectedPart.transform.position, selectedPart.isShipHull ? 48f : (selectedPart.isCargoTank ? 36f : 22f));
                if (GUI.Button(new Rect(r.x + 184, btnY, 164, 26), "GLASS PIPES [T]", allPipesTransparent ? btnActiveStyle : btnStyle))
                    ToggleAllPipesTransparent();
            }

            GUI.color = prev;
        }
    }
}
