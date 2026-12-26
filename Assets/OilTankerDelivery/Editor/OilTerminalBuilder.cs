#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OilTankerDelivery.Editor
{
    [InitializeOnLoad]
    public static class OilTerminalBuilder
    {
        private const string RootDir       = "Assets/OilTankerDelivery";
        private const string ModelsDir     = RootDir + "/Models";
        private const string TexDir        = RootDir + "/Textures";
        private const string MatsDir       = RootDir + "/Materials";
        private const string PrefabsDir    = RootDir + "/Prefabs";
        private const string ScenesDir     = RootDir + "/Scenes";
        private const string ScenePath     = ScenesDir + "/OilTankerDeliveryScene.unity";
        private const string RebuildMarker = RootDir + "/Editor/.rebuild_requested";

        static OilTerminalBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfNeeded;
        }

        private static void AutoBuildIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool marker = File.Exists(RebuildMarker);
            bool missingScene = !File.Exists(ScenePath);
            if (!marker && !missingScene) return;

            if (marker)
            {
                File.Delete(RebuildMarker);
            }

            // Ensure required FBX files exist before running
            if (!File.Exists(ModelsDir + "/OilTankerShip.fbx") ||
                !File.Exists(ModelsDir + "/OilTerminalJetty.fbx"))
            {
                return;
            }

            BuildAll();
        }

        [MenuItem("Tools/Oil Tanker 3D/Build & Open Oil Tanker Scene", false, 1)]
        public static void BuildAll()
        {
            EnsureFolders();
            ConfigureTexturesAndModels();
            var mats = BuildUrpMaterials();
            BumpShadowDistance();

            // Create clean new scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Enforce Landscape-only orientation for clean widescreen 3D ship & harbor showcase
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            SetupLightingAndEnvironment();
            SetupPostProcessing();
            var waterSurface = CreateOcean();
            CreateCoastalIslands(mats);

            // Terminal A — Refinery Load Dock (berth face at x = +12, facing West -X)
            GameObject termA = CreateTerminalInstance("RefineryTerminal_A", new Vector3(12f, 0f, 0f), 0f, false, mats);
            ReplaceTerminalTanksWithReferenceModel(termA, false, mats);
            var armsA = termA.AddComponent<LoadingArmAnimator>();
            armsA.flowColor = new Color(1.0f, 0.62f, 0.12f, 1f);
            armsA.flowDirection = 1f;
            AttachFlowTubes(termA, armsA, mats["oilFlowAmber"], false);
            SetupTerminalValvesPipesAndInspection(termA, false, mats);

            // Terminal B — Port Oil Delivery Depot (berth face at x = -56, rotated 180 -> facing East +X)
            GameObject termB = CreateTerminalInstance("DeliveryPortTerminal_B", new Vector3(-56f, 0f, 148f), 180f, true, mats);
            ReplaceTerminalTanksWithReferenceModel(termB, true, mats);
            var armsB = termB.AddComponent<LoadingArmAnimator>();
            armsB.flowColor = new Color(0.16f, 0.94f, 0.56f, 1f);
            armsB.flowDirection = -1f;
            AttachFlowTubes(termB, armsB, mats["oilFlowEmerald"], true);
            SetupTerminalValvesPipesAndInspection(termB, true, mats);

            // Berth Markers & subtle translucent Zone Rings on water
            GameObject berthA = new GameObject("BerthMarker_RefineryA");
            berthA.transform.position = new Vector3(5.2f, 0f, 0f);
            berthA.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            var ringA = CreateZoneRing("ZoneRing_RefineryA", new Vector3(5.2f, 0.22f, 0f), 10.6f, mats["zoneAmber"]);

            GameObject berthB = new GameObject("BerthMarker_DeliveryPortB");
            berthB.transform.position = new Vector3(-49.2f, 0f, 148f);
            berthB.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var ringB = CreateZoneRing("ZoneRing_DeliveryPortB", new Vector3(-49.2f, 0.22f, 148f), 10.6f, mats["zoneEmerald"]);

            // PETRO TITAN Oil Tanker Ship docked beside Refinery A
            GameObject tanker = CreateOilTankerInstance(new Vector3(5.2f, 0f, 0f), 0f, mats);
            SetupShipInspectionAndPipes(tanker, mats);
            var controller = tanker.GetComponent<OilTankerController>();
            var buoyancy = tanker.GetComponent<BuoyancyFloat>();

            // Channel Navigation Buoys guiding the fairway between Refinery A and Port Depot B
            CreateChannelBuoy("Buoy_Red_1",   new Vector3(-12f, 0f,  42f), true,  mats);
            CreateChannelBuoy("Buoy_Green_1", new Vector3(-28f, 0f,  48f), false, mats);
            CreateChannelBuoy("Buoy_Red_2",   new Vector3(-22f, 0f,  86f), true,  mats);
            CreateChannelBuoy("Buoy_Green_2", new Vector3(-38f, 0f,  92f), false, mats);
            CreateChannelBuoy("Buoy_Red_3",   new Vector3(-34f, 0f, 126f), true,  mats);
            CreateChannelBuoy("Buoy_Green_3", new Vector3(-52f, 0f, 122f), false, mats);

            // Extra Oil Drum Pallets & ISO Tank Containers staged on terminals
            PlaceProp("OilDrumPallet", new Vector3(17.5f, 3.4f, -8.5f), 18f, mats, termA.transform);
            PlaceProp("OilDrumPallet", new Vector3(19.2f, 3.4f, -6.8f), -12f, mats, termA.transform);
            PlaceProp("OilDrumPallet", new Vector3(48.0f, 3.4f, -18.5f), 32f, mats, termA.transform);
            PlaceProp("OilDrumPallet", new Vector3(-61.5f, 3.4f, 156.0f), 14f, mats, termB.transform);
            PlaceProp("OilDrumPallet", new Vector3(-63.2f, 3.4f, 158.0f), -24f, mats, termB.transform);
            PlaceProp("ISOTankContainer", new Vector3(48.5f, 3.4f, 18.0f), 90f, mats, termA.transform);
            PlaceProp("ISOTankContainer", new Vector3(-92.0f, 3.4f, 130.0f), 90f, mats, termB.transform);

            // Save reusable prefabs cleanly
            SavePrefab(tanker, PrefabsDir + "/OilTankerShip.prefab");
            SavePrefab(termA,  PrefabsDir + "/OilTerminalJetty.prefab");

            // Mooring Lines (4 hawser ropes)
            var mooringLines = CreateMooringLines(mats["rope"]);

            // Main Camera & Orbit Controller
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 1800f;
            cam.fieldOfView = 45f;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.volumeLayerMask = LayerMask.GetMask("Default");
            camGo.AddComponent<AudioListener>();

            var orbit = camGo.AddComponent<OrbitCameraController>();
            orbit.target = tanker.transform;
            // Pre-position camera on the open-water side (-X, +Z) for dramatic landscape 3/4 view of PETRO TITAN,
            // valves, transparent connecting pipes, Refinery A signage, and Oil Storage Tanks!
            Vector3 heroTarget = tanker.transform.position + new Vector3(16f, 5.5f, 1f);
            Vector3 heroEye = heroTarget - (Quaternion.Euler(14f, 126f, 0f) * Vector3.forward) * 76f;
            camGo.transform.position = heroEye;
            camGo.transform.rotation = Quaternion.LookRotation(heroTarget - heroEye, Vector3.up);
            orbit.yaw = 126f;
            orbit.pitch = 14f;
            orbit.distance = 76f;

            // Cargo Delivery Manager + HUD + Click-to-Inspect UI
            GameObject mgrGo = new GameObject("OilCargoDeliveryManager");
            var mgr = mgrGo.AddComponent<OilCargoDeliveryManager>();
            mgr.tanker = controller;
            mgr.tankerBuoyancy = buoyancy;
            mgr.refineryBerthMarker = berthA.transform;
            mgr.deliveryBerthMarker = berthB.transform;
            mgr.refineryArms = armsA;
            mgr.deliveryArms = armsB;
            mgr.refineryZoneRing = ringA;
            mgr.deliveryZoneRing = ringB;
            mgr.mooringLines = mooringLines;
            mgr.refineryBerthYaw = 0f;
            mgr.deliveryBerthYaw = 180f;
            mgr.currentOilBarrels = 0f;

            var hud = mgrGo.AddComponent<DeliveryHUD>();
            hud.manager = mgr;
            hud.tanker = controller;
            hud.camController = orbit;

            var inspCtrl = mgrGo.AddComponent<PartInspectorUI>();
            inspCtrl.camController = orbit;

            var reportGen = mgrGo.AddComponent<ProcessReportGenerator>();
            var blurCtrl = mgrGo.AddComponent<UIBlurController>();
            blurCtrl.postProcessVolume = Object.FindAnyObjectByType<Volume>();

            // Digital Twin Intelligent Fault Detection & Prediction Monitor + 3D Obstacles/Sensors (Both Ports!)
            var dtMon = mgrGo.AddComponent<DigitalTwinMonitor>();
            SetupDigitalTwinObstaclesAndSensors(termA, termB, dtMon, mats);
            EnsureTerminalSolidColliders(termA);
            EnsureTerminalSolidColliders(termB);
            CreateHarborObstacles(mats);
            tanker.AddComponent<ObstacleProximitySensor>();

            // Keep WaterSurface active reference clean
            if (waterSurface != null) waterSurface.SyncMaterial();

            // Save Scene & register first in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Frame Scene View onto hero ship & refinery dock
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(heroTarget, Quaternion.LookRotation(heroTarget - heroEye, Vector3.up), 52f);
            }

            Debug.Log("[OilTanker3D] Built OilTankerDeliveryScene.unity with PETRO TITAN oil tanker & dual oil terminals!");
        }

        private static void EnsureFolders()
        {
            string[] dirs = { RootDir, ModelsDir, TexDir, MatsDir, PrefabsDir, ScenesDir, RootDir + "/Shaders" };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static void ConfigureTexturesAndModels()
        {
            // Normal map configuration
            string normalPath = TexDir + "/steel_plate_normal.png";
            var nImp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (nImp != null && nImp.textureType != TextureImporterType.NormalMap)
            {
                nImp.textureType = TextureImporterType.NormalMap;
                nImp.SaveAndReimport();
            }

            // Albedo textures crisp sRGB
            string[] srgbTex = {
                "hull_navy_albedo.png", "hull_red_albedo.png", "super_white_albedo.png",
                "deck_oxide_albedo.png", "concrete_dock_albedo.png", "hazard_stripe.png",
                "ship_nameplate.png", "tank_crude_wrap.png", "tank_fuel_wrap.png",
                "sign_refinery_load.png", "sign_delivery_port.png", "helipad_deck.png",
                "gauge_dial.png"
            };
            foreach (var t in srgbTex)
            {
                var imp = AssetImporter.GetAtPath(TexDir + "/" + t) as TextureImporter;
                if (imp != null && (!imp.sRGBTexture || imp.maxTextureSize < 1024))
                {
                    imp.sRGBTexture = true;
                    imp.maxTextureSize = 2048;
                    imp.SaveAndReimport();
                }
            }

            // FBX model importers
            string[] fbxs = {
                "OilTankerShip.fbx", "OilTerminalJetty.fbx", "OilDrumPallet.fbx",
                "ISOTankContainer.fbx", "ChannelBuoy_Red.fbx", "ChannelBuoy_Green.fbx",
                "PipelineValve.fbx", "LargeOilTank/Large_Oil_Storage_Tank.fbx"
            };
            foreach (var f in fbxs)
            {
                var imp = AssetImporter.GetAtPath(ModelsDir + "/" + f) as ModelImporter;
                if (imp != null)
                {
                    imp.globalScale = 1.0f;
                    imp.importCameras = false;
                    imp.importLights = false;
                    imp.meshCompression = ModelImporterMeshCompression.Off;
                    imp.importNormals = ModelImporterNormals.Import;
                    imp.importTangents = ModelImporterTangents.CalculateMikk;
                    imp.SaveAndReimport();
                }
            }

            // Configure imported Large Industrial Oil Storage Tank PBR textures (9 sets)
            string[] refTankSets = {
                "Large_Tank_Oil", "Large_Tank_Oil_Ladder", "Large_Tank_Oil_Nut",
                "Large_Tank_Oil_SidePipe", "Large_Tank_Oil_SidePort", "Large_Tank_Oil_Support",
                "Large_Tank_Oil_TopPipe", "Large_Tank_Oil_Upright", "Large_Tank_Oil_Valve"
            };
            string refTexDir = TexDir + "/LargeOilTank";
            foreach (var set in refTankSets)
            {
                var bcImp = AssetImporter.GetAtPath($"{refTexDir}/{set}_BaseColor.png") as TextureImporter;
                if (bcImp != null && (!bcImp.sRGBTexture || bcImp.maxTextureSize < 2048))
                {
                    bcImp.textureType = TextureImporterType.Default;
                    bcImp.sRGBTexture = true;
                    bcImp.maxTextureSize = 2048;
                    bcImp.SaveAndReimport();
                }
                var nmImp = AssetImporter.GetAtPath($"{refTexDir}/{set}_Normal.png") as TextureImporter;
                if (nmImp != null && (nmImp.textureType != TextureImporterType.NormalMap || nmImp.maxTextureSize < 2048))
                {
                    nmImp.textureType = TextureImporterType.NormalMap;
                    nmImp.maxTextureSize = 2048;
                    nmImp.SaveAndReimport();
                }
                var msImp = AssetImporter.GetAtPath($"{refTexDir}/{set}_MetallicSmoothness.png") as TextureImporter;
                if (msImp != null && (msImp.sRGBTexture || msImp.maxTextureSize < 2048))
                {
                    msImp.textureType = TextureImporterType.Default;
                    msImp.sRGBTexture = false; // CRITICAL: Linear packing for R=Metallic, A=Smoothness!
                    msImp.alphaSource = TextureImporterAlphaSource.FromInput;
                    msImp.maxTextureSize = 2048;
                    msImp.SaveAndReimport();
                }
            }
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            var dict = new Dictionary<string, Material>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader waterShader = Shader.Find("OilTanker/StylizedOceanWater");
            Shader flowShader = Shader.Find("OilTanker/OilFlowPipe");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");

            Texture2D normalPlate = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/steel_plate_normal.png");

            Material MakeLit(string name, Color col, float metallic, float smoothness,
                             string texName = null, Vector2? tiling = null, Texture2D nMap = null,
                             Color? emission = null)
            {
                string path = MatsDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(lit);
                    AssetDatabase.CreateAsset(m, path);
                }
                else
                {
                    m.shader = lit;
                }
                m.SetColor("_BaseColor", col);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                if (!string.IsNullOrEmpty(texName))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + texName);
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", Color.white);
                    if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
                }
                else
                {
                    m.SetTexture("_BaseMap", null);
                }
                if (nMap != null)
                {
                    m.SetTexture("_BumpMap", nMap);
                    m.SetFloat("_BumpScale", 0.55f);
                    m.EnableKeyword("_NORMALMAP");
                    if (tiling.HasValue) m.SetTextureScale("_BumpMap", tiling.Value);
                }
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission.Value);
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(m);
                dict[name] = m;
                return m;
            }

            // Ship Materials
            MakeLit("Mat_HullNavy",       new Color(0.09f, 0.20f, 0.34f), 0.25f, 0.56f, "hull_navy_albedo.png", new Vector2(3f, 1.5f), normalPlate);
            MakeLit("Mat_HullRed",        new Color(0.58f, 0.14f, 0.12f), 0.18f, 0.48f, "hull_red_albedo.png",  new Vector2(3f, 1.0f), normalPlate);
            MakeLit("Mat_HullWhite",      new Color(0.93f, 0.94f, 0.95f), 0.08f, 0.58f);
            MakeLit("Mat_HullOrange",     new Color(0.92f, 0.35f, 0.11f), 0.12f, 0.62f);
            MakeLit("Mat_DeckOxide",      new Color(0.52f, 0.21f, 0.16f), 0.10f, 0.28f, "deck_oxide_albedo.png", new Vector2(6f, 10f));
            MakeLit("Mat_DeckDark",       new Color(0.18f, 0.20f, 0.23f), 0.25f, 0.28f);
            MakeLit("Mat_SuperWhite",     new Color(0.92f, 0.93f, 0.94f), 0.08f, 0.60f, "super_white_albedo.png", new Vector2(2f, 2f));
            MakeLit("Mat_BridgeGlass",    new Color(0.05f, 0.15f, 0.24f), 0.80f, 0.92f);
            MakeLit("Mat_Steel",          new Color(0.64f, 0.67f, 0.70f), 0.84f, 0.66f);
            MakeLit("Mat_SteelDark",      new Color(0.20f, 0.22f, 0.26f), 0.78f, 0.56f);
            MakeLit("Mat_SafetyYellow",   new Color(0.95f, 0.73f, 0.08f), 0.14f, 0.64f);
            MakeLit("Mat_PipeRed",        new Color(0.80f, 0.15f, 0.12f), 0.48f, 0.65f);
            MakeLit("Mat_PipeBlue",       new Color(0.12f, 0.44f, 0.80f), 0.48f, 0.65f);
            MakeLit("Mat_PipeGreen",      new Color(0.14f, 0.58f, 0.30f), 0.48f, 0.65f);
            MakeLit("Mat_PipeBlack",      new Color(0.12f, 0.13f, 0.15f), 0.62f, 0.60f);
            MakeLit("Mat_Bronze",         new Color(0.82f, 0.58f, 0.22f), 0.94f, 0.78f);
            MakeLit("Mat_LifeboatOrange", new Color(0.96f, 0.33f, 0.04f), 0.08f, 0.72f);
            MakeLit("Mat_NavRed",         new Color(1.0f, 0.12f, 0.08f), 0f, 0.8f, null, null, null, new Color(2.5f, 0.22f, 0.12f));
            MakeLit("Mat_NavGreen",       new Color(0.12f, 1.0f, 0.32f), 0f, 0.8f, null, null, null, new Color(0.2f, 2.5f, 0.6f));
            MakeLit("Mat_NavWhite",       new Color(1.0f, 0.96f, 0.84f), 0f, 0.8f, null, null, null, new Color(2.5f, 2.3f, 1.8f));
            MakeLit("Mat_ShipNameplate",  Color.white, 0.10f, 0.55f, "ship_nameplate.png");
            MakeLit("Mat_Helipad",        Color.white, 0.05f, 0.28f, "helipad_deck.png");
            MakeLit("Mat_HazardStripe",   Color.white, 0.05f, 0.45f, "hazard_stripe.png", new Vector2(4f, 1f));

            // Terminal Materials
            MakeLit("Mat_Concrete",       new Color(0.62f, 0.63f, 0.61f), 0.0f, 0.16f, "concrete_dock_albedo.png", new Vector2(4f, 4f));
            MakeLit("Mat_ConcreteDark",   new Color(0.36f, 0.38f, 0.39f), 0.0f, 0.12f);
            MakeLit("Mat_Piling",         new Color(0.28f, 0.30f, 0.32f), 0.35f, 0.22f);
            MakeLit("Mat_FenderRubber",   new Color(0.09f, 0.09f, 0.10f), 0.0f, 0.18f);
            MakeLit("Mat_TermSteel",      new Color(0.62f, 0.66f, 0.69f), 0.80f, 0.62f);
            MakeLit("Mat_TermSteelDark",  new Color(0.19f, 0.21f, 0.24f), 0.74f, 0.52f);
            MakeLit("Mat_TermYellow",     new Color(0.95f, 0.73f, 0.08f), 0.14f, 0.62f);
            MakeLit("Mat_TermHazard",     Color.white, 0.05f, 0.44f, "hazard_stripe.png", new Vector2(6f, 1f));
            MakeLit("Mat_TermPipeRed",    new Color(0.82f, 0.15f, 0.12f), 0.48f, 0.65f);
            MakeLit("Mat_TermPipeBlue",   new Color(0.12f, 0.44f, 0.80f), 0.48f, 0.65f);
            MakeLit("Mat_TermPipeBlack",  new Color(0.13f, 0.14f, 0.16f), 0.62f, 0.60f);
            MakeLit("Mat_TermPipeGreen",  new Color(0.14f, 0.58f, 0.32f), 0.48f, 0.65f);
            MakeLit("Mat_TankCrude",      Color.white, 0.25f, 0.62f, "tank_crude_wrap.png");
            MakeLit("Mat_TankFuel",       Color.white, 0.25f, 0.62f, "tank_fuel_wrap.png");
            MakeLit("Mat_TankRoof",       new Color(0.85f, 0.87f, 0.89f), 0.30f, 0.55f);
            MakeLit("Mat_BldgWall",       new Color(0.86f, 0.87f, 0.85f), 0.05f, 0.38f, "super_white_albedo.png", new Vector2(2f, 1f));
            MakeLit("Mat_BldgNavy",       new Color(0.10f, 0.22f, 0.36f), 0.25f, 0.54f);
            MakeLit("Mat_BldgOrange",     new Color(0.92f, 0.36f, 0.12f), 0.12f, 0.60f);
            MakeLit("Mat_TermGlass",      new Color(0.08f, 0.19f, 0.28f), 0.75f, 0.90f);
            MakeLit("Mat_LampGlow",       new Color(1.0f, 0.95f, 0.80f), 0f, 0.8f, null, null, null, new Color(2.8f, 2.4f, 1.7f));
            MakeLit("Mat_BeaconAmber",    new Color(1.0f, 0.62f, 0.10f), 0f, 0.8f, null, null, null, new Color(3.0f, 1.6f, 0.2f));
            MakeLit("Mat_BeaconRed",      new Color(1.0f, 0.12f, 0.08f), 0f, 0.8f, null, null, null, new Color(3.0f, 0.25f, 0.12f));
            MakeLit("Mat_BeaconGreen",    new Color(0.12f, 0.96f, 0.36f), 0f, 0.8f, null, null, null, new Color(0.25f, 3.0f, 0.8f));
            MakeLit("Mat_RockArmor",      new Color(0.36f, 0.35f, 0.32f), 0f, 0.10f);
            MakeLit("Mat_SignRefinery",   Color.white, 0.10f, 0.62f, "sign_refinery_load.png");
            MakeLit("Mat_SignDelivery",   Color.white, 0.10f, 0.62f, "sign_delivery_port.png");
            MakeLit("Mat_WoodPallet",     new Color(0.58f, 0.42f, 0.24f), 0f, 0.18f);

            // Coastal Islands & Trees
            MakeLit("Mat_IslandRock",     new Color(0.34f, 0.31f, 0.27f), 0f, 0.10f);
            MakeLit("Mat_IslandGrass",    new Color(0.26f, 0.36f, 0.22f), 0f, 0.12f);
            MakeLit("Mat_IslandTree",     new Color(0.14f, 0.25f, 0.13f), 0f, 0.14f);

            // Ocean Water Material
            string oceanPath = MatsDir + "/Mat_OceanWater.mat";
            var oceanMat = AssetDatabase.LoadAssetAtPath<Material>(oceanPath);
            if (oceanMat == null)
            {
                oceanMat = new Material(waterShader != null ? waterShader : lit);
                AssetDatabase.CreateAsset(oceanMat, oceanPath);
            }
            else if (waterShader != null) oceanMat.shader = waterShader;
            EditorUtility.SetDirty(oceanMat);
            dict["ocean"] = oceanMat;

            // Oil Flow Pulse Materials (Amber = loading crude, Emerald = delivering to port)
            dict["oilFlowAmber"] = MakeFlowMat("Mat_OilFlowAmber", flowShader, new Color(1.0f, 0.60f, 0.10f, 1f));
            dict["oilFlowEmerald"] = MakeFlowMat("Mat_OilFlowEmerald", flowShader, new Color(0.14f, 0.95f, 0.56f, 1f));

            // Mooring Rope
            MakeLit("Mat_MooringRope", new Color(0.76f, 0.68f, 0.50f), 0f, 0.15f);
            dict["rope"] = dict["Mat_MooringRope"];

            // Valve & Gauge Materials + Obstacle/Fault Materials
            MakeLit("Mat_ValveBody",     new Color(0.22f, 0.27f, 0.34f), 0.84f, 0.56f);
            MakeLit("Mat_ValveFlange",   new Color(0.38f, 0.42f, 0.47f), 0.86f, 0.62f);
            MakeLit("Mat_ValveWheelRed", new Color(0.88f, 0.14f, 0.10f), 0.28f, 0.68f);
            MakeLit("Mat_GaugeDial",     Color.white, 0.10f, 0.82f, "gauge_dial.png");
            MakeLit("Mat_RustCorrosion", new Color(0.46f, 0.20f, 0.08f), 0.18f, 0.18f);
            MakeLit("Mat_BlockageSludge",new Color(0.11f, 0.08f, 0.06f), 0.08f, 0.32f);
            MakeLit("Mat_OilSlick",      new Color(0.06f, 0.04f, 0.02f), 0.22f, 0.94f);
            MakeLit("Mat_HazardCone",    new Color(0.98f, 0.36f, 0.04f), 0.05f, 0.55f);
            MakeLit("Mat_CrateSteel",    new Color(0.48f, 0.50f, 0.44f), 0.45f, 0.36f);
            MakeLit("Mat_SensorBox",     new Color(0.92f, 0.78f, 0.10f), 0.18f, 0.52f);
            MakeLit("Mat_SensorLed",     new Color(0.14f, 0.96f, 0.36f), 0.0f, 0.8f, null, null, null, new Color(0.2f, 3.0f, 0.6f));
            MakeLit("Mat_DebrisWood",    new Color(0.44f, 0.30f, 0.18f), 0.0f, 0.15f);

            // 9 High-Detail URP/Lit PBR Materials for the imported Large Industrial Oil Storage Tank
            string[] refTankSets = {
                "Large_Tank_Oil", "Large_Tank_Oil_Ladder", "Large_Tank_Oil_Nut",
                "Large_Tank_Oil_SidePipe", "Large_Tank_Oil_SidePort", "Large_Tank_Oil_Support",
                "Large_Tank_Oil_TopPipe", "Large_Tank_Oil_Upright", "Large_Tank_Oil_Valve"
            };
            string refTexDir = TexDir + "/LargeOilTank";
            foreach (var set in refTankSets)
            {
                string mPath = $"{MatsDir}/Mat_{set}.mat";
                var rm = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                if (rm == null)
                {
                    rm = new Material(lit);
                    AssetDatabase.CreateAsset(rm, mPath);
                }
                else
                {
                    rm.shader = lit;
                }
                var bc = AssetDatabase.LoadAssetAtPath<Texture2D>($"{refTexDir}/{set}_BaseColor.png");
                var nm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{refTexDir}/{set}_Normal.png");
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{refTexDir}/{set}_MetallicSmoothness.png");

                rm.SetColor("_BaseColor", Color.white);
                rm.SetTexture("_BaseMap", bc);
                if (nm != null)
                {
                    rm.SetTexture("_BumpMap", nm);
                    rm.SetFloat("_BumpScale", 1.0f);
                    rm.EnableKeyword("_NORMALMAP");
                }
                if (ms != null)
                {
                    rm.SetTexture("_MetallicGlossMap", ms);
                    rm.SetFloat("_Metallic", 1.0f);
                    rm.SetFloat("_Smoothness", 1.0f);
                    rm.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                EditorUtility.SetDirty(rm);
                dict[set] = rm;
                dict["Mat_" + set] = rm;
            }

            // Realistic Transparent Cutaway Glass Pipe Shader
            Shader glassPipeShader = Shader.Find("OilTanker/TransparentCutawayPipe");
            string gpPath = MatsDir + "/Mat_TransparentOilPipe.mat";
            var gpMat = AssetDatabase.LoadAssetAtPath<Material>(gpPath);
            if (gpMat == null)
            {
                gpMat = new Material(glassPipeShader != null ? glassPipeShader : lit);
                AssetDatabase.CreateAsset(gpMat, gpPath);
            }
            else if (glassPipeShader != null) gpMat.shader = glassPipeShader;
            EditorUtility.SetDirty(gpMat);
            dict["glassPipe"] = gpMat;

            // Berth Zone Ring Materials (subtle translucent glow so landscape stays clean)
            dict["zoneAmber"] = MakeUnlitTransparent("Mat_ZoneAmber", unlit, new Color(1.0f, 0.66f, 0.12f, 0.22f));
            dict["zoneEmerald"] = MakeUnlitTransparent("Mat_ZoneEmerald", unlit, new Color(0.14f, 0.96f, 0.56f, 0.22f));

            // Soft particle circle texture
            string ptPath = TexDir + "/soft_foam_particle.png";
            Texture2D softTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ptPath);
            if (softTex == null)
            {
                softTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a;
                        softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                softTex.Apply();
                File.WriteAllBytes(ptPath, softTex.EncodeToPNG());
                AssetDatabase.ImportAsset(ptPath);
                softTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ptPath);
            }
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string foamMatPath = MatsDir + "/Mat_FoamParticle.mat";
            var foamMat = AssetDatabase.LoadAssetAtPath<Material>(foamMatPath);
            if (foamMat == null)
            {
                foamMat = new Material(pShader != null ? pShader : unlit);
                AssetDatabase.CreateAsset(foamMat, foamMatPath);
            }
            foamMat.SetTexture("_BaseMap", softTex);
            foamMat.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1.0f, 0.68f));
            foamMat.SetFloat("_Surface", 1f);
            foamMat.renderQueue = 3000;
            EditorUtility.SetDirty(foamMat);
            dict["foam"] = foamMat;

            return dict;
        }

        private static Material MakeFlowMat(string name, Shader sh, Color glow)
        {
            string path = MatsDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            else if (sh != null) m.shader = sh;
            m.SetColor("_BaseColor", new Color(0.14f, 0.10f, 0.08f, 1f));
            m.SetColor("_FlowColor", glow);
            m.SetFloat("_FlowActive", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeUnlitTransparent(string name, Shader sh, Color col)
        {
            string path = MatsDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void RemapMaterials(GameObject root, Dictionary<string, Material> mats)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "").Trim();
                    if (mats.TryGetValue(cleanName, out var replacement))
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                    else
                    {
                        // Strip .001 suffixes if Blender added any
                        int dot = cleanName.IndexOf('.');
                        if (dot > 0 && mats.TryGetValue(cleanName.Substring(0, dot), out replacement))
                        {
                            shared[i] = replacement;
                            changed = true;
                        }
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static GameObject CreateOilTankerInstance(Vector3 pos, float yaw, Dictionary<string, Material> mats)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/OilTankerShip.fbx");
            GameObject root = new GameObject("OilTankerShip_PetroTitan");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "ModelRoot";
            // Preserve the FBX's native Blender Z-up -> Unity Y-up localRotation via an OrientPivot wrapper!
            GameObject orientPivot = new GameObject("OrientPivot");
            orientPivot.transform.SetParent(root.transform, false);
            model.transform.SetParent(orientPivot.transform, false);
            RemapMaterials(model, mats);

            // Auto-orient verification: ensure Bow_Mast is toward +Z forward without wiping FBX X-rotation!
            Transform bowMast = FindDeep(model.transform, "Bow_Mast");
            if (bowMast != null && root.transform.InverseTransformPoint(bowMast.position).z < 0f)
            {
                orientPivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Notice: do NOT overwrite existing box collider if we add targeted inspectable colliders
            var buoy = root.AddComponent<BuoyancyFloat>();
            buoy.halfLength = 18.0f;
            buoy.halfBeam = 4.5f;
            buoy.verticalOffset = 0.0f;

            var ctrl = root.AddComponent<OilTankerController>();
            ctrl.bowWakeParticles = CreateWakeParticles("BowWakeFoam", root.transform, new Vector3(0f, 0.35f, 23.0f), mats["foam"], 18f, 3.2f);
            ctrl.sternWakeParticles = CreateWakeParticles("SternWakeFoam", root.transform, new Vector3(0f, 0.30f, -24.2f), mats["foam"], 28f, 4.4f);
            ctrl.funnelSmokeParticles = CreateSmokeParticles("FunnelExhaust", root.transform, new Vector3(0f, 19.3f, -19.1f), mats["foam"]);
            ctrl.AutoFindMechanicalParts();

            return root;
        }

        private static GameObject CreateTerminalInstance(string name, Vector3 pos, float yaw, bool isDeliveryPort, Dictionary<string, Material> mats)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/OilTerminalJetty.fbx");
            GameObject root = new GameObject(name);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "TerminalModel";
            // Preserve the FBX's native Blender Z-up -> Unity Y-up localRotation via an OrientPivot wrapper!
            GameObject orientPivot = new GameObject("OrientPivot");
            orientPivot.transform.SetParent(root.transform, false);
            model.transform.SetParent(orientPivot.transform, false);
            RemapMaterials(model, mats);

            // Auto-orient check: ensure TankPad_Top is toward local +X (away from berth edge x=0)!
            Transform tankPad = FindDeep(model.transform, "TankPad_Top");
            if (tankPad != null && root.transform.InverseTransformPoint(tankPad.position).x < 0f)
            {
                orientPivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            if (isDeliveryPort)
            {
                // Swap sign board to PORT DEPOT B / OIL DELIVERY and beacon to green!
                Transform sign = FindDeep(model.transform, "Terminal_SignBoard");
                if (sign != null && sign.GetComponent<Renderer>() != null)
                    sign.GetComponent<Renderer>().sharedMaterial = mats["Mat_SignDelivery"];

                Transform beacon = FindDeep(model.transform, "PumpHouse_Beacon");
                if (beacon != null && beacon.GetComponent<Renderer>() != null)
                    beacon.GetComponent<Renderer>().sharedMaterial = mats["Mat_BeaconGreen"];
            }

            return root;
        }

        private static void AttachFlowTubes(GameObject terminalRoot, LoadingArmAnimator arms, Material flowMat, bool isDelivery)
        {
            float[] zs = { -1.2f, 0.5f, 2.2f };
            for (int i = 0; i < zs.Length; i++)
            {
                GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tube.name = $"OilFlowIndicator_{i}";
                Object.DestroyImmediate(tube.GetComponent<Collider>());
                tube.transform.SetParent(terminalRoot.transform, false);
                // Spans from jetty riser (x=2.6, y=6.0) across gap toward ship manifold (x=-2.0, y=5.5)
                tube.transform.localPosition = new Vector3(0.35f, 6.25f, zs[i]);
                tube.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tube.transform.localScale = new Vector3(0.34f, 2.65f, 0.34f);

                var r = tube.GetComponent<Renderer>();
                r.sharedMaterial = new Material(flowMat);
                r.enabled = false;
                arms.flowTubeRenderers.Add(r);
            }
        }

        private static void CreateChannelBuoy(string name, Vector3 pos, bool isRed, Dictionary<string, Material> mats)
        {
            string file = isRed ? "/ChannelBuoy_Red.fbx" : "/ChannelBuoy_Green.fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + file);
            GameObject root = new GameObject(name);
            root.transform.position = pos;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.transform.SetParent(root.transform, false);
            RemapMaterials(model, mats);

            var buoy = root.AddComponent<BuoyancyFloat>();
            buoy.halfLength = 1.2f;
            buoy.halfBeam = 1.2f;
            buoy.heaveDamping = 1.15f;
            buoy.pitchMultiplier = 1.35f;
            buoy.rollMultiplier = 1.35f;

            var bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.8f, 0f);
            bc.size = new Vector3(2.8f, 4.4f, 2.8f);
            var ip = root.AddComponent<InspectablePart>();
            ip.partName = isRed ? "Starboard Channel Buoy (Red)" : "Port Channel Buoy (Green)";
            ip.category = "NAVIGATION";
            ip.description = isRed
                ? "Marks the starboard (right) edge of the deep-water oil tanker fairway entering port."
                : "Marks the port (left) edge of the deep-water channel guiding vessels safely to berth.";
            ip.specs = "Height: 4.2 m  •  Solar Beacon LED  •  Radar Reflector";
        }

        private static void PlaceProp(string fbxName, Vector3 worldPos, float yaw, Dictionary<string, Material> mats, Transform parent)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/" + fbxName + ".fbx");
            if (fbx == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = fbxName;
            inst.transform.position = worldPos;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.SetParent(parent, true);
            RemapMaterials(inst, mats);
            var bc = inst.AddComponent<BoxCollider>();
            bc.center = fbxName == "OilDrumPallet" ? new Vector3(0f, 0.55f, 0f) : new Vector3(0f, 1.25f, 0f);
            bc.size = fbxName == "OilDrumPallet" ? new Vector3(1.5f, 1.1f, 1.5f) : new Vector3(2.5f, 2.5f, 5.9f);
            var ip = inst.AddComponent<InspectablePart>();
            ip.partName = fbxName == "OilDrumPallet" ? "Steel Oil Drum Cargo Pallet" : "ISO Oil Tank Container";
            ip.category = "OIL CARGO OBSTACLE";
            ip.description = fbxName == "OilDrumPallet"
                ? "Pallet of 4 ribbed 200L steel oil drums staged on the terminal deck with solid collision bounds."
                : "20ft stainless-steel ISO tank container carrying refined petroleum cargo with solid collision bounds.";
            ip.specs = "Solid Physics Collider  •  Click to Inspect";
            ip.isObstacle = true;
        }

        private static LineRenderer[] CreateMooringLines(Material ropeMat)
        {
            var holder = new GameObject("MooringLines");
            var lines = new LineRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"MooringLine_{i}");
                go.transform.SetParent(holder.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = ropeMat;
                lr.startWidth = 0.12f;
                lr.endWidth = 0.12f;
                lr.useWorldSpace = true;
                lr.enabled = false;
                lines[i] = lr;
            }
            return lines;
        }

        private static ParticleSystem CreateWakeParticles(string name, Transform parent, Vector3 localPos, Material mat, float rate, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new Color(0.95f, 0.98f, 1.0f, 0.52f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = size * 0.55f;
            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.0f)));
            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colOver.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateSmokeParticles(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startColor = new Color(0.76f, 0.78f, 0.80f, 0.32f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 8f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.45f;
            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 3.2f)));
            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.62f, 0.64f, 0.68f), 0f), new GradientColorKey(new Color(0.86f, 0.88f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0.32f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colOver.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            return ps;
        }

        private static Renderer CreateZoneRing(string name, Vector3 pos, float radius, Material mat)
        {
            const int segs = 48;
            float inner = radius - 0.65f;
            var verts = new Vector3[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2]     = new Vector3(c * inner, 0f, s * inner);
                verts[i * 2 + 1] = new Vector3(c * radius, 0f, s * radius);
                int n = (i + 1) % segs;
                int t = i * 6;
                tris[t + 0] = i * 2;
                tris[t + 1] = n * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = n * 2;
                tris[t + 5] = n * 2 + 1;
            }
            var mesh = new Mesh { name = name + "_Mesh", vertices = verts, triangles = tris };
            mesh.RecalculateNormals();
            string mPath = ModelsDir + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(mPath) != null) AssetDatabase.DeleteAsset(mPath);
            AssetDatabase.CreateAsset(mesh, mPath);

            var go = new GameObject(name);
            go.transform.position = pos;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return mr;
        }

        private static WaterSurface CreateOcean()
        {
            const int res = 110;
            const float size = 1400f;
            var verts = new Vector3[(res + 1) * (res + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[res * res * 6];

            for (int z = 0; z <= res; z++)
            {
                for (int x = 0; x <= res; x++)
                {
                    int idx = z * (res + 1) + x;
                    float fx = x / (float)res;
                    float fz = z / (float)res;
                    verts[idx] = new Vector3((fx - 0.5f) * size, 0f, (fz - 0.5f) * size);
                    uvs[idx] = new Vector2(fx, fz);
                }
            }
            int ti = 0;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i0 = z * (res + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (res + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }
            var mesh = new Mesh { name = "OceanPlaneMesh", indexFormat = IndexFormat.UInt32, vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            string mPath = ModelsDir + "/OceanPlaneMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(mPath) != null) AssetDatabase.DeleteAsset(mPath);
            AssetDatabase.CreateAsset(mesh, mPath);

            var go = new GameObject("OceanWater");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatsDir + "/Mat_OceanWater.mat");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var ws = go.AddComponent<WaterSurface>();
            ws.waterMaterial = mr.sharedMaterial;
            return ws;
        }

        private static void CreateCoastalIslands(Dictionary<string, Material> mats)
        {
            var holder = new GameObject("CoastalIslands");
            (string n, Vector3 p, float rx, float rz, float h, int seed)[] islands = {
                ("Island_EastBack",  new Vector3(175f, -2.5f,  48f), 72f, 95f, 24f, 11),
                ("Island_EastSouth", new Vector3(145f, -2.5f, -155f), 58f, 68f, 19f, 23),
                ("Island_WestBack",  new Vector3(-215f, -2.5f, 158f), 76f, 92f, 26f, 37),
                ("Island_NorthHead", new Vector3(-22f, -2.5f,  305f), 110f, 56f, 21f, 53),
            };
            foreach (var (n, p, rx, rz, h, seed) in islands)
            {
                Mesh rockMesh = BuildOrganicIslandMesh(n + "_Rock", rx, rz, h, seed, false);
                var go = new GameObject(n);
                go.transform.SetParent(holder.transform, false);
                go.transform.position = p;
                go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats["Mat_IslandRock"];
                var ibc = go.AddComponent<BoxCollider>();
                ibc.center = new Vector3(0f, h * 0.4f, 0f);
                ibc.size = new Vector3(rx * 1.65f, h * 1.1f, rz * 1.65f);

                Mesh grassMesh = BuildOrganicIslandMesh(n + "_Cap", rx * 0.80f, rz * 0.80f, h * 0.72f, seed, true);
                var cap = new GameObject(n + "_Vegetation");
                cap.transform.SetParent(go.transform, false);
                cap.transform.localPosition = new Vector3(0f, h * 0.28f, 0f);
                cap.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                cap.AddComponent<MeshRenderer>().sharedMaterial = mats["Mat_IslandGrass"];

                // Add natural tapered coastal conifer pine trees (cone mesh, not cylinders!)
                Mesh pineMesh = BuildPineConeMesh("CoastalPineMesh");
                var treeMat = mats["Mat_IslandTree"];
                for (int ti = 0; ti < 16; ti++)
                {
                    float a = (ti / 16f) * Mathf.PI * 2f + seed * 0.3f;
                    float dist = Mathf.Lerp(0.16f, 0.56f, ((ti * 37 + seed) % 100) / 100f);
                    float tx = Mathf.Cos(a) * rx * dist;
                    float tz = Mathf.Sin(a) * rz * dist;
                    float ty = h * Mathf.Pow(Mathf.Max(0.1f, 1f - dist * dist), 1.25f) * 0.90f;
                    var tree = new GameObject($"{n}_Pine_{ti}");
                    tree.transform.SetParent(go.transform, false);
                    float ts = 2.8f + (ti % 4) * 1.15f;
                    tree.transform.localPosition = new Vector3(tx, ty - 0.6f, tz);
                    tree.transform.localScale = new Vector3(ts * 1.05f, ts * 1.55f, ts * 1.05f);
                    tree.AddComponent<MeshFilter>().sharedMesh = pineMesh;
                    tree.AddComponent<MeshRenderer>().sharedMaterial = treeMat;
                }
            }
        }

        private static Mesh BuildPineConeMesh(string name)
        {
            string mPath = ModelsDir + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(mPath);
            if (existing != null) return existing;

            const int segs = 10;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            // 2 stacked tapered foliage tiers
            float[] yBots = { 0.4f, 1.8f };
            float[] yTops = { 2.6f, 4.2f };
            float[] radii = { 1.35f, 0.95f };
            for (int tier = 0; tier < 2; tier++)
            {
                int apexIdx = verts.Count;
                verts.Add(new Vector3(0f, yTops[tier], 0f));
                int ringStart = verts.Count;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * radii[tier], yBots[tier], Mathf.Sin(a) * radii[tier]));
                }
                for (int s = 0; s < segs; s++)
                {
                    int n = (s + 1) % segs;
                    tris.Add(apexIdx);
                    tris.Add(ringStart + n);
                    tris.Add(ringStart + s);
                }
            }
            var mesh = new Mesh { name = name, vertices = verts.ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, mPath);
            return mesh;
        }

        private static Mesh BuildOrganicIslandMesh(string name, float rx, float rz, float height, int seed, bool isCap)
        {
            const int rings = 10;
            const int segs = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            verts.Add(new Vector3(0f, height * (isCap ? 0.92f : 0.96f), 0f));

            float p1 = seed * 0.73f, p2 = seed * 1.41f, p3 = seed * 2.17f;
            for (int r = 1; r <= rings; r++)
            {
                float rf = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float radialNoise = 1.0f
                        + 0.16f * Mathf.Sin(a * 3f + p1)
                        + 0.11f * Mathf.Sin(a * 5f + p2)
                        + 0.06f * Mathf.Sin(a * 8f + p3);
                    float x = Mathf.Cos(a) * rx * rf * radialNoise;
                    float z = Mathf.Sin(a) * rz * rf * radialNoise;
                    float ridge = 1.0f + 0.18f * Mathf.Sin(a * 2f + p2) + 0.12f * Mathf.Cos(rf * 5f + a * 4f + p3);
                    float falloff = Mathf.Pow(Mathf.Max(0f, 1f - rf * rf), isCap ? 1.15f : 1.45f);
                    float y = height * falloff * ridge;
                    verts.Add(new Vector3(x, y, z));
                }
            }

            // Center fan
            for (int s = 0; s < segs; s++)
            {
                int n = (s + 1) % segs;
                tris.Add(0);
                tris.Add(1 + n);
                tris.Add(1 + s);
            }
            // Ring strips
            for (int r = 1; r < rings; r++)
            {
                int base0 = 1 + (r - 1) * segs;
                int base1 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int n = (s + 1) % segs;
                    tris.Add(base0 + s); tris.Add(base0 + n); tris.Add(base1 + n);
                    tris.Add(base0 + s); tris.Add(base1 + n); tris.Add(base1 + s);
                }
            }

            var mesh = new Mesh { name = name, vertices = verts.ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            string mPath = ModelsDir + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(mPath) != null) AssetDatabase.DeleteAsset(mPath);
            AssetDatabase.CreateAsset(mesh, mPath);
            return mesh;
        }

        private static void SetupLightingAndEnvironment()
        {
            // Warm crisp maritime late-afternoon directional sun shining from the water side onto ship & refinery!
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.4f;
            sun.color = new Color(1.0f, 0.94f, 0.84f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(32f, 118f, 0f);

            // Soft fill light from sky bounce
            var fillGo = new GameObject("SkyFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.55f;
            fill.color = new Color(0.68f, 0.82f, 1.0f);
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(48f, 42f, 0f);

            // Procedural Maritime Skybox
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                string skyPath = MatsDir + "/Mat_MaritimeSky.mat";
                var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader);
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
                skyMat.SetFloat("_SunSize", 0.04f);
                skyMat.SetFloat("_AtmosphereThickness", 0.62f);
                skyMat.SetColor("_SkyTint", new Color(0.46f, 0.72f, 1.0f));
                skyMat.SetColor("_GroundColor", new Color(0.42f, 0.56f, 0.72f));
                skyMat.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.72f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.56f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.24f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.70f, 0.81f, 0.90f);
            RenderSettings.fogDensity = 0.0012f;
            RenderSettings.sun = sun;
        }

        private static void SetupPostProcessing()
        {
            string settingsDir = RootDir + "/Settings";
            if (!Directory.Exists(settingsDir)) Directory.CreateDirectory(settingsDir);
            string profilePath = settingsDir + "/HarborVolumeProfile.asset";

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile != null)
            {
                AssetDatabase.DeleteAsset(profilePath);
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            if (!profile.TryGet<Tonemapping>(out var tone))
                tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true; bloom.threshold.value = 0.95f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.38f;
            bloom.scatter.overrideState   = true; bloom.scatter.value   = 0.65f;

            if (!profile.TryGet<ColorAdjustments>(out var col))
                col = profile.Add<ColorAdjustments>(true);
            col.postExposure.overrideState = true; col.postExposure.value = 0.08f;
            col.contrast.overrideState     = true; col.contrast.value     = 14f;
            col.saturation.overrideState   = true; col.saturation.value   = 10f;

            if (!profile.TryGet<Vignette>(out var vig))
                vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState  = true; vig.intensity.value  = 0.20f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.45f;

            if (!profile.TryGet<DepthOfField>(out var dof))
                dof = profile.Add<DepthOfField>(true);
            dof.mode.overrideState = true; dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.gaussianStart.overrideState = true; dof.gaussianStart.value = 0f;
            dof.gaussianEnd.overrideState = true; dof.gaussianEnd.value = 32f;
            dof.gaussianMaxRadius.overrideState = true; dof.gaussianMaxRadius.value = 0f;
            dof.active = false;

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("GlobalPostProcessVolume");
            volGo.layer = 0; // Default layer included in Main Camera volumeLayerMask
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        private static void SetupTerminalValvesPipesAndInspection(GameObject termRoot, bool isDelivery, Dictionary<string, Material> mats)
        {
            string termLabel = isDelivery ? "Port Depot B" : "Refinery A";
            GameObject valveFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/PipelineValve.fbx");

            // 1. Setup Transparent Glass Pipe Controllers on ALL connecting pipelines between tanks and ship!
            var pipeMap = new Dictionary<int, List<TransparentPipeController>> {
                { 0, new List<TransparentPipeController>() },
                { 1, new List<TransparentPipeController>() },
                { 2, new List<TransparentPipeController>() },
            };
            var pipeSpecs = new (string name, int lineIdx, PipeFluidType ftype, string title, Color oilCol, string desc)[] {
                ("LoadingArm_0_Feeder", 0, PipeFluidType.CrudeOil,   "Crude Oil Feeder Pipeline (Line A)", new Color(0.86f, 0.34f, 0.06f), "High-pressure 22-inch transfer pipe carrying thick dark crude oil between Storage Tank A and Marine Loading Arm 1."),
                ("LoadingArm_1_Feeder", 1, PipeFluidType.Petrol,     "Petrol Transfer Pipeline (Line B)",  new Color(0.98f, 0.80f, 0.14f), "Translucent amber-gold petrol line connecting Storage Tank B through Valve V-102/V-202 to Marine Loading Arm 2."),
                ("LoadingArm_2_Feeder", 2, PipeFluidType.MarineFuel, "Marine Fuel Pipeline (Line C)",      new Color(0.14f, 0.78f, 0.96f), "Luminous cyan-blue marine bunker fuel line feeding from Storage Tank C out across the trestle to Loading Arm 3."),
                ("Trestle_MainCrude",   0, PipeFluidType.CrudeOil,   "Main Crude Trunkline",               new Color(0.76f, 0.28f, 0.05f), "Primary 28-inch heavy crude trunk pipeline running along the elevated concrete jetty trestle."),
                ("LoadingArm_0_InPipe", 0, PipeFluidType.CrudeOil,   "Loading Arm 1 Inboard (Crude)",      new Color(0.86f, 0.34f, 0.06f), "Articulated rigid Chiksan arm carrying crude oil across the fender gap to the vessel."),
                ("LoadingArm_0_OutPipe",0, PipeFluidType.CrudeOil,   "Loading Arm 1 Outboard (Crude)",     new Color(0.86f, 0.34f, 0.06f), "Outer articulated coupling section mating directly to the oil tanker's red crude flange."),
                ("LoadingArm_1_InPipe", 1, PipeFluidType.Petrol,     "Loading Arm 2 Inboard (Petrol)",     new Color(0.98f, 0.80f, 0.14f), "Balanced hydraulic petrol transfer arm tracking vessel heave during pumping."),
                ("LoadingArm_1_OutPipe",1, PipeFluidType.Petrol,     "Loading Arm 2 Outboard (Petrol)",    new Color(0.98f, 0.80f, 0.14f), "Outer quick-connect coupler flange locking onto the ship's yellow petrol manifold."),
                ("LoadingArm_2_InPipe", 2, PipeFluidType.MarineFuel, "Loading Arm 3 Inboard (Fuel)",       new Color(0.14f, 0.78f, 0.96f), "Articulated marine bunker arm bridging between jetty manifold and the vessel deck."),
                ("LoadingArm_2_OutPipe",2, PipeFluidType.MarineFuel, "Loading Arm 3 Outboard (Fuel)",      new Color(0.14f, 0.78f, 0.96f), "Outer QCDC flange head mated to the vessel's blue marine fuel line."),
            };

            foreach (var (pname, lineIdx, ftype, title, oilCol, desc) in pipeSpecs)
            {
                Transform pt = FindDeep(termRoot.transform, pname);
                if (pt == null) continue;
                var tp = pt.gameObject.AddComponent<TransparentPipeController>();
                tp.pipeName = title;
                tp.fluidType = ftype;
                tp.transparentFlowMaterial = mats["glassPipe"];
                tp.oilColor = oilCol;
                tp.baseFlowSpeed = isDelivery ? -2.6f : 2.6f;
                tp.autoTransparentWhenRunning = true;
                pipeMap[lineIdx].Add(tp);

                EnsureCollider(pt.gameObject);
                var ip = pt.gameObject.AddComponent<InspectablePart>();
                ip.partName = $"{termLabel} — {title}";
                ip.category = "CONNECTING PIPE";
                ip.description = desc + " Shows realistic moving liquid inside glass cutaway mode [T].";
                ip.specs = $"Fluid: {ftype}  •  Schedule 80 Steel  •  150 PSI Rated";
                ip.linkedPipe = tp;
            }

            // Build exact continuous flanged elbow pipes connecting EACH storage tank directly into its Valve_TankSide_A/B/C!
            BuildTankToValvePipelines(termRoot, termLabel, isDelivery, pipeMap, mats);

            // 2. Place 6 Realistic Continuous-Control Isolation Gate Valves between Storage Tanks & Ship Connecting Pipes!
            if (valveFbx != null)
            {
                var valveConfigs = new (string vname, string vid, Vector3 localPos, int lineIdx, string lineLabel, float psi)[] {
                    ("Valve_TankSide_A", isDelivery ? "V-201" : "V-101", new Vector3(36.0f, 4.65f, -1.2f), 0, "Crude Oil Line A", 152f),
                    ("Valve_TankSide_B", isDelivery ? "V-202" : "V-102", new Vector3(36.0f, 4.65f,  0.5f), 1, "Diesel Line B",    138f),
                    ("Valve_TankSide_C", isDelivery ? "V-203" : "V-103", new Vector3(36.0f, 4.65f,  2.2f), 2, "Marine Fuel Line C",126f),
                    ("Valve_ShipSide_A", isDelivery ? "V-204" : "V-104", new Vector3( 6.8f, 4.65f, -1.2f), 0, "Crude Oil Line A", 148f),
                    ("Valve_ShipSide_B", isDelivery ? "V-205" : "V-105", new Vector3( 6.8f, 4.65f,  0.5f), 1, "Diesel Line B",    134f),
                    ("Valve_ShipSide_C", isDelivery ? "V-206" : "V-106", new Vector3( 6.8f, 4.65f,  2.2f), 2, "Marine Fuel Line C",122f),
                };

                var valveHolder = new GameObject("IsolationValves");
                valveHolder.transform.SetParent(termRoot.transform, false);

                foreach (var (vname, vid, lpos, lineIdx, label, psi) in valveConfigs)
                {
                    GameObject vRoot = new GameObject(vname);
                    vRoot.transform.SetParent(valveHolder.transform, false);
                    vRoot.transform.localPosition = lpos;
                    vRoot.transform.localScale = Vector3.one * 1.48f;

                    GameObject vModel = (GameObject)PrefabUtility.InstantiatePrefab(valveFbx);
                    vModel.transform.SetParent(vRoot.transform, false);
                    RemapMaterials(vModel, mats);

                    var vc = vRoot.AddComponent<PipelineValveController>();
                    vc.valveId = vid;
                    vc.lineIndex = lineIdx;
                    vc.lineLabel = label;
                    vc.targetOpening = 1.0f;
                    vc.currentOpening = 1.0f;
                    vc.baseOperatingPsi = psi;
                    vc.controlledPipes = pipeMap[lineIdx].ToArray();

                    var bc = vRoot.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.55f, 0f);
                    bc.size = new Vector3(1.5f, 2.2f, 1.4f);

                    var ip = vRoot.AddComponent<InspectablePart>();
                    ip.partName = $"{termLabel} — Valve {vid} ({label})";
                    ip.category = "ISOLATION VALVE";
                    ip.description = vname.Contains("TankSide")
                        ? "Heavy cast-steel rising-stem gate valve isolating the onshore Oil Storage Tanks from the jetty trestle pipeline. Drag the manual slider (0%–100%) or press [Q]/[R]/[V]!"
                        : "Jetty manifold isolation valve right before the articulated Marine Loading Arm connecting to the oil tanker. Throttle manually 0%–100%!";
                    ip.specs = "Flanged API 600 Gate Valve  •  Class 300 Steel  •  PSI Gauge  •  LED Beacon";
                    ip.linkedValve = vc;
                }
            }

            // 3. Make all major Terminal Structures clickable & inspectable!
            AddInspectableChild(termRoot, "PumpHouse_Body", $"{termLabel} — Pump House & Control Room", "CONTROL FACILITY",
                "Houses high-capacity centrifugal cargo transfer pumps, SCADA pressure monitoring, emergency shutdown panels, and berth operators.",
                "Reinforced Masonry  •  Flow Capacity: 2,400 BBL/sec (Sim)  •  Roof Warning Beacon");
            AddInspectableChild(termRoot, "Jetty_Deck", $"{termLabel} — Concrete Loading Jetty", "BERTH STRUCTURE",
                "Deep-water pile-supported concrete platform engineered to berth coastal oil tankers alongside rubber fenders and mooring bollards.",
                "Footprint: 14 × 28 m  •  Deck Elev: +3.4 m  •  Steel-Cased Concrete Pilings");
            AddInspectableChild(termRoot, "Trestle_Deck", $"{termLabel} — Pipe Rack Trestle Causeway", "INFRASTRUCTURE",
                "Elevated concrete causeway carrying the color-coded oil pipelines safely across open water from the onshore tank pad to the berth.",
                "Span: 20.5 m  •  4 Parallel Lines  •  Safety Walkway & Guardrails");
            AddInspectableChild(termRoot, "Terminal_SignBoard", $"{termLabel} — Harbor Terminal Sign", "SIGNAGE",
                isDelivery ? "Destination port depot receiving delivered oil cargo from PETRO TITAN." : "Origin oil refinery terminal loading crude oil onto PETRO TITAN.",
                "High-Visibility Illuminated Marine Gantry Sign");
            AddInspectableChild(termRoot, "LoadingArm_0_Pedestal", $"{termLabel} — Loading Arm 1 (Crude)", "LOADING ARM",
                "Chiksan-style articulated marine loading arm pedestal with swivel turret and counterweight drum.",
                "Reach: 8.8 m  •  Quick-Connect/Disconnect Coupler (QCDC)", false, -1, true);
            AddInspectableChild(termRoot, "LoadingArm_1_Pedestal", $"{termLabel} — Loading Arm 2 (Diesel)", "LOADING ARM",
                "Balanced hydraulic distillate transfer arm matching the tanker's midships yellow manifold stub.",
                "Reach: 8.8 m  •  Swivel Joints  •  Auto-Heave Tracking", false, -1, true);
            AddInspectableChild(termRoot, "LoadingArm_2_Pedestal", $"{termLabel} — Loading Arm 3 (Fuel)", "LOADING ARM",
                "Articulated marine bunker arm bridging between jetty manifold and the vessel's blue flange.",
                "Reach: 8.8 m  •  Emergency Release Coupling", false, -1, true);
        }

        private static void SetupShipInspectionAndPipes(GameObject tanker, Dictionary<string, Material> mats)
        {
            // Make ship manifold & deck connecting pipes turn transparent with exact fluid animations!
            var shipPipes = new (string name, PipeFluidType ftype, string title, Color col, string desc)[] {
                ("Manifold_Red_Span",    PipeFluidType.CrudeOil,   "Ship Manifold — Crude Oil Line", new Color(0.86f, 0.34f, 0.06f), "Transverse amidships crossover pipe receiving dark crude oil from the jetty's red loading arm."),
                ("Manifold_Yellow_Span", PipeFluidType.Petrol,     "Ship Manifold — Petrol Line",    new Color(0.98f, 0.80f, 0.14f), "Transverse shimmering petrol crossover manifold connected to gate valves on port and starboard."),
                ("Manifold_Blue_Span",   PipeFluidType.MarineFuel, "Ship Manifold — Marine Fuel Line",new Color(0.14f, 0.78f, 0.96f), "Transverse marine fuel bunker manifold routing oil into forward and aft cargo tanks."),
                ("DeckPipe_CrudeA",      PipeFluidType.CrudeOil,   "Deck Pipeline — Crude A",        new Color(0.86f, 0.34f, 0.06f), "Longitudinal deck crude transfer pipe running along the centerline rack to the cargo tank domes."),
                ("DeckPipe_CrudeB",      PipeFluidType.CrudeOil,   "Deck Pipeline — Crude B",        new Color(0.76f, 0.28f, 0.05f), "Parallel return/discharge line distributing crude oil evenly across hull cargo bays."),
                ("DeckPipe_Fuel",        PipeFluidType.CrudeOil,   "Deck Pipeline — Heavy Fuel",     new Color(0.92f, 0.32f, 0.12f), "Dedicated heavy fuel oil distribution header spanning the length of the tank deck."),
                ("DeckPipe_Diesel",      PipeFluidType.Petrol,     "Deck Pipeline — Petrol / Diesel",new Color(0.98f, 0.80f, 0.14f), "High-grade refined petrol/diesel line equipped with bolted flanges and expansion loops."),
                ("DeckPipe_Ballast",     PipeFluidType.MarineFuel, "Deck Pipeline — Marine Fuel",    new Color(0.14f, 0.78f, 0.96f), "Marine bunker / ballast transfer line keeping hull draft and trim balanced during oil loading."),
            };

            foreach (var (pname, ftype, title, col, desc) in shipPipes)
            {
                Transform pt = FindDeep(tanker.transform, pname);
                if (pt == null) continue;
                var tp = pt.gameObject.AddComponent<TransparentPipeController>();
                tp.pipeName = title;
                tp.fluidType = ftype;
                tp.transparentFlowMaterial = mats["glassPipe"];
                tp.oilColor = col;
                tp.baseFlowSpeed = 2.4f;
                tp.autoTransparentWhenRunning = true;

                EnsureCollider(pt.gameObject);
                var ip = pt.gameObject.AddComponent<InspectablePart>();
                ip.partName = $"PETRO TITAN — {title}";
                ip.category = "SHIP PIPELINE";
                ip.description = desc + " Shows realistic moving liquid inside glass cutaway mode [T].";
                ip.specs = $"Fluid: {ftype}  •  Marine Steel/Glass Cutaway [T]";
                ip.linkedPipe = tp;
            }

            // Major Clickable Ship Parts
            var hull = AddInspectableChild(tanker, "Hull_Main", "PETRO TITAN — Oil Tanker Hull", "VESSEL HULL",
                "Double-hull coastal oil tanker painted in navy topsides, white waterline boot-top, and red antifouling lower hull. Draft sinks realistically as oil cargo fills!",
                "LOA: 48.0 m  •  Beam: 10.6 m  •  Capacity: 12,000 BBL  •  IMO 9842107");
            if (hull != null) hull.isShipHull = true;

            AddInspectableChild(tanker, "Super_BridgeCore", "Navigation Bridge & Wheelhouse", "BRIDGE / COMMAND",
                "Elevated panoramic command deck providing 360-degree harbor visibility, radar consoles, engine telegraph, and port/starboard bridge wings.",
                "Elevation: +15.1 m  •  Red/Green Wing Nav Lights  •  Satcom Radomes");
            AddInspectableChild(tanker, "Super_Funnel", "Engine Exhaust Funnel (Smokestack)", "PROPULSION",
                "Tapered livery smokestack venting twin marine diesel propulsion exhaust ducts behind the bridge.",
                "Height: +18.6 m  •  Twin Diesel Exhausts  •  Heat Shielded");
            AddInspectableChild(tanker, "Crane_House", "Deck Hose-Handling Crane", "CARGO HANDLING",
                "Hydraulic pedestal crane used to hoist heavy oil transfer hoses, spare valves, and deck cargo skids.",
                "Boom Length: 8.6 m  •  SWL: 12 Tonnes  •  360° Slewing Pedestal");
            AddInspectableChild(tanker, "Lifeboat_S", "Starboard Enclosed Lifeboat", "SAFETY",
                "Free-fall/davit-launched fire-protected SOLAS safety lifeboat painted high-visibility maritime orange.",
                "Capacity: 24 Crew  •  Self-Righting  •  Diesel Engine");
            AddInspectableChild(tanker, "Lifeboat_P", "Port Enclosed Lifeboat", "SAFETY",
                "Mirror port-side enclosed emergency evacuation boat suspended in yellow steel davits.",
                "Capacity: 24 Crew  •  Self-Righting  •  Diesel Engine");
            AddInspectableChild(tanker, "Stern_HelipadBase", "Aft Helipad Service Deck", "AVIATION",
                "Reinforced steel helipad platform for pilot boarding and offshore emergency medical evacuation.",
                "5.8 × 3.8 m Marking  •  Non-Slip Coating  •  Steel Support Struts");
            AddInspectableChild(tanker, "Hull_Forecastle", "Forecastle & Mooring Deck", "DECK STRUCTURE",
                "Raised flared bow deck housing anchor windlasses, chain stoppers, bollards, and forward mast.",
                "Bow Elev: +5.4 m  •  Twin Hall Stockless Anchors");
            AddInspectableChild(tanker, "RadarMast_Pole", "Radar & Communications Mast", "NAVIGATION",
                "Supports rotating X-band and S-band marine radar scanners, masthead steaming lights, and antennas.",
                "Top Elev: +22.5 m  •  Dual Rotating Scanners");
            AddInspectableChild(tanker, "Deck_ISOTank_S_Tank", "ISO Oil Tank Container (Starboard)", "OIL CARGO",
                "20ft pressure-rated tank container in steel ISO frame carrying specialty petroleum additives/lubricants.",
                "Stainless Cylindrical Vessel  •  Reinforced Corner Castings");
            AddInspectableChild(tanker, "Deck_ISOTank_P_Tank", "ISO Oil Tank Container (Port)", "OIL CARGO",
                "Deck-secured chemical/refined oil ISO tank container supplementing the main hull cargo tanks.",
                "Stainless Cylindrical Vessel  •  Reinforced Corner Castings");
            AddInspectableChild(tanker, "Propeller_Hub", "4-Blade Bronze Propeller", "PROPULSION",
                "Submerged phosphor-bronze main screw rotating proportional to engine throttle speed.",
                "Diameter: ~2.1 m  •  4 Fixed Pitch Blades");
            AddInspectableChild(tanker, "Rudder_Blade", "Hydrofoil Steering Rudder", "STEERING",
                "Balanced streamlined rudder blade turning smoothly behind the propeller wash.",
                "Max Deflection: ±34°  •  Electro-Hydraulic Gear");
        }

        private static InspectablePart AddInspectableChild(GameObject root, string childName, string partName,
            string category, string description, string specs, bool isCargoTank = false, int tankIdx = -1, bool isLoadingArm = false)
        {
            Transform t = FindDeep(root.transform, childName);
            if (t == null) return null;
            EnsureCollider(t.gameObject);
            var ip = t.gameObject.GetComponent<InspectablePart>() ?? t.gameObject.AddComponent<InspectablePart>();
            ip.partName = partName;
            ip.category = category;
            ip.description = description;
            ip.specs = specs;
            ip.isCargoTank = isCargoTank;
            ip.tankIndex = tankIdx;
            ip.isLoadingArm = isLoadingArm;
            return ip;
        }

        private static void EnsureCollider(GameObject go)
        {
            if (go.GetComponent<Collider>() != null) return;
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size + Vector3.one * 0.25f;
            }
            else
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(4f, 4f, 4f);
            }
        }

        private static void ReplaceTerminalTanksWithReferenceModel(GameObject termRoot, bool isDelivery, Dictionary<string, Material> mats)
        {
            string termLabel = isDelivery ? "Port Depot B" : "Refinery A";
            GameObject refTankFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/LargeOilTank/Large_Oil_Storage_Tank.fbx");
            if (refTankFbx == null)
            {
                Debug.LogWarning("[OilTanker3D] Large_Oil_Storage_Tank.fbx not found; keeping original tanks.");
                return;
            }

            // Hide original procedural tanks cleanly (safe on prefab instances)
            foreach (string oldName in new[] { "OilTank_Crude_A", "OilTank_Crude_B", "OilTank_Fuel_C" })
            {
                Transform oldT = FindDeep(termRoot.transform, oldName);
                if (oldT != null) oldT.gameObject.SetActive(false);
            }

            var holder = new GameObject("RealisticOilStorageTanks");
            holder.transform.SetParent(termRoot.transform, false);

            var specs = new (string name, string title, string desc, string spec, Vector3 localPos, float scale, float yaw, int tankIdx)[] {
                ("RefTank_Crude_A", $"{termLabel} — Crude Oil Storage Tank A",
                 "Heavy weathered industrial steel storage tank (CHEM-TEC spec) equipped with caged safety ladder, roof vent risers, perimeter guardrail, bolted side ports, and support cradle.",
                 "Diameter: 14.8 m  •  Height: 14.3 m  •  Capacity: 45,000 BBL  •  2K PBR Riveted Steel",
                 new Vector3(55.5f, 3.40f, -13.5f), 0.94f, -22f, 0),
                ("RefTank_Crude_B", $"{termLabel} — Crude Oil Storage Tank B",
                 "Secondary heavy industrial crude buffer tank connected to the concrete bund manifold to regulate surge pressure during tanker pumping.",
                 "Diameter: 14.8 m  •  Height: 14.3 m  •  Capacity: 45,000 BBL  •  2K PBR Riveted Steel",
                 new Vector3(55.5f, 3.40f,   4.5f), 0.94f,  -8f, 1),
                ("RefTank_Fuel_C",  $"{termLabel} — Marine Fuel Storage Tank C",
                 "Industrial marine bunker fuel storage tank supplying refined fuel oil directly through the bund header and valve station.",
                 "Diameter: 11.7 m  •  Height: 11.3 m  •  Capacity: 28,000 BBL  •  2K PBR Riveted Steel",
                 new Vector3(64.5f, 3.40f,  17.5f), 0.74f, -32f, 2),
            };

            foreach (var (name, title, desc, spec, lpos, scale, yaw, idx) in specs)
            {
                GameObject tRoot = new GameObject(name);
                tRoot.transform.SetParent(holder.transform, false);
                tRoot.transform.localPosition = lpos;
                tRoot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                tRoot.transform.localScale = Vector3.one * scale;

                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(refTankFbx);
                model.name = "TankModel";
                model.transform.SetParent(tRoot.transform, false);
                RemapMaterials(model, mats);

                // Compute exact local bounds across rendered mesh so tank rests flush on concrete pad (y = 3.40)
                var rend = model.GetComponentInChildren<Renderer>();
                if (rend != null)
                {
                    // Adjust Y slightly so tank bottom sits squarely on pad
                    float localBottomY = tRoot.transform.InverseTransformPoint(new Vector3(rend.bounds.center.x, rend.bounds.min.y, rend.bounds.center.z)).y;
                    model.transform.localPosition += new Vector3(0f, -localBottomY, 0f);

                    // Exact rotation-independent collider covering the 15.8 x 15.2 x 14.3m cylindrical tank
                    var cap = tRoot.AddComponent<BoxCollider>();
                    cap.size = new Vector3(14.8f, 15.2f, 14.2f);
                    cap.center = new Vector3(0.4f, 7.6f, 0.3f);
                }

                var ip = tRoot.AddComponent<InspectablePart>();
                ip.partName = title;
                ip.category = "STORAGE TANK";
                ip.description = desc;
                ip.specs = spec;
                ip.isCargoTank = true;
                ip.tankIndex = idx;
            }
        }

        private static void BuildTankToValvePipelines(GameObject termRoot, string termLabel, bool isDelivery,
            Dictionary<int, List<TransparentPipeController>> pipeMap, Dictionary<string, Material> mats)
        {
            // Hide legacy short stub pipes so ZERO floating gaps remain
            foreach (string oldStub in new[] { "BundPipe_Header", "BundPipe_JoinA", "BundPipe_ToC" })
            {
                Transform st = FindDeep(termRoot.transform, oldStub);
                if (st != null) st.gameObject.SetActive(false);
            }

            var holder = new GameObject("TankToValvePipelines");
            holder.transform.SetParent(termRoot.transform, false);

            void AddPipeRun(string runName, int lineIdx, PipeFluidType ftype, Color oilCol, Material opaqueMat, Vector3[] pts)
            {
                string fluidName = ftype == PipeFluidType.CrudeOil ? "Crude Oil" : (ftype == PipeFluidType.Petrol ? "Petrol" : "Marine Fuel");
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    Vector3 a = pts[i];
                    Vector3 b = pts[i + 1];
                    Vector3 diff = b - a;
                    float len = diff.magnitude;
                    if (len < 0.05f) continue;

                    var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cyl.name = $"{runName}_Seg{i}";
                    cyl.transform.SetParent(holder.transform, false);
                    cyl.transform.localPosition = (a + b) * 0.5f;
                    cyl.transform.localRotation = Quaternion.FromToRotation(Vector3.up, diff.normalized);
                    cyl.transform.localScale = new Vector3(0.46f, len * 0.5f, 0.46f);
                    cyl.GetComponent<Renderer>().sharedMaterial = opaqueMat;
                    Object.DestroyImmediate(cyl.GetComponent<Collider>());
                    var bc = cyl.AddComponent<BoxCollider>();
                    bc.size = new Vector3(1.1f, 2.0f, 1.1f);

                    var tp = cyl.AddComponent<TransparentPipeController>();
                    tp.pipeName = $"{fluidName} Tank Link";
                    tp.fluidType = ftype;
                    tp.opaqueMaterial = opaqueMat;
                    tp.transparentFlowMaterial = mats["glassPipe"];
                    tp.oilColor = oilCol;
                    tp.baseFlowSpeed = isDelivery ? -2.6f : 2.6f;
                    tp.autoTransparentWhenRunning = true;
                    pipeMap[lineIdx].Add(tp);

                    var ip = cyl.AddComponent<InspectablePart>();
                    ip.partName = $"{termLabel} — {fluidName} Tank-to-Valve Pipe";
                    ip.category = "CONNECTING PIPE";
                    ip.description = $"Continuous flanged pipeline routing {fluidName} directly between the storage tank wall port and its manual isolation gate valve.";
                    ip.specs = $"Fluid: {fluidName}  •  Flanged Steel/Glass Cutaway [T]  •  150 PSI";
                    ip.linkedPipe = tp;
                }

                // Steel elbow joints & tank-wall flange collar for watertight industrial realism
                for (int i = 0; i < pts.Length; i++)
                {
                    var j = GameObject.CreatePrimitive(i == 0 ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
                    j.name = $"{runName}_{(i == 0 ? "TankFlange" : "Elbow" + i)}";
                    j.transform.SetParent(holder.transform, false);
                    j.transform.localPosition = pts[i];
                    if (i == 0)
                    {
                        j.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        j.transform.localScale = new Vector3(0.92f, 0.16f, 0.92f);
                    }
                    else
                    {
                        j.transform.localScale = Vector3.one * 0.48f;
                    }
                    j.GetComponent<Renderer>().sharedMaterial = mats["Mat_ValveFlange"];
                    Object.DestroyImmediate(j.GetComponent<Collider>());
                }
            }

            // Line A — CRUDE OIL: Tank A wall (x=48.6, z=-13.5) -> Elbow -> Valve_TankSide_A (x=36.0, z=-1.2)
            AddPipeRun("TankLink_CrudeA", 0, PipeFluidType.CrudeOil, new Color(0.86f, 0.34f, 0.06f), mats["Mat_TermPipeRed"], new[] {
                new Vector3(48.6f, 4.65f, -13.5f),
                new Vector3(42.2f, 4.65f, -13.5f),
                new Vector3(42.2f, 4.65f,  -1.2f),
                new Vector3(36.0f, 4.65f,  -1.2f),
            });

            // Line B — PETROL: Tank B wall (x=48.6, z=4.2) -> Elbow -> Valve_TankSide_B (x=36.0, z=0.5)
            AddPipeRun("TankLink_PetrolB", 1, PipeFluidType.Petrol, new Color(0.98f, 0.80f, 0.14f), mats["Mat_TermYellow"], new[] {
                new Vector3(48.6f, 4.65f, 4.2f),
                new Vector3(44.8f, 4.65f, 4.2f),
                new Vector3(44.8f, 4.65f, 0.5f),
                new Vector3(36.0f, 4.65f, 0.5f),
            });

            // Line C — MARINE FUEL: Tank C wall (x=59.2, z=17.2) -> Elbow -> Valve_TankSide_C (x=36.0, z=2.2)
            AddPipeRun("TankLink_FuelC", 2, PipeFluidType.MarineFuel, new Color(0.14f, 0.78f, 0.96f), mats["Mat_TermPipeBlue"], new[] {
                new Vector3(59.2f, 4.65f, 17.2f),
                new Vector3(47.2f, 4.65f, 17.2f),
                new Vector3(47.2f, 4.65f,  2.2f),
                new Vector3(36.0f, 4.65f,  2.2f),
            });
        }

        private static void EnsureTerminalSolidColliders(GameObject termRoot)
        {
            string[] solids = {
                "TankPad_Top", "TankPad_Foundation", "Bund_Wall_W", "Bund_Wall_E", "Bund_Wall_N", "Bund_Wall_S",
                "Dolphin_Cap_-1", "Dolphin_Cap_1", "Catwalk_Deck_-1", "Catwalk_Deck_1",
                "Manifold_GantryBase", "SignBacking", "Pad_ISOTank_0_Cyl", "Pad_ISOTank_1_Cyl"
            };
            foreach (string s in solids)
            {
                Transform t = FindDeep(termRoot.transform, s);
                if (t != null) EnsureCollider(t.gameObject);
            }
        }

        private static void SetupDigitalTwinObstaclesAndSensors(GameObject termA, GameObject termB, DigitalTwinMonitor dtMon, Dictionary<string, Material> mats)
        {
            string[] allValveNames = {
                "Valve_TankSide_A", "Valve_TankSide_B", "Valve_TankSide_C",
                "Valve_ShipSide_A", "Valve_ShipSide_B", "Valve_ShipSide_C"
            };
            var listA = new List<PipelineValveController>();
            var listB = new List<PipelineValveController>();
            foreach (string vn in allValveNames)
            {
                var vtA = termA.transform.Find("IsolationValves/" + vn);
                if (vtA != null) listA.Add(vtA.GetComponent<PipelineValveController>());
                var vtB = termB != null ? termB.transform.Find("IsolationValves/" + vn) : null;
                if (vtB != null) listB.Add(vtB.GetComponent<PipelineValveController>());
            }
            dtMon.portAValves = listA.ToArray();
            dtMon.portBValves = listB.ToArray();
            dtMon.terminalValves = listA.Count >= 3 ? new[] { listA[0], listA[1], listA[2] } : listA.ToArray();

            var holder = new GameObject("DigitalTwin_ObstaclesAndSensors");
            holder.transform.SetParent(termA.transform, false);

            // 1. SMART IoT SENSOR NODES clamped along Refinery A trestle pipelines
            var sensorSpecs = new (string name, Vector3 pos, string role, string spec)[] {
                ("SensorNode_Pressure", new Vector3(31.5f, 5.25f, -1.2f), "Pressure Transducer (PT-101)", "Range: 0–300 PSI  •  LoRaWAN 1 Hz Telemetry"),
                ("SensorNode_Flow",     new Vector3(23.5f, 5.25f,  0.5f), "Ultrasonic Flowmeter (FT-102)", "Range: 0–5,000 BBL/h  •  Clamp-On Non-Intrusive"),
                ("SensorNode_Acoustic", new Vector3(16.0f, 5.25f,  2.2f), "Acoustic Emission Sensor (AE-103)", "Bandwidth: 20–400 kHz  •  Early Leak Detection"),
                ("SensorNode_Thermal",  new Vector3(11.0f, 5.25f, -1.2f), "IR Thermal & Vibration Node (TT-104)", "Range: -20 to 120°C  •  3-Axis MEMS Accelerometer"),
            };
            var leds = new List<GameObject>();
            foreach (var (sname, spos, role, spec) in sensorSpecs)
            {
                var sRoot = new GameObject(sname);
                sRoot.transform.SetParent(holder.transform, false);
                sRoot.transform.localPosition = spos;

                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(sRoot.transform, false);
                box.transform.localScale = new Vector3(0.55f, 0.42f, 0.42f);
                box.GetComponent<Renderer>().sharedMaterial = mats["Mat_SensorBox"];
                Object.DestroyImmediate(box.GetComponent<Collider>());

                var ant = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ant.transform.SetParent(sRoot.transform, false);
                ant.transform.localPosition = new Vector3(0f, 0.48f, 0f);
                ant.transform.localScale = new Vector3(0.05f, 0.36f, 0.05f);
                ant.GetComponent<Renderer>().sharedMaterial = mats["Mat_Steel"];
                Object.DestroyImmediate(ant.GetComponent<Collider>());

                var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                led.name = sname + "_LED";
                led.transform.SetParent(sRoot.transform, false);
                led.transform.localPosition = new Vector3(0f, 0.88f, 0f);
                led.transform.localScale = Vector3.one * 0.24f;
                led.GetComponent<Renderer>().sharedMaterial = mats["Mat_SensorLed"];
                Object.DestroyImmediate(led.GetComponent<Collider>());
                leds.Add(led);

                var bc = sRoot.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.35f, 0f);
                bc.size = new Vector3(0.95f, 1.35f, 0.95f);
                var ip = sRoot.AddComponent<InspectablePart>();
                ip.partName = role;
                ip.category = "IOT SENSOR NODE";
                ip.description = "Wireless Digital Twin edge sensor streaming live hydraulic, thermal, and acoustic diagnostics to the fault prediction engine.";
                ip.specs = spec;
                ip.isSensorNode = true;
            }
            dtMon.sensorLedObjects = leds.ToArray();

            // 2. INTERNAL BLOCKAGE / WAX & SLUDGE PLUG (lodged visibly INSIDE transparent Line A pipe!)
            var plug = new GameObject("Obstacle_BlockagePlug");
            plug.transform.SetParent(holder.transform, false);
            plug.transform.localPosition = new Vector3(24.5f, 4.65f, -1.2f);
            for (int ri = -1; ri <= 1; ri++)
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.transform.SetParent(plug.transform, false);
                cyl.transform.localPosition = new Vector3(ri * 0.72f, 0f, 0f);
                cyl.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                cyl.transform.localScale = new Vector3(0.32f, 0.42f, 0.32f);
                cyl.GetComponent<Renderer>().sharedMaterial = mats["Mat_BlockageSludge"];
                Object.DestroyImmediate(cyl.GetComponent<Collider>());
            }
            var pbc = plug.AddComponent<BoxCollider>();
            pbc.size = new Vector3(2.4f, 0.9f, 0.9f);
            var pip = plug.AddComponent<InspectablePart>();
            pip.partName = "Internal Wax / Sludge Blockage Plug";
            pip.category = "PIPELINE FAULT";
            pip.description = "Simulated solid paraffin/sludge obstruction lodged inside transparent Crude Oil Line A, choking flow by ~65% and spiking upstream pressure.";
            pip.specs = "Obstruction: 65% Cross-Section  •  Early ΔP Signature Triggered";
            pip.isObstacle = true;
            plug.SetActive(false);
            dtMon.blockagePlugModel = plug;

            // 3. CORROSION / PITTING COLLAR (rust clamp sitting right on Line A pipe!)
            var corr = new GameObject("Obstacle_CorrosionCollar");
            corr.transform.SetParent(holder.transform, false);
            corr.transform.localPosition = new Vector3(14.5f, 4.65f, -1.2f);
            var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sleeve.transform.SetParent(corr.transform, false);
            sleeve.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            sleeve.transform.localScale = new Vector3(0.62f, 0.95f, 0.62f);
            sleeve.GetComponent<Renderer>().sharedMaterial = mats["Mat_RustCorrosion"];
            Object.DestroyImmediate(sleeve.GetComponent<Collider>());
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.transform.SetParent(corr.transform, false);
                ring.transform.localPosition = new Vector3(sx * 0.92f, 0f, 0f);
                ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                ring.transform.localScale = new Vector3(0.70f, 0.12f, 0.70f);
                ring.GetComponent<Renderer>().sharedMaterial = mats["Mat_HazardCone"];
                Object.DestroyImmediate(ring.GetComponent<Collider>());
            }
            var cbc = corr.AddComponent<BoxCollider>();
            cbc.size = new Vector3(2.1f, 0.95f, 0.95f);
            var cip = corr.AddComponent<InspectablePart>();
            cip.partName = "Pipeline Corrosion & Pitting Fault";
            cip.category = "PIPELINE FAULT";
            cip.description = "External chloride-induced wall-thinning & pitting corrosion band. Digital Twin predicts reduced Remaining Useful Life (RUL).";
            cip.specs = "Wall Thickness Loss: 34%  •  Acoustic / Thermal Signature Elevated";
            cip.isObstacle = true;
            corr.SetActive(false);
            dtMon.corrosionCollarModel = corr;

            // 4. OIL LEAK / SPRAY PLUME FAULT (slick puddle + containment ring + active spray jet!)
            var leakGrp = new GameObject("Obstacle_OilLeakFault");
            leakGrp.transform.SetParent(holder.transform, false);
            leakGrp.transform.localPosition = new Vector3(19.0f, 3.45f, -1.2f);
            var slick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            slick.transform.SetParent(leakGrp.transform, false);
            slick.transform.localScale = new Vector3(3.6f, 0.04f, 2.8f);
            slick.GetComponent<Renderer>().sharedMaterial = mats["Mat_OilSlick"];
            Object.DestroyImmediate(slick.GetComponent<Collider>());

            // Active pressurized oil spray particle jet (auto-stops when Valve V-101 is closed to 0%!)
            var jetGo = new GameObject("OilLeakSprayJet");
            jetGo.transform.SetParent(leakGrp.transform, false);
            jetGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            jetGo.transform.localRotation = Quaternion.Euler(-48f, -18f, 0f);
            var ps = jetGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.gravityModifier = 1.6f;
            main.startColor = new Color(0.95f, 0.42f, 0.06f, 0.90f);
            var em = ps.emission;
            em.rateOverTime = 55f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.08f;
            var pr = jetGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mats["foam"];
            dtMon.oilLeakParticles = ps;

            var lbc = leakGrp.AddComponent<BoxCollider>();
            lbc.center = new Vector3(0f, 0.8f, 0f);
            lbc.size = new Vector3(3.4f, 1.9f, 2.6f);
            var lip = leakGrp.AddComponent<InspectablePart>();
            lip.partName = "Active Flange Oil Leak Fault";
            lip.category = "CRITICAL FAULT";
            lip.description = "Pressurized crude oil spray leaking from a cracked trestle flange! Close Tank Valve V-101 to 0% manually to immediately isolate and halt the spray.";
            lip.specs = "Leak Severity: HIGH  •  Spill Containment Triggered";
            lip.isObstacle = true;
            leakGrp.SetActive(false);
            dtMon.oilLeakGroup = leakGrp;

            // 5. DROPPED CARGO OBSTACLE across pipe rack trestle + safety cones!
            var crateGrp = new GameObject("Obstacle_DroppedCrate");
            crateGrp.transform.SetParent(holder.transform, false);
            crateGrp.transform.localPosition = new Vector3(28.5f, 4.45f, -0.6f);
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.SetParent(crateGrp.transform, false);
            crate.transform.localRotation = Quaternion.Euler(8f, 22f, -12f);
            crate.transform.localScale = new Vector3(2.4f, 2.1f, 2.2f);
            crate.GetComponent<Renderer>().sharedMaterial = mats["Mat_CrateSteel"];
            Object.DestroyImmediate(crate.GetComponent<Collider>());
            // 4 Orange Hazard Safety Cones flanking crate
            Vector3[] coneOffsets = { new(-1.8f,-0.6f,-1.6f), new(1.8f,-0.6f,-1.6f), new(-1.8f,-0.6f,1.6f), new(1.8f,-0.6f,1.6f) };
            for (int ci = 0; ci < coneOffsets.Length; ci++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.transform.SetParent(crateGrp.transform, false);
                cone.transform.localPosition = coneOffsets[ci];
                cone.transform.localScale = new Vector3(0.45f, 0.48f, 0.45f);
                cone.GetComponent<Renderer>().sharedMaterial = mats["Mat_HazardCone"];
                Object.DestroyImmediate(cone.GetComponent<Collider>());
            }
            var kbc = crateGrp.AddComponent<BoxCollider>();
            kbc.size = new Vector3(2.8f, 2.4f, 2.8f);
            var kip = crateGrp.AddComponent<InspectablePart>();
            kip.partName = "Dropped Cargo Impact Obstacle";
            kip.category = "PIPELINE OBSTACLE";
            kip.description = "External dropped steel cargo container resting against the elevated trestle pipelines, simulating third-party mechanical impact danger.";
            kip.specs = "Mass: ~4.2 Tonnes  •  Structural Vibration & Stress Detected";
            kip.isObstacle = true;
            crateGrp.SetActive(false);
            dtMon.droppedCrateObstacle = crateGrp;
        }

        private static void CreateHarborObstacles(Dictionary<string, Material> mats)
        {
            var holder = new GameObject("HarborObstacles");
            (string name, Vector3 pos, string title, string desc, string spec, Material mat, Vector3 scale)[] obs = {
                ("Obstacle_FloatingDebrisRaft", new Vector3(-20f, 0f, 26f),
                 "Floating Cargo Debris Obstacle", "Drifting timber & drum hazard raft in the main oil tanker fairway. Ship proximity radar alerts when approaching.",
                 "Category: Channel Hazard  •  Solid Physics Collider", mats["Mat_DebrisWood"], new Vector3(4.2f, 0.9f, 2.8f)),
                ("Obstacle_SpillContainmentBoom", new Vector3(-28f, 0f, 68f),
                 "Oil Spill Containment Barrier Boom", "Bright orange floating marine boom barrier isolating harbor surface water from oil sheen dispersion.",
                 "Length: 6.5 m Segment  •  Solid Buoyant Barrier", mats["Mat_HazardCone"], new Vector3(6.8f, 0.85f, 1.1f)),
                ("Obstacle_MaintenanceFloat", new Vector3(-36f, 0f, 108f),
                 "Channel Maintenance Barge Obstacle", "Stationary service float with steel equipment skid restricting port channel clearance.",
                 "Solid Physics Collider  •  Hazard Marker Lighting", mats["Mat_CrateSteel"], new Vector3(5.2f, 1.4f, 3.2f)),
            };
            foreach (var (name, pos, title, desc, spec, mat, scale) in obs)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(holder.transform, false);
                go.transform.position = pos;
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = mat;

                // Top orange warning beacon light
                var bcn = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bcn.transform.SetParent(go.transform, false);
                bcn.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                bcn.transform.localScale = new Vector3(0.45f / scale.x, 0.45f / scale.y, 0.45f / scale.z);
                bcn.GetComponent<Renderer>().sharedMaterial = mats["Mat_BeaconAmber"];
                Object.DestroyImmediate(bcn.GetComponent<Collider>());

                var buoy = go.AddComponent<BuoyancyFloat>();
                buoy.halfLength = scale.z * 0.45f;
                buoy.halfBeam = scale.x * 0.45f;
                buoy.verticalOffset = 0.25f;

                var ip = go.AddComponent<InspectablePart>();
                ip.partName = title;
                ip.category = "HARBOR OBSTACLE";
                ip.description = desc;
                ip.specs = spec;
                ip.isObstacle = true;
            }
        }

        private static void BumpShadowDistance()
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp != null && rp.shadowDistance < 180f)
            {
                rp.shadowDistance = 180f;
                EditorUtility.SetDirty(rp);
            }
        }

        private static void SavePrefab(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction);
        }

        private static void RegisterSceneInBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(path, true) };
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.path != path) list.Add(s);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            foreach (Transform c in root)
            {
                var found = FindDeep(c, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
