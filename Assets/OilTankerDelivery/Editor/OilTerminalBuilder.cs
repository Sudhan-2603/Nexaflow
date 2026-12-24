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

            SetupLightingAndEnvironment();
            var waterSurface = CreateOcean();
            CreateCoastalIslands(mats);

            // Terminal A — Refinery Load Dock (berth face at x = +12, facing West -X)
            GameObject termA = CreateTerminalInstance("RefineryTerminal_A", new Vector3(12f, 0f, 0f), 0f, false, mats);
            var armsA = termA.AddComponent<LoadingArmAnimator>();
            armsA.flowColor = new Color(1.0f, 0.62f, 0.12f, 1f);
            armsA.flowDirection = 1f;
            AttachFlowTubes(termA, armsA, mats["oilFlowAmber"], false);

            // Terminal B — Port Oil Delivery Depot (berth face at x = -56, rotated 180 -> facing East +X)
            GameObject termB = CreateTerminalInstance("DeliveryPortTerminal_B", new Vector3(-56f, 0f, 148f), 180f, true, mats);
            var armsB = termB.AddComponent<LoadingArmAnimator>();
            armsB.flowColor = new Color(0.16f, 0.94f, 0.56f, 1f);
            armsB.flowDirection = -1f;
            AttachFlowTubes(termB, armsB, mats["oilFlowEmerald"], true);

            // Berth Markers & Glowing Zone Rings on water
            GameObject berthA = new GameObject("BerthMarker_RefineryA");
            berthA.transform.position = new Vector3(5.2f, 0f, 0f);
            berthA.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            var ringA = CreateZoneRing("ZoneRing_RefineryA", new Vector3(5.2f, 0.28f, 0f), 11.0f, mats["zoneAmber"]);

            GameObject berthB = new GameObject("BerthMarker_DeliveryPortB");
            berthB.transform.position = new Vector3(-49.2f, 0f, 148f);
            berthB.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var ringB = CreateZoneRing("ZoneRing_DeliveryPortB", new Vector3(-49.2f, 0.28f, 148f), 11.0f, mats["zoneEmerald"]);

            // PETRO TITAN Oil Tanker Ship docked beside Refinery A
            GameObject tanker = CreateOilTankerInstance(new Vector3(5.2f, 0f, 0f), 0f, mats);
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
            urpCam.renderPostProcessing = false;
            camGo.AddComponent<AudioListener>();

            var orbit = camGo.AddComponent<OrbitCameraController>();
            orbit.target = tanker.transform;
            // Pre-position camera at gorgeous hero angle for immediate Scene/Game view impact
            Vector3 heroTarget = tanker.transform.position + new Vector3(14f, 5f, 2f);
            Vector3 heroEye = heroTarget - (Quaternion.Euler(19f, -134f, 0f) * Vector3.forward) * 68f;
            camGo.transform.position = heroEye;
            camGo.transform.rotation = Quaternion.LookRotation(heroTarget - heroEye, Vector3.up);

            // Cargo Delivery Manager + HUD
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
                "sign_refinery_load.png", "sign_delivery_port.png", "helipad_deck.png"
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
                "ISOTankContainer.fbx", "ChannelBuoy_Red.fbx", "ChannelBuoy_Green.fbx"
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

            // Coastal Islands
            MakeLit("Mat_IslandRock",     new Color(0.34f, 0.31f, 0.27f), 0f, 0.10f);
            MakeLit("Mat_IslandGrass",    new Color(0.26f, 0.36f, 0.22f), 0f, 0.12f);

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

            // Berth Zone Ring Materials (transparent additive glow)
            dict["zoneAmber"] = MakeUnlitTransparent("Mat_ZoneAmber", unlit, new Color(1.0f, 0.66f, 0.12f, 0.42f));
            dict["zoneEmerald"] = MakeUnlitTransparent("Mat_ZoneEmerald", unlit, new Color(0.14f, 0.96f, 0.56f, 0.42f));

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
            model.transform.SetParent(root.transform, false);
            RemapMaterials(model, mats);

            // Auto-orient verification: ensure Bow_Mast is toward +Z forward!
            Transform bowMast = FindDeep(model.transform, "Bow_Mast");
            if (bowMast != null && root.transform.InverseTransformPoint(bowMast.position).z < 0f)
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Physics collider for clear selection / bounds
            var boxCol = root.AddComponent<BoxCollider>();
            boxCol.center = new Vector3(0f, 2.5f, 0f);
            boxCol.size = new Vector3(10.6f, 8.0f, 47.0f);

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
            model.transform.SetParent(root.transform, false);
            RemapMaterials(model, mats);

            // Auto-orient check: ensure TankPad_Top is toward local +X (away from berth edge x=0)!
            Transform tankPad = FindDeep(model.transform, "TankPad_Top");
            if (tankPad != null && root.transform.InverseTransformPoint(tankPad.position).x < 0f)
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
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
            (string n, Vector3 p, Vector3 s)[] islands = {
                ("Island_EastBack",  new Vector3(165f, -4f,  45f), new Vector3(115f, 34f, 160f)),
                ("Island_EastSouth", new Vector3(135f, -5f, -155f), new Vector3(95f, 26f, 105f)),
                ("Island_WestBack",  new Vector3(-205f, -4f, 155f), new Vector3(120f, 38f, 145f)),
                ("Island_NorthHead", new Vector3(-20f, -5f,  295f), new Vector3(165f, 28f, 92f)),
            };
            foreach (var (n, p, s) in islands)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = n;
                go.transform.SetParent(holder.transform, false);
                go.transform.position = p;
                go.transform.localScale = s;
                go.GetComponent<Renderer>().sharedMaterial = mats["Mat_IslandRock"];

                var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cap.name = n + "_Vegetation";
                cap.transform.SetParent(holder.transform, false);
                cap.transform.position = p + new Vector3(0f, s.y * 0.24f, 0f);
                cap.transform.localScale = new Vector3(s.x * 0.86f, s.y * 0.68f, s.z * 0.86f);
                cap.GetComponent<Renderer>().sharedMaterial = mats["Mat_IslandGrass"];
            }
        }

        private static void SetupLightingAndEnvironment()
        {
            // Warm crisp maritime late-afternoon directional sun
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.4f;
            sun.color = new Color(1.0f, 0.94f, 0.84f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(34f, -138f, 0f);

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
                skyMat.SetFloat("_SunSize", 0.045f);
                skyMat.SetFloat("_AtmosphereThickness", 0.95f);
                skyMat.SetColor("_SkyTint", new Color(0.46f, 0.68f, 0.92f));
                skyMat.SetColor("_GroundColor", new Color(0.32f, 0.48f, 0.60f));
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
