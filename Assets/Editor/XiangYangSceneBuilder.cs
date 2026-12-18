using System;
using System.IO;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;
using ByteDance.PICO.SpatialAdapter.Exporter.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using XiangYang.Input;
using XiangYang.Sim;
using XiangYang.Visual;

namespace XiangYang.Editor
{
    /// <summary>
    /// Zero-click batchmode scene baker, automated verifier, and Android APK exporter for 《向阳》(XiangYang / Sunroom).
    /// Entry points (-executeMethod):
    /// - XiangYang.Editor.XiangYangSceneBuilder.BuildSceneOnly
    /// - XiangYang.Editor.XiangYangSceneBuilder.VerifyOnly
    /// - XiangYang.Editor.XiangYangSceneBuilder.BuildAndVerify
    /// </summary>
    public static class XiangYangSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/XiangYangMain.unity";
        private const string GeneratedRoot = "Assets/XiangYang/Generated";
        private const string MaterialsDir = GeneratedRoot + "/Materials";
        private const string TexturesDir = GeneratedRoot + "/Textures";
        private const string MeshesDir = GeneratedRoot + "/Meshes";
        private const string HeroModelsDir = "Assets/XiangYang/Models";
        private const string HeroTexturesDir = "Assets/XiangYang/Textures/Hero";
        private const string ArchTexturesDir = "Assets/XiangYang/Textures/Arch";
        private const string AppIconPath = GeneratedRoot + "/AppIcon_1024.png";
        private const string DefaultApkPath = "Builds/p5-xiangyang-debug.apk";

        private const string UnconstrainedCameraConfigPath =
            "Packages/com.bytedance.pico.spatialadapter/Resources/Default Unconstrained Spatial Camera Configuration.asset";
        private const string SharedVolumeCameraConfigPath = GeneratedRoot + "/XiangYangSharedVolumeConfig.asset";
        private const string RuntimeSettingsPath = "Assets/Settings/SpatialAdapterRuntimeSettings.asset";
        private const string ExporterSettingsPath = "Assets/Editor/SpatialAdapterExporterSettings.asset";

        [MenuItem("XiangYang/1. Build Scene Only")]
        public static void BuildSceneOnly()
        {
            BuildSceneInternal();
        }

        [MenuItem("XiangYang/2. Verify All Gates")]
        public static void VerifyOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            XiangYangController ctrl = UnityEngine.Object.FindFirstObjectByType<XiangYangController>();
            XiangYangVerifier.RunAllGates(ctrl);
        }

        [MenuItem("XiangYang/3. Build, Verify & Export APK")]
        public static void BuildAndVerify()
        {
            XiangYangController ctrl = BuildSceneInternal();
            XiangYangVerifier.RunAllGates(ctrl);

            // Re-save scene after verification restores default hero pose cleanly
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();

            EnsureAndroidPlayerSettings();

            string apkPath = ResolveBuildOutputPath();
            string apkDir = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(apkDir) && !Directory.Exists(apkDir))
                Directory.CreateDirectory(apkDir);

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                // BuildOptions.None -> NO Development profiler INTERNET permission injected; pure offline debug-signed APK!
                options = BuildOptions.None
            };

            Debug.Log($"[XiangYangSceneBuilder] Starting Android APK export to: {apkPath}");
            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception(
                    $"[XiangYangSceneBuilder] APK Build FAILED: result={summary.result}, errors={summary.totalErrors}, warnings={summary.totalWarnings}");
            }

            if (!File.Exists(apkPath))
                throw new Exception($"[XiangYangSceneBuilder] APK reported Succeeded but missing at {apkPath}");

            var info = new FileInfo(apkPath);
            Debug.Log(
                $"[XiangYangSceneBuilder] APK BUILD SUCCEEDED! Path={apkPath}, Size={info.Length} bytes, " +
                $"Duration={summary.totalTime.TotalSeconds:0.0}s, Warnings={summary.totalWarnings}, Errors={summary.totalErrors}");
        }

        private static XiangYangController BuildSceneInternal()
        {
            EnsureDirectories();
            CleanObsoleteGeneratedMaterials();
            CleanObsoleteGeneratedTextures();
            ConfigureSpatialAdapterSettings();

            // Refresh AssetDatabase so all Hero .obj & Arch/Hero PBR .png files are imported,
            // and ALWAYS regenerate sharpened SunPatchSoft.png (4% feather) before applying Android texture import settings!
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            XiangYangProceduralAssets.BuildSunPatchSoftTexture(ArchTexturesDir);
            ConfigureHeroModelImporters();
            ConfigurePbrTextureImporters();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Load Photorealistic Architectural & Sky PBR Texture Maps + Procedural HUD Bevel & App Icon
            Texture2D texFloorOakBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_FloorOak_BaseMap.png");
            Texture2D texFloorOakNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_FloorOak_Normal.png");
            Texture2D texFloorOakMS = LoadRequiredTexture($"{ArchTexturesDir}/Arch_FloorOak_MetallicSmoothness.png");

            Texture2D texRugBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_RugBoucle_BaseMap.png");
            Texture2D texRugNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_RugBoucle_Normal.png");
            Texture2D texRugMS = LoadRequiredTexture($"{ArchTexturesDir}/Arch_RugBoucle_MetallicSmoothness.png");

            Texture2D texWallBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_WallPlaster_BaseMap.png");
            Texture2D texWallNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_WallPlaster_Normal.png");
            Texture2D texWallMS = LoadRequiredTexture($"{ArchTexturesDir}/Arch_WallPlaster_MetallicSmoothness.png");

            Texture2D texCurtainBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SheerLinen_BaseMap.png");
            Texture2D texCurtainNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SheerLinen_Normal.png");

            Texture2D texArtBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_WallArt_BaseMap.png");
            Texture2D texArtNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_WallArt_Normal.png");

            Texture2D texOppBase = LoadRequiredTexture($"{ArchTexturesDir}/Arch_OppFacade_BaseMap.png");
            Texture2D texOppNorm = LoadRequiredTexture($"{ArchTexturesDir}/Arch_OppFacade_Normal.png");
            Texture2D texOppMS = LoadRequiredTexture($"{ArchTexturesDir}/Arch_OppFacade_MetallicSmoothness.png");

            Texture2D texSkyDawn = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SkyDawn.png");
            Texture2D texSkyNoon = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SkyNoon.png");
            Texture2D texSkySunset = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SkySunset.png");
            Texture2D texSkyDusk = LoadRequiredTexture($"{ArchTexturesDir}/Arch_SkyDusk.png");

            Texture2D texSunPatchSoft = LoadRequiredTexture($"{ArchTexturesDir}/SunPatchSoft.png");
            Texture2D texSunBeamFade = LoadRequiredTexture($"{ArchTexturesDir}/SunBeamFade.png");
            Texture2D texContactShadow = LoadRequiredTexture($"{ArchTexturesDir}/ContactShadowSoft.png");

            Texture2D texHudBevel = XiangYangProceduralAssets.BuildHudBevelTexture(TexturesDir);
            if (!File.Exists(AppIconPath))
                XiangYangProceduralAssets.BuildAppIconTexture(AppIconPath);

            // 1B. Load 7 Hero Furniture & Windowsill PBR Texture Sets (BaseMap + Normal + MetallicSmoothness + AO)
            LoadHeroTextureSet("Sofa", out Texture2D texSofaBase, out Texture2D texSofaNorm, out Texture2D texSofaMS, out Texture2D texSofaAO);
            LoadHeroTextureSet("CoffeeTable", out Texture2D texTableBase, out Texture2D texTableNorm, out Texture2D texTableMS, out Texture2D texTableAO);
            LoadHeroTextureSet("Armchair", out Texture2D texChairBase, out Texture2D texChairNorm, out Texture2D texChairMS, out Texture2D texChairAO);
            LoadHeroTextureSet("FloorLamp", out Texture2D texLampBase, out Texture2D texLampNorm, out Texture2D texLampMS, out Texture2D texLampAO);
            LoadHeroTextureSet("Plant", out Texture2D texPlantBase, out Texture2D texPlantNorm, out Texture2D texPlantMS, out Texture2D texPlantAO);
            LoadHeroTextureSet("SunCat", out Texture2D texSunCatBase, out Texture2D texSunCatNorm, out Texture2D texSunCatMS, out Texture2D texSunCatAO);
            LoadHeroTextureSet("Sundial", out Texture2D texSundialBase, out Texture2D texSundialNorm, out Texture2D texSundialMS, out Texture2D texSundialAO);
            LoadHeroTextureSet("WorkDesk", out Texture2D texWorkDeskBase, out Texture2D texWorkDeskNorm, out Texture2D texWorkDeskMS, out Texture2D texWorkDeskAO);
            LoadHeroTextureSet("LedgeVessels", out Texture2D texLedgeVesselsBase, out Texture2D texLedgeVesselsNorm, out Texture2D texLedgeVesselsMS, out Texture2D texLedgeVesselsAO);

            // 2. Procedural architectural meshes + 7 Origin-Symmetric Hero PBR Meshes
            Mesh boxMesh = XiangYangProceduralAssets.BuildChamferedBoxMesh(MeshesDir);
            Mesh cylMesh = XiangYangProceduralAssets.BuildChamferedCylinderMesh(MeshesDir);
            Mesh sphereMesh = XiangYangProceduralAssets.BuildSmoothSphereMesh(MeshesDir);
            Mesh arcCapsuleMesh = XiangYangProceduralAssets.BuildArcCapsuleMesh(MeshesDir);
            Mesh lampShadeMesh = XiangYangProceduralAssets.BuildLampShadeMesh(MeshesDir);
            Mesh sunQuadXZMesh = XiangYangProceduralAssets.BuildSunQuadXZMesh(MeshesDir);
            Mesh sunBeamRibbonMesh = XiangYangProceduralAssets.BuildSunBeamRibbonMesh(MeshesDir);
            Mesh sheerCurtainMesh = XiangYangProceduralAssets.BuildSheerCurtainMesh(MeshesDir);

            Mesh heroSofaMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_Sofa.obj");
            Mesh heroTableMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_CoffeeTable.obj");
            Mesh heroArmchairMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_Armchair.obj");
            Mesh heroLampMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_FloorLamp.obj");
            Mesh heroPlantMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_Plant.obj");
            Mesh heroSunCatMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_SunCat.obj");
            Mesh heroSundialMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_Sundial.obj");
            Mesh heroWorkDeskMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_WorkDesk.obj");
            Mesh heroLedgeVesselsMesh = LoadRequiredHeroMesh($"{HeroModelsDir}/Hero_LedgeVessels.obj");

            // 3. Shared Material Library: EXACTLY 32 .mat assets (<= 32 hard budget, 0 custom HLSL!)
            // Architectural Shell & Dynamic Room Mood (1..10)
            Material matFloorOak = BuildLitPbrMaterial("MatFloorOak", Color.white, texFloorOakBase, texFloorOakNorm, 1.05f, texFloorOakMS, null, 0.0f, 1.0f, 0.90f, new Color(0.028f, 0.022f, 0.014f, 1f)); // 1
            Material matWallSunlit = BuildLitPbrMaterial("MatWallSunlit", Hex("#F5EFE4"), texWallBase, texWallNorm, 0.65f, texWallMS, null, 0.0f, 1.0f, 0.90f, new Color(0.064f, 0.055f, 0.040f, 1f)); // 2
            Material matWallSunset = BuildLitPbrMaterial("MatWallSunset", Hex("#F0C596"), texWallBase, texWallNorm, 0.65f, texWallMS, null, 0.0f, 1.0f, 0.90f, new Color(0.105f, 0.056f, 0.024f, 1f)); // 3
            Material matWallShade = BuildLitPbrMaterial("MatWallShade", Hex("#94A5BC"), texWallBase, texWallNorm, 0.65f, texWallMS, null, 0.0f, 0.90f, 0.90f, new Color(0.008f, 0.014f, 0.024f, 1f)); // 4
            Material matRugBoucle = BuildLitPbrMaterial("MatRugBoucle", Color.white, texRugBase, texRugNorm, 1.15f, texRugMS, null, 0.0f, 1.0f, 0.90f, new Color(0.026f, 0.024f, 0.020f, 1f)); // 5
            Material matWallArt = BuildLitPbrMaterial("MatWallArt", Color.white, texArtBase, texArtNorm, 1.35f, null, null, 0.0f, 0.14f, 0.85f, new Color(0.030f, 0.025f, 0.020f, 1f)); // 6
            Material matTrimWood = BuildLitPbrMaterial("MatTrimWood", Hex("#7A5236"), null, texFloorOakNorm, 0.45f, null, null, 0.02f, 0.42f, 0.85f, new Color(0.020f, 0.014f, 0.008f, 1f)); // 7
            Material matWindowFrame = BuildLitMaterial("MatWindowFrame", Hex("#242930"), 0.44f, 0.64f, Color.black); // 8
            Material matSheerCurtain = BuildTransparentLitMaterial("MatSheerCurtain", new Color(0.99f, 0.97f, 0.93f, 0.92f), 0.0f, 0.14f, new Color(0.095f, 0.086f, 0.072f, 1f), 2996, CullMode.Off, texCurtainBase, texCurtainNorm, 0.70f); // 9
            Material matMetalBrass = BuildLitMaterial("MatMetalBrass", Hex("#D4AE60"), 0.84f, 0.78f, new Color(0.05f, 0.035f, 0.012f, 1f)); // 10

            // 9 Hero PBR Furniture & Windowsill Materials + Soft Contact / Moving Floor Shadow (11..18, 35..36)
            Material matHeroSofa = BuildLitPbrMaterial("MatHeroSofa", Color.white, texSofaBase, texSofaNorm, 1.15f, texSofaMS, texSofaAO, 1.0f, 1.0f, 0.95f, new Color(0.028f, 0.024f, 0.018f, 1f)); // 11
            Material matHeroCoffeeTable = BuildLitPbrMaterial("MatHeroCoffeeTable", Color.white, texTableBase, texTableNorm, 1.15f, texTableMS, texTableAO, 1.0f, 1.0f, 0.95f, new Color(0.018f, 0.014f, 0.009f, 1f)); // 12
            Material matHeroArmchair = BuildLitPbrMaterial("MatHeroArmchair", Color.white, texChairBase, texChairNorm, 1.15f, texChairMS, texChairAO, 1.0f, 1.0f, 0.95f, new Color(0.024f, 0.020f, 0.014f, 1f)); // 13
            Material matHeroFloorLamp = BuildLitPbrMaterial("MatHeroFloorLamp", Color.white, texLampBase, texLampNorm, 1.15f, texLampMS, texLampAO, 1.0f, 1.0f, 0.95f, new Color(0.032f, 0.026f, 0.016f, 1f)); // 14
            Material matHeroPlant = BuildLitPbrMaterial("MatHeroPlant", Color.white, texPlantBase, texPlantNorm, 1.15f, texPlantMS, texPlantAO, 1.0f, 1.0f, 0.95f, new Color(0.010f, 0.014f, 0.008f, 1f)); // 15
            Material matHeroSunCat = BuildLitPbrMaterial("MatHeroSunCat", Color.white, texSunCatBase, texSunCatNorm, 1.15f, texSunCatMS, texSunCatAO, 1.0f, 1.0f, 0.95f, new Color(0.038f, 0.026f, 0.014f, 1f)); // 16
            Material matHeroSundial = BuildLitPbrMaterial("MatHeroSundial", Color.white, texSundialBase, texSundialNorm, 1.15f, texSundialMS, texSundialAO, 1.0f, 1.0f, 0.95f, new Color(0.042f, 0.032f, 0.014f, 1f)); // 17
            Material matHeroWorkDesk = BuildLitPbrMaterial("MatHeroWorkDesk", Color.white, texWorkDeskBase, texWorkDeskNorm, 1.15f, texWorkDeskMS, texWorkDeskAO, 1.0f, 1.0f, 0.95f, new Color(0.024f, 0.020f, 0.014f, 1f)); // 35
            Material matHeroLedgeVessels = BuildLitPbrMaterial("MatHeroLedgeVessels", Color.white, texLedgeVesselsBase, texLedgeVesselsNorm, 1.15f, texLedgeVesselsMS, texLedgeVesselsAO, 1.0f, 1.0f, 0.95f, new Color(0.026f, 0.022f, 0.016f, 1f)); // 36
            Material matContactShadow = BuildTransparentUnlitMaterial("MatContactShadow", Color.white, texContactShadow, 3002, CullMode.Off); // 18

            // Exterior High-Rise Context & 4 Photorealistic Skies (17..21)
            Material matOppBuilding = BuildLitPbrMaterial("MatOppBuilding", Color.white, texOppBase, texOppNorm, 1.15f, texOppMS, null, 1.0f, 1.0f, 0.85f, new Color(0.042f, 0.040f, 0.038f, 1f)); // 17
            Material matSkyDawn = BuildOpaqueUnlitTexturedMaterial("MatSkyDawn", Color.white, texSkyDawn, CullMode.Off); // 18
            Material matSkyNoon = BuildOpaqueUnlitTexturedMaterial("MatSkyNoon", Color.white, texSkyNoon, CullMode.Off); // 19
            Material matSkySunset = BuildOpaqueUnlitTexturedMaterial("MatSkySunset", Color.white, texSkySunset, CullMode.Off); // 20
            Material matSkyDusk = BuildOpaqueUnlitTexturedMaterial("MatSkyDusk", Color.white, texSkyDusk, CullMode.Off); // 21

            // Luminous Sunlight Patches, Atmospheric Tyndall Beams, Sun Orb & Solar Path Arcs (22..28)
            // CullMode.Back avoids double-alpha overdraw because SunQuadXZ and SunBeamRibbon already include dual opposite-wound faces!
            Material matSunPatchGold = BuildTransparentUnlitMaterial("MatSunPatchGold", new Color(1.00f, 0.930f, 0.720f, 0.24f), texSunPatchSoft, 3001, CullMode.Back); // 22 (soft warm bounce, never cutout)
            Material matSunPatchSunset = BuildTransparentUnlitMaterial("MatSunPatchSunset", new Color(1.00f, 0.695f, 0.335f, 0.32f), texSunPatchSoft, 3001, CullMode.Back); // 23
            Material matSunBeamShaft = BuildTransparentUnlitMaterial("MatSunBeamShaft", new Color(1.00f, 0.940f, 0.745f, 0.125f), texSunBeamFade, 3003, CullMode.Back); // 24
            Material matSunBeamSunset = BuildTransparentUnlitMaterial("MatSunBeamSunset", new Color(1.00f, 0.675f, 0.315f, 0.175f), texSunBeamFade, 3003, CullMode.Back); // 25 (0.13-0.17 target)
            Material matSunOrbCore = BuildOpaqueUnlitMaterial("MatSunOrbCore", Hex("#FFF8D6")); // 26
            Material matSunOrbHalo = BuildTransparentUnlitMaterial("MatSunOrbHalo", new Color(1.00f, 0.86f, 0.40f, 0.32f), null, 3000, CullMode.Back); // 27
            Material matSolarArcWinter = BuildOpaqueUnlitMaterial("MatSolarArcWinter", Hex("#FF9428")); // 28

            // Luxury Obsidian-Walnut HUD & Shared Solar Accents (29..32 -> exact 32/32 budget!)
            Material matHudGlass = BuildLitTexturedMaterial("MatHudGlass", Hex("#1A171B"), texHudBevel, 0.20f, 0.82f, new Color(0.025f, 0.022f, 0.026f, 1f)); // 29
            Material matHudAccentGold = BuildOpaqueUnlitMaterial("MatHudAccentGold", Hex("#F5C242")); // 30 (also Equinox Solar Arc)
            Material matHudAccentCyan = BuildOpaqueUnlitMaterial("MatHudAccentCyan", Hex("#56C2FA")); // 31 (also Summer Solar Arc)
            Material matHudBorder = BuildOpaqueUnlitMaterial("MatHudBorder", Hex("#B6C0CC")); // 32 (exact 32/32 budget!)

            Material matSolarArcEquinox = matHudAccentGold;
            Material matSolarArcSummer = matHudAccentCyan;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string[] allMatFiles = Directory.GetFiles(MaterialsDir, "*.mat", SearchOption.TopDirectoryOnly);
            if (allMatFiles.Length > XiangYangConstants.MaxSharedMaterials)
                throw new Exception($"[XiangYangSceneBuilder] Material budget exceeded: {allMatFiles.Length} > {XiangYangConstants.MaxSharedMaterials}");
            Debug.Log($"[XiangYangSceneBuilder] Baked {allMatFiles.Length} shared materials (<= {XiangYangConstants.MaxSharedMaterials} budget, 0 HLSL).");

            // 4. Create clean scene Assets/Scenes/XiangYangMain.unity
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.56f, 0.52f, 1f);

            // --- Dual SpatialCameras: Full 1:1 Unconstrained (OpenOnLoad=true) + Shared Tabletop Constrained (OpenOnLoad=false) ---
            SpatialCameraConfiguration unconstrainedCfg =
                AssetDatabase.LoadAssetAtPath<SpatialCameraConfiguration>(UnconstrainedCameraConfigPath);
            if (unconstrainedCfg == null || unconstrainedCfg.mode != SpatialCamera.CameraMode.Unconstrained)
                throw new Exception($"Missing Unconstrained SpatialCameraConfiguration at {UnconstrainedCameraConfigPath}");

            SpatialCameraConfiguration sharedVolumeCfg = BuildOrLoadSharedVolumeCameraConfig();
            if (sharedVolumeCfg == null || sharedVolumeCfg.mode != SpatialCamera.CameraMode.Constrained)
                throw new Exception($"Failed to create Constrained SpatialCameraConfiguration at {SharedVolumeCameraConfigPath}");

            var fullCamHolder = new GameObject("[SpatialAdapter] Spatial Camera Full");
            var fullCamGo = new GameObject("SpatialCamera_Full");
            fullCamGo.transform.SetParent(fullCamHolder.transform, false);
            var fullSpatialCam = fullCamGo.AddComponent<SpatialCamera>();
            fullSpatialCam.Dimensions = Vector3.one;
            fullSpatialCam.OutputConfiguration = unconstrainedCfg;
            fullSpatialCam.OpenWindowOnLoad = true;

            var sharedCamHolder = new GameObject("[SpatialAdapter] Spatial Camera Shared");
            var sharedCamGo = new GameObject("SpatialCamera_Shared");
            sharedCamGo.transform.SetParent(sharedCamHolder.transform, false);
            sharedCamGo.transform.position = XiangYangConstants.SharedVolumeCenter;
            var sharedSpatialCam = sharedCamGo.AddComponent<SpatialCamera>();
            sharedSpatialCam.Dimensions = XiangYangConstants.SharedVolumeDimensions;
            sharedSpatialCam.OutputConfiguration = sharedVolumeCfg;
            sharedSpatialCam.OpenWindowOnLoad = false;

            // --- Manager & Controllers ---
            var managerGo = new GameObject("XiangYangManager");
            var ctrl = managerGo.AddComponent<XiangYangController>();
            var inputCtrl = managerGo.AddComponent<XiangYangInputController>();
            var probeRunner = managerGo.AddComponent<XiangYangProbeRunner>();

            inputCtrl.controller = ctrl;
            probeRunner.controller = ctrl;
            probeRunner.fullSpaceCamera = fullSpatialCam;
            probeRunner.sharedSpaceCamera = sharedSpatialCam;
            ctrl.fullSpaceCamera = fullSpatialCam;
            ctrl.sharedSpaceCamera = sharedSpatialCam;

            ctrl.matWallSunlit = matWallSunlit;
            ctrl.matWallSunset = matWallSunset;
            ctrl.matWallShade = matWallShade;
            ctrl.matSkyDawn = matSkyDawn;
            ctrl.matSkyNoon = matSkyNoon;
            ctrl.matSkySunset = matSkySunset;
            ctrl.matSkyDusk = matSkyDusk;
            ctrl.matSunPatchGold = matSunPatchGold;
            ctrl.matSunPatchSunset = matSunPatchSunset;
            ctrl.matSunBeamShaft = matSunBeamShaft;
            ctrl.matSunBeamSunset = matSunBeamSunset;
            ctrl.matSolarArcWinter = matSolarArcWinter;
            ctrl.matHudAccentGold = matHudAccentGold;
            ctrl.matHudAccentCyan = matHudAccentCyan;
            ctrl.matHudBorder = matHudBorder;

            // Hidden tiny material anchor so SpatialAdapter ALWAYS exports every swappable shared material into .mat.glb!
            var matExportAnchor = new GameObject("MaterialExportRegistry");
            matExportAnchor.transform.SetParent(managerGo.transform, false);
            matExportAnchor.transform.position = new Vector3(0f, -50f, 0f);
            Material[] swappableMats = { matWallSunlit, matWallSunset, matWallShade, matSkyDawn, matSkyNoon, matSkySunset, matSkyDusk, matSunPatchGold, matSunPatchSunset, matSunBeamShaft, matSunBeamSunset, matSolarArcWinter, matHudAccentGold, matHudAccentCyan, matHudBorder };
            for (int m = 0; m < swappableMats.Length; ++m)
            {
                CreateMeshChild($"MatRef_{m}", matExportAnchor.transform, boxMesh, swappableMats[m],
                    new Vector3(m * 0.02f, 0f, 0f), Quaternion.identity, Vector3.one * 0.002f);
            }

            // =========================================================================
            // 5. ROOM ROOT (1:1 Living Room <-> 0.22x Tabletop Architectural Diorama)
            // =========================================================================
            var roomRoot = new GameObject("XiangYangRoomRoot");
            roomRoot.transform.position = XiangYangConstants.FullRoomPos;
            roomRoot.transform.rotation = Quaternion.identity;
            roomRoot.transform.localScale = Vector3.one * XiangYangConstants.FullRoomScale;
            ctrl.roomRoot = roomRoot.transform;

            // --- 5A. Architectural Shell (White Oak Wide-Plank Floor, Limewash Walls, Recessed Panoramic Window & Sheer Curtains) ---
            var shellRoot = new GameObject("RoomArchitecture");
            shellRoot.transform.SetParent(roomRoot.transform, false);

            // Warm Scandinavian wide-plank white oak floor slab (top flush at y = 0.00m)
            CreateMeshChild("FloorOakSlab", shellRoot.transform, boxMesh, matFloorOak,
                new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(4.18f, 0.10f, 4.78f));

            // Left & Right Venetian limewash plaster walls (dynamically shift Sunlit / Sunset / Shade mood!)
            GameObject wallLeft = CreateMeshChild("WallLeft", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(-1.98f, 1.44f, 0f), Quaternion.identity, new Vector3(0.16f, 3.00f, 4.86f));
            GameObject wallRight = CreateMeshChild("WallRight", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(1.98f, 1.44f, 0f), Quaternion.identity, new Vector3(0.16f, 3.00f, 4.86f));

            // Refined architectural oak/walnut skirting baseboards (9.5cm height)
            CreateMeshChild("BaseboardLeft", shellRoot.transform, boxMesh, matTrimWood,
                new Vector3(-1.89f, 0.0475f, 0f), Quaternion.identity, new Vector3(0.022f, 0.095f, 4.44f));
            CreateMeshChild("BaseboardRight", shellRoot.transform, boxMesh, matTrimWood,
                new Vector3(1.89f, 0.0475f, 0f), Quaternion.identity, new Vector3(0.022f, 0.095f, 4.44f));
            CreateMeshChild("BaseboardFront", shellRoot.transform, boxMesh, matTrimWood,
                new Vector3(0f, 0.0475f, 2.19f), Quaternion.identity, new Vector3(3.84f, 0.095f, 0.022f));
            // Soft architectural floor-to-wall contact AO ribbons strictly inside room interior bounds (0 new materials!)
            CreateMeshChild("FloorWallAO_Left", shellRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-1.72f, 0.003f, 0f), Quaternion.identity, new Vector3(0.34f, 1f, 4.30f));
            CreateMeshChild("FloorWallAO_Right", shellRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(1.72f, 0.003f, 0f), Quaternion.identity, new Vector3(0.34f, 1f, 4.30f));
            CreateMeshChild("FloorWallAO_Front", shellRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(0f, 0.003f, 2.02f), Quaternion.identity, new Vector3(3.76f, 1f, 0.34f));

            // Front panoramic window wall at z = +2.20m (exact 2.20m W x 1.60m H clear aperture, sill 0.75m, lintel 2.35m)
            GameObject frontLeft = CreateMeshChild("FrontWallLeft", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(-1.56f, 1.44f, 2.30f), Quaternion.identity, new Vector3(0.96f, 3.00f, 0.22f));
            GameObject frontRight = CreateMeshChild("FrontWallRight", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(1.56f, 1.44f, 2.30f), Quaternion.identity, new Vector3(0.96f, 3.00f, 0.22f));
            GameObject frontSpandrel = CreateMeshChild("FrontWallSpandrel", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(0f, 0.36f, 2.30f), Quaternion.identity, new Vector3(2.38f, 0.80f, 0.22f));
            GameObject frontLintel = CreateMeshChild("FrontWallLintel", shellRoot.transform, boxMesh, matWallSunlit,
                new Vector3(0f, 2.63f, 2.30f), Quaternion.identity, new Vector3(2.38f, 0.60f, 0.22f));

            // Deep architectural oak bay window sill (top flush at y = 0.7575m, z in [2.00..2.36]) & anodized charcoal-bronze 3-pane casement frame/mullions
            CreateMeshChild("WindowSillOak", shellRoot.transform, boxMesh, matTrimWood,
                new Vector3(0f, 0.735f, 2.18f), Quaternion.identity, new Vector3(2.30f, 0.045f, 0.36f));
            CreateMeshChild("WindowFrameTop", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(0f, 2.34f, 2.26f), Quaternion.identity, new Vector3(2.22f, 0.05f, 0.09f));
            CreateMeshChild("WindowFrameBottom", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(0f, 0.77f, 2.26f), Quaternion.identity, new Vector3(2.22f, 0.045f, 0.09f));
            CreateMeshChild("WindowFrameLeft", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(-1.09f, 1.55f, 2.26f), Quaternion.identity, new Vector3(0.05f, 1.62f, 0.09f));
            CreateMeshChild("WindowFrameRight", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(1.09f, 1.55f, 2.26f), Quaternion.identity, new Vector3(0.05f, 1.62f, 0.09f));
            CreateMeshChild("WindowMullionL", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(-0.37f, 1.55f, 2.26f), Quaternion.identity, new Vector3(0.032f, 1.58f, 0.06f));
            CreateMeshChild("WindowMullionR", shellRoot.transform, boxMesh, matWindowFrame,
                new Vector3(0.37f, 1.55f, 2.26f), Quaternion.identity, new Vector3(0.032f, 1.58f, 0.06f));

            // Floor-to-ceiling sheer Belgian linen curtains flanking strictly OUTSIDE the 2.20m glass aperture ([-1.84..-1.12] & [+1.12..+1.84])
            // + Matte brushed champagne-brass architectural curtain rod & finials!
            var curtainRoot = new GameObject("SheerLinenCurtains");
            curtainRoot.transform.SetParent(shellRoot.transform, false);
            CreateMeshChild("CurtainRodBrass", curtainRoot.transform, cylMesh, matMetalBrass,
                new Vector3(0f, 2.71f, 2.08f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.022f, 3.68f, 0.022f));
            CreateMeshChild("CurtainFinialL", curtainRoot.transform, sphereMesh, matMetalBrass,
                new Vector3(-1.85f, 2.71f, 2.08f), Quaternion.identity, Vector3.one * 0.036f);
            CreateMeshChild("CurtainFinialR", curtainRoot.transform, sphereMesh, matMetalBrass,
                new Vector3(1.85f, 2.71f, 2.08f), Quaternion.identity, Vector3.one * 0.036f);
            CreateMeshChild("CurtainBracketL", curtainRoot.transform, boxMesh, matMetalBrass,
                new Vector3(-1.72f, 2.71f, 2.14f), Quaternion.identity, new Vector3(0.018f, 0.028f, 0.12f));
            CreateMeshChild("CurtainBracketC", curtainRoot.transform, boxMesh, matMetalBrass,
                new Vector3(0f, 2.71f, 2.14f), Quaternion.identity, new Vector3(0.018f, 0.028f, 0.12f));
            CreateMeshChild("CurtainBracketR", curtainRoot.transform, boxMesh, matMetalBrass,
                new Vector3(1.72f, 2.71f, 2.14f), Quaternion.identity, new Vector3(0.018f, 0.028f, 0.12f));
            CreateMeshChild("SheerCurtainLeft", curtainRoot.transform, sheerCurtainMesh, matSheerCurtain,
                new Vector3(-1.48f, 1.36f, 2.08f), Quaternion.identity, new Vector3(0.72f, 2.68f, 0.085f));
            CreateMeshChild("SheerCurtainRight", curtainRoot.transform, sheerCurtainMesh, matSheerCurtain,
                new Vector3(1.48f, 1.36f, 2.08f), Quaternion.identity, new Vector3(0.72f, 2.68f, 0.085f));

            // Ceiling, Recessed Perimeter Shadow Reveal & Back Wall (Active in 1:1 Full Space, Hidden in Shared Cutaway!)
            var ceilingBackRoot = new GameObject("CeilingAndBackWall");
            ceilingBackRoot.transform.SetParent(roomRoot.transform, false);
            GameObject ceilingSlab = CreateMeshChild("CeilingSlab", ceilingBackRoot.transform, boxMesh, matWallSunlit,
                new Vector3(0f, 2.86f, 0f), Quaternion.identity, new Vector3(4.28f, 0.20f, 4.90f));
            GameObject wallBack = CreateMeshChild("WallBack", ceilingBackRoot.transform, boxMesh, matWallSunlit,
                new Vector3(0f, 1.44f, -2.30f), Quaternion.identity, new Vector3(4.28f, 3.00f, 0.20f));
            CreateMeshChild("BaseboardBack", ceilingBackRoot.transform, boxMesh, matTrimWood,
                new Vector3(0f, 0.0475f, -2.19f), Quaternion.identity, new Vector3(3.84f, 0.095f, 0.022f));
            CreateMeshChild("FloorWallAO_Back", ceilingBackRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(0f, 0.003f, -2.02f), Quaternion.identity, new Vector3(3.76f, 1f, 0.34f));
            // Warm architectural recessed ceiling walnut shadow molding + soft ceiling perimeter AO (under CeilingSlab y = 2.76m!)
            CreateMeshChild("CeilingRevealLeft", ceilingBackRoot.transform, boxMesh, matTrimWood,
                new Vector3(-1.892f, 2.752f, 0f), Quaternion.identity, new Vector3(0.016f, 0.020f, 4.44f));
            CreateMeshChild("CeilingRevealRight", ceilingBackRoot.transform, boxMesh, matTrimWood,
                new Vector3(1.892f, 2.752f, 0f), Quaternion.identity, new Vector3(0.016f, 0.020f, 4.44f));
            CreateMeshChild("CeilingRevealFront", ceilingBackRoot.transform, boxMesh, matTrimWood,
                new Vector3(0f, 2.752f, 2.192f), Quaternion.identity, new Vector3(3.84f, 0.020f, 0.016f));
            CreateMeshChild("CeilingAO_Left", ceilingBackRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-1.72f, 2.754f, 0f), Quaternion.identity, new Vector3(0.34f, 1f, 4.30f));
            CreateMeshChild("CeilingAO_Right", ceilingBackRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(1.72f, 2.754f, 0f), Quaternion.identity, new Vector3(0.34f, 1f, 4.30f));
            CreateMeshChild("CeilingAO_Front", ceilingBackRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(0f, 2.754f, 2.02f), Quaternion.identity, new Vector3(3.76f, 1f, 0.34f));
            ctrl.ceilingAndBackWallRoot = ceilingBackRoot;

            ctrl.wallLeftRenderer = wallLeft.GetComponent<MeshRenderer>();
            ctrl.wallRightRenderer = wallRight.GetComponent<MeshRenderer>();
            ctrl.wallBackRenderer = wallBack.GetComponent<MeshRenderer>();
            ctrl.ceilingRenderer = ceilingSlab.GetComponent<MeshRenderer>();
            ctrl.windowWallRenderers = new[]
            {
                frontLeft.GetComponent<MeshRenderer>(),
                frontRight.GetComponent<MeshRenderer>(),
                frontSpandrel.GetComponent<MeshRenderer>(),
                frontLintel.GetComponent<MeshRenderer>()
            };
            ctrl.roomWallMoodRenderers = new[]
            {
                ctrl.wallLeftRenderer,
                ctrl.wallRightRenderer,
                ctrl.windowWallRenderers[0],
                ctrl.windowWallRenderers[1],
                ctrl.windowWallRenderers[2],
                ctrl.windowWallRenderers[3],
                ctrl.ceilingRenderer,
                ctrl.wallBackRenderer
            };

            // Sleek Architectural Diorama Plinth Base (Active ONLY in Shared Space; strictly inside SharedVolume Z!)
            var plinthRoot = new GameObject("DioramaPlinth");
            plinthRoot.transform.SetParent(roomRoot.transform, false);
            GameObject plinthSlab = CreateMeshChild("DioramaPlinthSlab", plinthRoot.transform, boxMesh, matHudGlass,
                new Vector3(0f, -0.15f, 0.15f), Quaternion.identity, new Vector3(4.30f, 0.18f, 5.10f));
            plinthSlab.AddComponent<SpatialAdapterGroundingShadow>();
            CreateMeshChild("DioramaPlinthBrassTrim", plinthRoot.transform, boxMesh, matMetalBrass,
                new Vector3(0f, -0.062f, 0.15f), Quaternion.identity, new Vector3(4.36f, 0.025f, 5.16f));
            plinthRoot.SetActive(false);
            ctrl.dioramaPlinthRoot = plinthRoot;

            // Museum-Grade Architectural Section-Cut Rims & Brass Fillet Caps (Active ONLY in Shared Space, 0 new materials!)
            var sectionCapsRoot = new GameObject("DioramaSectionCaps");
            sectionCapsRoot.transform.SetParent(roomRoot.transform, false);
            // Dark walnut top section caps along cutaway wall crowns
            CreateMeshChild("SectionCapTopLeft", sectionCapsRoot.transform, boxMesh, matTrimWood,
                new Vector3(-1.98f, 2.952f, 0.0f), Quaternion.identity, new Vector3(0.19f, 0.026f, 4.88f));
            CreateMeshChild("SectionCapTopRight", sectionCapsRoot.transform, boxMesh, matTrimWood,
                new Vector3(1.98f, 2.952f, 0.0f), Quaternion.identity, new Vector3(0.19f, 0.026f, 4.88f));
            CreateMeshChild("SectionCapTopFront", sectionCapsRoot.transform, boxMesh, matTrimWood,
                new Vector3(0.0f, 2.952f, 2.30f), Quaternion.identity, new Vector3(4.15f, 0.026f, 0.25f));
            // Charcoal-bronze front cutaway vertical & floor-slab slice edges (z = -2.44)
            CreateMeshChild("SectionCapCutLeft", sectionCapsRoot.transform, boxMesh, matWindowFrame,
                new Vector3(-1.98f, 1.44f, -2.442f), Quaternion.identity, new Vector3(0.185f, 3.01f, 0.024f));
            CreateMeshChild("SectionCapCutRight", sectionCapsRoot.transform, boxMesh, matWindowFrame,
                new Vector3(1.98f, 1.44f, -2.442f), Quaternion.identity, new Vector3(0.185f, 3.01f, 0.024f));
            CreateMeshChild("SectionCapCutFloor", sectionCapsRoot.transform, boxMesh, matWindowFrame,
                new Vector3(0.0f, -0.05f, -2.402f), Quaternion.identity, new Vector3(4.18f, 0.11f, 0.024f));
            // Fine brushed-brass crown fillets & window aperture reveal trim
            CreateMeshChild("SectionBrassFilletLeft", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(-1.905f, 2.968f, 0.0f), Quaternion.identity, new Vector3(0.022f, 0.012f, 4.84f));
            CreateMeshChild("SectionBrassFilletRight", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(1.905f, 2.968f, 0.0f), Quaternion.identity, new Vector3(0.022f, 0.012f, 4.84f));
            CreateMeshChild("SectionBrassFilletFront", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(0.0f, 2.968f, 2.20f), Quaternion.identity, new Vector3(3.84f, 0.012f, 0.022f));
            CreateMeshChild("SectionBrassWindowTop", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(0.0f, 2.365f, 2.185f), Quaternion.identity, new Vector3(2.24f, 0.018f, 0.022f));
            CreateMeshChild("SectionBrassWindowLeft", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(-1.115f, 1.55f, 2.185f), Quaternion.identity, new Vector3(0.018f, 1.64f, 0.022f));
            CreateMeshChild("SectionBrassWindowRight", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(1.115f, 1.55f, 2.185f), Quaternion.identity, new Vector3(0.018f, 1.64f, 0.022f));
            // Plinth front museum brass nameplate & golden inlay bar
            CreateMeshChild("PlinthFrontPlaque", sectionCapsRoot.transform, boxMesh, matMetalBrass,
                new Vector3(0.0f, -0.15f, -2.405f), Quaternion.identity, new Vector3(1.10f, 0.075f, 0.020f));
            CreateMeshChild("PlinthFrontAccentLine", sectionCapsRoot.transform, boxMesh, matHudAccentGold,
                new Vector3(0.0f, -0.15f, -2.416f), Quaternion.identity, new Vector3(0.92f, 0.014f, 0.010f));
            sectionCapsRoot.SetActive(false);
            ctrl.dioramaSectionCapsRoot = sectionCapsRoot;

            // --- 5B. Architectural Digest Hero PBR Furniture, Sunlit Windowsill Sculptures, Gallery Art & Wall Rating Plaque ---
            BuildHeroShowroomFurniture(
                roomRoot.transform,
                boxMesh, cylMesh, lampShadeMesh, sunQuadXZMesh,
                heroSofaMesh, heroTableMesh, heroArmchairMesh, heroLampMesh, heroPlantMesh, heroSunCatMesh, heroSundialMesh, heroWorkDeskMesh, heroLedgeVesselsMesh,
                matRugBoucle, matFloorOak, matTrimWood, matWindowFrame, matMetalBrass, matWallArt, matWallShade, matContactShadow,
                matHeroSofa, matHeroCoffeeTable, matHeroArmchair, matHeroFloorLamp, matHeroPlant, matHeroSunCat, matHeroSundial, matHeroWorkDesk, matHeroLedgeVessels);

            // Right-Wall Architectural Walnut & Brass Buyer Daylight Rating Plaque (balances Left-Wall Wabi-Sabi relief art!)
            BuildRightWallRatingPlaque(
                ctrl, roomRoot.transform, boxMesh,
                matTrimWood, matMetalBrass, matHudGlass, matHudAccentGold);

            // --- 5B-2. Clean 0-4m Architectural Brass Floor Depth Ruler (in open corridor between Sofa & Coffee Table!) ---
            var rulerRoot = new GameObject("FloorDepthRuler");
            rulerRoot.transform.SetParent(roomRoot.transform, false);
            float rulerX = XiangYangConstants.FloorDepthRulerX;
            float rulerLen = XiangYangConstants.FloorDepthRulerMaxMeters; // 4.0m (z = +2.20 down to -1.80)
            CreateMeshChild("DepthRulerBrassRail", rulerRoot.transform, boxMesh, matMetalBrass,
                new Vector3(rulerX, 0.012f, XiangYangConstants.WindowPlaneZ - rulerLen * 0.5f),
                Quaternion.identity, new Vector3(0.024f, 0.006f, rulerLen));
            for (int tick = 0; tick <= 8; ++tick)
            {
                float d = tick * 0.5f;
                bool major = (tick % 2) == 0;
                float tickW = major ? 0.16f : 0.08f;
                float tickD = major ? 0.018f : 0.010f;
                float tickH = major ? 0.008f : 0.007f;
                CreateMeshChild($"DepthTick_{tick}", rulerRoot.transform, boxMesh, matMetalBrass,
                    new Vector3(rulerX + tickW * 0.35f, 0.013f, XiangYangConstants.WindowPlaneZ - d),
                    Quaternion.identity, new Vector3(tickW, tickH, tickD));
            }
            // Crisp architectural double-bar 4m+ end-cap marking the 4.0m ruler limit cleanly (0 new materials!)
            CreateMeshChild("DepthTick_4mPlusCap", rulerRoot.transform, boxMesh, matMetalBrass,
                new Vector3(rulerX + 0.16f * 0.35f, 0.013f, XiangYangConstants.WindowPlaneZ - (rulerLen + 0.045f)),
                Quaternion.identity, new Vector3(0.16f, 0.008f, 0.014f));
            GameObject rulerFill = CreateMeshChild("DepthRulerActiveFill", rulerRoot.transform, boxMesh, matHudAccentGold,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            GameObject rulerMarker = CreateMeshChild("DepthRulerCurrentMarker", rulerRoot.transform, boxMesh, matHudAccentGold,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            GameObject rulerRefMarker = CreateMeshChild("DepthRulerRefMarker", rulerRoot.transform, boxMesh, matHudAccentCyan,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            GameObject rulerRefSpan = CreateMeshChild("DepthRulerRefSpan", rulerRoot.transform, boxMesh, matHudAccentCyan,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            ctrl.floorDepthRulerRoot = rulerRoot;
            ctrl.depthRulerFillTr = rulerFill.transform;
            ctrl.depthRulerMarkerTr = rulerMarker.transform;
            ctrl.depthRulerRefMarkerTr = rulerRefMarker.transform;
            ctrl.depthRulerRefSpanTr = rulerRefSpan.transform;

            // --- 5C. 100% Transform-Driven Pre-Baked Sun Patch Slabs, Volumetric Beams, Moving Shadows & Dust Motes ---
            var sunVisualRoot = new GameObject("TransformDrivenSunlight");
            sunVisualRoot.transform.SetParent(roomRoot.transform, false);

            ctrl.sunPatchSlabTransforms = new Transform[XiangYangConstants.SunSlabPoolCapacity];
            ctrl.sunPatchSlabRenderers = new MeshRenderer[XiangYangConstants.SunSlabPoolCapacity];
            for (int i = 0; i < XiangYangConstants.SunSlabPoolCapacity; ++i)
            {
                GameObject slab = CreateMeshChild($"SunPatchSlab_{i:D2}", sunVisualRoot.transform, sunQuadXZMesh, matSunPatchGold,
                    Vector3.zero, Quaternion.identity, Vector3.zero);
                ctrl.sunPatchSlabTransforms[i] = slab.transform;
                ctrl.sunPatchSlabRenderers[i] = slab.GetComponent<MeshRenderer>();
            }

            ctrl.sunBeamRibbonTransforms = new Transform[XiangYangConstants.SunBeamRibbonPoolCapacity];
            ctrl.sunBeamRibbonRenderers = new MeshRenderer[XiangYangConstants.SunBeamRibbonPoolCapacity];
            for (int i = 0; i < XiangYangConstants.SunBeamRibbonPoolCapacity; ++i)
            {
                GameObject ribbon = CreateMeshChild($"SunBeamRibbon_{i:D2}", sunVisualRoot.transform, sunBeamRibbonMesh, matSunBeamShaft,
                    Vector3.zero, Quaternion.identity, Vector3.zero);
                ctrl.sunBeamRibbonTransforms[i] = ribbon.transform;
                ctrl.sunBeamRibbonRenderers[i] = ribbon.GetComponent<MeshRenderer>();
            }

            ctrl.sunDustMoteTransforms = new Transform[XiangYangConstants.SunDustMotePoolCapacity];
            for (int i = 0; i < XiangYangConstants.SunDustMotePoolCapacity; ++i)
            {
                GameObject mote = CreateMeshChild($"SunDustMote_{i:D2}", sunVisualRoot.transform, sphereMesh, matSunOrbCore,
                    Vector3.zero, Quaternion.identity, Vector3.zero);
                ctrl.sunDustMoteTransforms[i] = mote.transform;
            }

            // Analytical moving directional floor shadows for Coffee Table & Work Desk (reuses SunQuadXZ + MatContactShadow!)
            GameObject movingShadowTable = CreateMeshChild("MovingShadow_CoffeeTable", sunVisualRoot.transform, sunQuadXZMesh, matContactShadow,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            GameObject movingShadowDesk = CreateMeshChild("MovingShadow_WorkDesk", sunVisualRoot.transform, sunQuadXZMesh, matContactShadow,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            ctrl.movingShadowCoffeeTableTr = movingShadowTable.transform;
            ctrl.movingShadowWorkDeskTr = movingShadowDesk.transform;

            // --- 5D. Exterior Opposite Neighboring Building & 4-Panel Centered-Box Sky Backdrop ---
            // Uses origin-centered ChamferedBox panels at z_room = 6.85m (z_world = 8.30m) so UnityGLTF AABB is 100% symmetric and never culled!
            var oppRoot = new GameObject("OppositeBuildingRoot");
            oppRoot.transform.SetParent(roomRoot.transform, false);
            oppRoot.transform.localPosition = new Vector3(0f, 0f, XiangYangConstants.WindowPlaneZ + 3.30f);
            GameObject oppBody = CreateMeshChild("OppositeBuildingTower", oppRoot.transform, boxMesh, matOppBuilding,
                new Vector3(0f, 1.5f, 0f), Quaternion.identity, new Vector3(11.0f, 5.0f, 0.85f));
            GameObject oppRoof = CreateMeshChild("OppositeBuildingParapet", oppRoot.transform, boxMesh, matWindowFrame,
                new Vector3(0f, 4.04f, 0f), Quaternion.identity, new Vector3(11.1f, 0.08f, 0.92f));
            GameObject courtyardStrip = CreateMeshChild("ExteriorCourtyardStrip", oppRoot.transform, boxMesh, matWallShade,
                new Vector3(0f, -2.22f, -1.6f), Quaternion.identity, new Vector3(14.0f, 0.10f, 5.2f));
            ctrl.oppositeBuildingRoot = oppRoot.transform;
            ctrl.oppositeBuildingBodyTr = oppBody.transform;
            ctrl.oppositeBuildingRoofTr = oppRoof.transform;
            ctrl.exteriorCourtyardStripGo = courtyardStrip;

            var skyRoot = new GameObject("ExteriorSkyBackdrop");
            skyRoot.transform.SetParent(roomRoot.transform, false);
            skyRoot.transform.localPosition = Vector3.zero;
            GameObject skyCenter = CreateMeshChild("SkyPanelCenter", skyRoot.transform, boxMesh, matSkyNoon,
                new Vector3(0f, 2.60f, 6.85f), Quaternion.identity, new Vector3(13.0f, 9.20f, 0.14f));
            GameObject skyLeft = CreateMeshChild("SkyPanelLeft", skyRoot.transform, boxMesh, matSkyNoon,
                new Vector3(-7.60f, 2.60f, 4.60f), Quaternion.Euler(0f, -42f, 0f), new Vector3(7.20f, 9.20f, 0.14f));
            GameObject skyRight = CreateMeshChild("SkyPanelRight", skyRoot.transform, boxMesh, matSkyNoon,
                new Vector3(7.60f, 2.60f, 4.60f), Quaternion.Euler(0f, 42f, 0f), new Vector3(7.20f, 9.20f, 0.14f));
            GameObject skyTop = CreateMeshChild("SkyPanelTop", skyRoot.transform, boxMesh, matSkyNoon,
                new Vector3(0f, 7.10f, 4.60f), Quaternion.identity, new Vector3(16.0f, 0.14f, 5.40f));
            ctrl.skyBackdropRoot = skyRoot;
            ctrl.skyBackdropRenderers = new[]
            {
                skyCenter.GetComponent<MeshRenderer>(),
                skyLeft.GetComponent<MeshRenderer>(),
                skyRight.GetComponent<MeshRenderer>(),
                skyTop.GetComponent<MeshRenderer>()
            };

            // --- 5E. Glowing 3D Solar Path Arc (Winter / Equinox / Summer) & Moving Sun Orb ---
            var solarArcRoot = new GameObject("SolarPathArcRoot");
            solarArcRoot.transform.SetParent(roomRoot.transform, false);
            ctrl.solarArcRoot = solarArcRoot.transform;

            ctrl.winterArcSegments = CreateSolarArcPool(solarArcRoot.transform, "WinterArc", XiangYangConstants.SolarArcSegmentsPerCurve, arcCapsuleMesh, matSolarArcWinter);
            ctrl.equinoxArcSegments = CreateSolarArcPool(solarArcRoot.transform, "EquinoxArc", XiangYangConstants.SolarArcSegmentsPerCurve, arcCapsuleMesh, matSolarArcEquinox);
            ctrl.summerArcSegments = CreateSolarArcPool(solarArcRoot.transform, "SummerArc", XiangYangConstants.SolarArcSegmentsPerCurve, arcCapsuleMesh, matSolarArcSummer);

            GameObject sunOrb = CreateMeshChild("SunOrbCore", solarArcRoot.transform, sphereMesh, matSunOrbCore,
                new Vector3(0f, 2.0f, 3.0f), Quaternion.identity, Vector3.one * 0.50f);
            GameObject sunHalo = CreateMeshChild("SunOrbHalo", solarArcRoot.transform, sphereMesh, matSunOrbHalo,
                new Vector3(0f, 2.0f, 3.0f), Quaternion.identity, Vector3.one * 0.85f);
            GameObject sunRay = CreateMeshChild("SunDirectionRay", solarArcRoot.transform, arcCapsuleMesh, matSolarArcEquinox,
                Vector3.zero, Quaternion.identity, Vector3.zero);
            ctrl.sunOrbTr = sunOrb.transform;
            ctrl.sunOrbHaloTr = sunHalo.transform;
            ctrl.sunRayTr = sunRay.transform;
            ctrl.sunRayRenderer = sunRay.GetComponent<MeshRenderer>();

            // =========================================================================
            // 6. HIGH-CONTRAST 3D ARCHITECTURAL HUD DECK (All buttons >= 60dp equiv)
            // =========================================================================
            BuildFloatingHudDeck(
                ctrl, boxMesh, sphereMesh,
                matHudGlass, matHudAccentGold, matHudAccentCyan, matHudBorder, matSunOrbCore, matMetalBrass);

            // 7. Verify Dual SpatialCamera invariant and initialize default pose
            SpatialCamera[] cams = UnityEngine.Object.FindObjectsByType<SpatialCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (cams.Length != 2)
                throw new Exception($"[XiangYangSceneBuilder] Expected 2 SpatialCameras, found {cams.Length}!");

            ctrl.InitializeForHeadlessVerification();

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
                throw new Exception($"[XiangYangSceneBuilder] Failed to save scene at {ScenePath}");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[XiangYangSceneBuilder] Scene baked cleanly to {ScenePath}. Dual SpatialCameras ready.");
            return ctrl;
        }

        private static void BuildHeroShowroomFurniture(
            Transform roomParent,
            Mesh boxMesh,
            Mesh cylMesh,
            Mesh lampShadeMesh,
            Mesh sunQuadXZMesh,
            Mesh heroSofaMesh,
            Mesh heroTableMesh,
            Mesh heroArmchairMesh,
            Mesh heroLampMesh,
            Mesh heroPlantMesh,
            Mesh heroSunCatMesh,
            Mesh heroSundialMesh,
            Mesh heroWorkDeskMesh,
            Mesh heroLedgeVesselsMesh,
            Material matRug,
            Material matFloorOak,
            Material matWalnut,
            Material matBronze,
            Material matBrass,
            Material matWallArt,
            Material matWallShade,
            Material matContactShadow,
            Material matHeroSofa,
            Material matHeroTable,
            Material matHeroArmchair,
            Material matHeroLamp,
            Material matHeroPlant,
            Material matHeroSunCat,
            Material matHeroSundial,
            Material matHeroWorkDesk,
            Material matHeroLedgeVessels)
        {
            var furnRoot = new GameObject("LivingRoomFurniture");
            furnRoot.transform.SetParent(roomParent, false);

            // 1. Plush Full-Bleed Woven Wool Boucle Area Rug anchoring sofa, coffee table & armchair front edge (top at y = 0.008m)
            CreateMeshChild("WovenAreaRug", furnRoot.transform, boxMesh, matRug,
                new Vector3(-0.34f, 0.004f, 0.50f), Quaternion.identity, new Vector3(2.24f, 0.008f, 2.38f));

            // 2. Hero 3-Seater Oatmeal Linen Sofa (along left wall facing +X; backrest at -X, feet flush at y = 0.000m)
            const float sofaScale = 2.02f;
            float sofaHalfH = heroSofaMesh.bounds.extents.y * sofaScale;
            CreateMeshChild("Hero_Sofa", furnRoot.transform, heroSofaMesh, matHeroSofa,
                new Vector3(-1.33f, sofaHalfH, 0.44f), Quaternion.identity, Vector3.one * sofaScale);
            CreateMeshChild("Shadow_HeroSofa", furnRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-1.33f, 0.010f, 0.44f), Quaternion.identity, new Vector3(1.16f, 1f, 2.24f));

            // 3. Hero White Oak Coffee Table with Teapot & Hardcover Book (feet flush at y = 0.000m, tabletop y ~ 0.40m)
            const float tableScale = 1.08f;
            float tableHalfH = heroTableMesh.bounds.extents.y * tableScale;
            CreateMeshChild("Hero_CoffeeTable", furnRoot.transform, heroTableMesh, matHeroTable,
                new Vector3(-0.22f, tableHalfH, 0.56f), Quaternion.identity, Vector3.one * tableScale);
            CreateMeshChild("Shadow_HeroCoffeeTable", furnRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-0.22f, 0.010f, 0.56f), Quaternion.identity, new Vector3(0.94f, 1f, 1.32f));

            // 4. Hero Sculptural Brushed-Brass & Pleated Dome Floor Lamp (back-left corner arcing gracefully over sofa!)
            const float lampScale = 1.74f;
            float lampHalfH = heroLampMesh.bounds.extents.y * lampScale;
            CreateMeshChild("Hero_FloorLamp", furnRoot.transform, heroLampMesh, matHeroLamp,
                new Vector3(-1.50f, lampHalfH, -0.82f), Quaternion.Euler(0f, -138f, 0f), Vector3.one * lampScale);
            CreateMeshChild("Shadow_HeroFloorLamp", furnRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-1.50f, 0.005f, -0.82f), Quaternion.identity, new Vector3(0.50f, 1f, 0.50f));

            // 5. Hero Potted Fiddle-Leaf Fig in Ribbed Ceramic Planter (luminous front-left window bay, flush y = 0.000m)
            const float plantScale = 1.46f;
            float plantHalfH = heroPlantMesh.bounds.extents.y * plantScale;
            CreateMeshChild("Hero_Plant", furnRoot.transform, heroPlantMesh, matHeroPlant,
                new Vector3(-1.42f, plantHalfH, 1.78f), Quaternion.Euler(0f, 22f, 0f), Vector3.one * plantScale);
            CreateMeshChild("Shadow_HeroPlant", furnRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-1.42f, 0.005f, 1.78f), Quaternion.identity, new Vector3(0.58f, 1f, 0.58f));

            // 6. Hero Japandi White-Oak & Boucle Accent Armchair (paired cleanly with right-side desk & lounge conversation zone)
            const float chairScale = 0.84f;
            float chairHalfH = heroArmchairMesh.bounds.extents.y * chairScale;
            CreateMeshChild("Hero_Armchair", furnRoot.transform, heroArmchairMesh, matHeroArmchair,
                new Vector3(0.76f, chairHalfH, 0.94f), Quaternion.Euler(0f, 146f, 0f), Vector3.one * chairScale);
            CreateMeshChild("Shadow_HeroArmchair", furnRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(0.76f, 0.010f, 0.94f), Quaternion.identity, new Vector3(0.92f, 1f, 0.92f));

            // 7. Hero Sculpted Scandinavian White-Oak & Dark-Bronze Work Desk with Laptop, Mug & Brass Lamp (16,360 tris, replaces 14 primitives!)
            //    Total height 1.178m (tabletop y ~ 0.737m, 16cm clearance below WallDaylightRatingPlaque bottom at y = 1.34m)
            var deskRoot = new GameObject("WorkDeskGroup");
            deskRoot.transform.SetParent(furnRoot.transform, false);
            const float deskScale = 1.28f;
            float deskHalfH = heroWorkDeskMesh.bounds.extents.y * deskScale;
            CreateMeshChild("Hero_WorkDesk", deskRoot.transform, heroWorkDeskMesh, matHeroWorkDesk,
                new Vector3(1.50f, deskHalfH, 1.02f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * deskScale);
            CreateMeshChild("Shadow_WorkDesk", deskRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(1.50f, 0.005f, 1.02f), Quaternion.identity, new Vector3(0.94f, 1f, 1.62f));

            // 8. Large Walnut-Framed Wabi-Sabi Plaster Relief Gallery Painting centered above Hero_Sofa on Left Wall
            var artRoot = new GameObject("GalleryReliefArtwork");
            artRoot.transform.SetParent(furnRoot.transform, false);
            CreateMeshChild("WallArtFrameWalnut", artRoot.transform, boxMesh, matWalnut,
                new Vector3(-1.882f, 1.66f, 0.44f), Quaternion.identity, new Vector3(0.032f, 0.98f, 0.98f));
            CreateMeshChild("WallArtReliefCanvas", artRoot.transform, boxMesh, matWallArt,
                new Vector3(-1.864f, 1.66f, 0.44f), Quaternion.identity, new Vector3(0.014f, 0.90f, 0.90f));

            // 9. Minimalist Floating Walnut Architectural Ledge with Hero Wabi-Sabi Ceramic & Brass Vessels on Travertine Tray (19,758 tris)
            var ledgeRoot = new GameObject("FloatingWallLedge");
            ledgeRoot.transform.SetParent(furnRoot.transform, false);
            CreateMeshChild("WalnutLedgePlank", ledgeRoot.transform, boxMesh, matWalnut,
                new Vector3(1.78f, 1.32f, -0.78f), Quaternion.identity, new Vector3(0.22f, 0.032f, 1.12f));
            const float vesselsScale = 0.33f;
            float vesselsHalfH = heroLedgeVesselsMesh.bounds.extents.y * vesselsScale;
            CreateMeshChild("Hero_LedgeVessels", ledgeRoot.transform, heroLedgeVesselsMesh, matHeroLedgeVessels,
                new Vector3(1.775f, 1.336f + vesselsHalfH - 0.002f, -0.78f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * vesselsScale);

            // 10. Sunlit Bay-Windowsill Hero Props (y_sill = 0.7575m, z = 2.09m):
            //     Left bay: Curled-up sleeping ginger cat on woven oatmeal cushion basking in golden winter sun!
            //     Right bay: Museum brushed-brass & walnut equatorial armillary sundial!
            var sillPropsRoot = new GameObject("WindowSillHeroProps");
            sillPropsRoot.transform.SetParent(furnRoot.transform, false);
            const float sillTopY = 0.7575f;
            const float sillPropZ = 2.09f;

            // Woven oatmeal cushion pad under SunCat (matches living-room boucle rug)
            CreateMeshChild("SunCatCushionPad", sillPropsRoot.transform, cylMesh, matRug,
                new Vector3(-0.72f, sillTopY + 0.011f, sillPropZ), Quaternion.identity, new Vector3(0.41f, 0.022f, 0.30f));
            CreateMeshChild("Shadow_HeroSunCat", sillPropsRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(-0.72f, sillTopY + 0.002f, sillPropZ), Quaternion.identity, new Vector3(0.46f, 1f, 0.34f));
            const float sunCatScale = 0.36f;
            float sunCatHalfH = heroSunCatMesh.bounds.extents.y * sunCatScale;
            CreateMeshChild("Hero_SunCat", sillPropsRoot.transform, heroSunCatMesh, matHeroSunCat,
                new Vector3(-0.72f, sillTopY + 0.020f + sunCatHalfH - 0.006f, sillPropZ),
                Quaternion.Euler(0f, 70f, 0f), Vector3.one * sunCatScale);

            // Museum Brushed-Brass Equatorial Armillary Sundial on Right Bay Sill
            const float sundialScale = 0.31f;
            float sundialHalfH = heroSundialMesh.bounds.extents.y * sundialScale;
            CreateMeshChild("Hero_Sundial", sillPropsRoot.transform, heroSundialMesh, matHeroSundial,
                new Vector3(0.72f, sillTopY + sundialHalfH - 0.002f, sillPropZ),
                Quaternion.Euler(0f, -24f, 0f), Vector3.one * sundialScale);
            CreateMeshChild("Shadow_HeroSundial", sillPropsRoot.transform, sunQuadXZMesh, matContactShadow,
                new Vector3(0.72f, sillTopY + 0.002f, sillPropZ), Quaternion.identity, new Vector3(0.26f, 1f, 0.26f));
        }

        private static void BuildRightWallRatingPlaque(
            XiangYangController ctrl,
            Transform roomParent,
            Mesh boxMesh,
            Material matWalnut,
            Material matBrass,
            Material matGlass,
            Material matGold)
        {
            // Flush architectural walnut+brass diagnostic plaque on Right Wall above the oak work desk (x_wall_inner = 1.90m)
            // Rotated +90 deg around Y -> local -Z faces -X straight into the living room!
            var boardRoot = new GameObject("WallDaylightRatingPlaque");
            boardRoot.transform.SetParent(roomParent, false);
            boardRoot.transform.localPosition = new Vector3(1.868f, 1.72f, 1.48f);
            boardRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            boardRoot.transform.localScale = Vector3.one;
            ctrl.wallRatingBoardRoot = boardRoot;

            CreateMeshChild("PlaqueWalnutFrame", boardRoot.transform, boxMesh, matWalnut,
                new Vector3(0f, 0f, 0.018f), Quaternion.identity, new Vector3(1.24f, 0.76f, 0.024f));
            CreateMeshChild("PlaqueBrassInlay", boardRoot.transform, boxMesh, matBrass,
                new Vector3(0f, 0f, 0.010f), Quaternion.identity, new Vector3(1.18f, 0.70f, 0.018f));
            CreateMeshChild("PlaqueObsidianFace", boardRoot.transform, boxMesh, matGlass,
                new Vector3(0f, 0f, 0.004f), Quaternion.identity, new Vector3(1.14f, 0.66f, 0.014f));

            GameObject accentBar = CreateMeshChild("PlaqueGradeAccentBar", boardRoot.transform, boxMesh, matGold,
                new Vector3(0f, 0.305f, -0.004f), Quaternion.identity, new Vector3(1.06f, 0.020f, 0.010f));
            ctrl.wallRatingAccentBarRenderer = accentBar.GetComponent<MeshRenderer>();

            ctrl.txtBoardTitle = CreateNativeText(
                "WallBoardTitle", boardRoot.transform, new Vector3(0f, 0.232f, -0.016f),
                "买房采光评级 · 北京 · 正南 · 22F(无遮挡)", 36, new Vector2(1.10f, 0.088f),
                new Color(0.90f, 0.93f, 0.97f, 1f), new Color(0.06f, 0.09f, 0.14f, 0.78f));

            ctrl.txtBoardGrade = CreateNativeText(
                "WallBoardGrade", boardRoot.transform, new Vector3(0f, 0.086f, -0.016f),
                "★ S 级 · 黄金采光 (100分)", 60, new Vector2(1.10f, 0.146f),
                new Color(1.00f, 0.93f, 0.62f, 1f), new Color(0.08f, 0.10f, 0.15f, 0.92f));

            ctrl.txtBoardQuilt = CreateNativeText(
                "WallBoardQuilt", boardRoot.transform, new Vector3(0f, -0.074f, -0.016f),
                "冬至 9.0h · 最佳晒被 07:50-16:40", 38, new Vector2(1.10f, 0.112f),
                Color.white, new Color(0.06f, 0.09f, 0.14f, 0.80f));

            ctrl.txtBoardAdvice = CreateNativeText(
                "WallBoardAdvice", boardRoot.transform, new Vector3(0f, -0.214f, -0.016f),
                "西晒: 低 · 冬暖夏凉，沙发全天暖阳首选", 34, new Vector2(1.10f, 0.112f),
                new Color(0.96f, 0.90f, 0.78f, 1f), new Color(0.06f, 0.09f, 0.14f, 0.80f));
        }

        private static Transform[] CreateSolarArcPool(Transform parent, string prefix, int count, Mesh capsuleMesh, Material mat)
        {
            var segs = new Transform[count];
            for (int i = 0; i < count; ++i)
            {
                GameObject seg = CreateMeshChild($"{prefix}_{i:D2}", parent, capsuleMesh, mat,
                    Vector3.zero, Quaternion.identity, Vector3.zero);
                segs[i] = seg.transform;
            }
            return segs;
        }

        private static void BuildFloatingHudDeck(
            XiangYangController ctrl,
            Mesh boxMesh,
            Mesh sphereMesh,
            Material matGlass,
            Material matGold,
            Material matCyan,
            Material matBorder,
            Material matWhiteGold,
            Material matBrass)
        {
            var hudRoot = new GameObject("XiangYangHudDeck");
            hudRoot.transform.position = XiangYangConstants.FullHudPos;
            hudRoot.transform.rotation = Quaternion.Euler(XiangYangConstants.FullHudPitchDeg, XiangYangConstants.FullHudYawDeg, 0f);
            hudRoot.transform.localScale = Vector3.one * XiangYangConstants.FullHudScale;
            ctrl.hudRoot = hudRoot.transform;

            // Smoked obsidian-walnut glass deck backing + brushed champagne-brass top accent bar & grab handle
            CreateMeshChild("HudDeckBacking", hudRoot.transform, boxMesh, matGlass,
                new Vector3(0f, 0f, 0.018f), Quaternion.identity, new Vector3(0.98f, 0.410f, 0.016f));
            CreateMeshChild("HudDeckTopAccent", hudRoot.transform, boxMesh, matBrass,
                new Vector3(0f, 0.203f, 0.012f), Quaternion.identity, new Vector3(0.96f, 0.005f, 0.012f));

            GameObject grabBar = CreateMeshChild("HudGrabHandle", hudRoot.transform, boxMesh, matBorder,
                new Vector3(0f, 0.220f, 0.004f), Quaternion.identity, new Vector3(0.20f, 0.012f, 0.016f));
            var grabCol = grabBar.AddComponent<BoxCollider>();
            grabCol.size = new Vector3(1.25f, 3.0f, 2.5f);
            grabBar.AddComponent<SpatialAdapterHoverEffect>();
            grabBar.AddComponent<XiangYangInteractable>().kind = InteractableKind.GrabHudHandle;

            // Redesigned HUD Visual Hierarchy:
            // Line 1 (24pt context): City · Orientation · Floor(spacing) | Date · Time · Elevation
            // Line 2 (32pt BOLD HERO CONCLUSION!): Direct-sun floor depth + livable sofa conclusion + daily hours!
            ctrl.txtHeader = CreateNativeText(
                "HudHeaderText", hudRoot.transform, new Vector3(0f, 0.166f, -0.014f),
                "北京 · 正南 · 22F(无遮挡)  |  冬至 12-21 13:00 · 仰角25.4°", 24, new Vector2(0.95f, 0.044f),
                new Color(0.90f, 0.93f, 0.97f, 1f), new Color(0.06f, 0.09f, 0.14f, 0.80f));

            ctrl.txtMetrics = CreateNativeText(
                "HudMetricsText", hudRoot.transform, new Vector3(0f, 0.108f, -0.014f),
                "直射进深 4.38m(4m+) · 沙发有阳光 · 今日 9.0h", 32, new Vector2(0.95f, 0.058f),
                new Color(1.00f, 0.94f, 0.68f, 1f), new Color(0.08f, 0.10f, 0.15f, 0.92f));

            // Row 1: 5 Main Parameter & Space-Mode Buttons (0.176m x 0.054m -> comfortably >= 2.1 deg!)
            float row1Y = 0.040f;
            CreateHudButton(hudRoot.transform, "BtnCity", new Vector3(-0.376f, row1Y, 0f), new Vector2(0.176f, 0.054f),
                "城市: 北京", InteractableKind.BtnCity, boxMesh, matGlass, matBorder, out ctrl.txtBtnCity, out _);

            CreateHudButton(hudRoot.transform, "BtnOrientation", new Vector3(-0.188f, row1Y, 0f), new Vector2(0.176f, 0.054f),
                "朝向: 正南", InteractableKind.BtnOrientation, boxMesh, matGlass, matBorder, out ctrl.txtBtnOrientation, out _);

            CreateHudButton(hudRoot.transform, "BtnOcclusion", new Vector3(0.000f, row1Y, 0f), new Vector2(0.176f, 0.054f),
                "楼层: 高层22F", InteractableKind.BtnOcclusion, boxMesh, matGlass, matBorder, out ctrl.txtBtnOcclusion, out _);

            CreateHudButton(hudRoot.transform, "BtnAutoPlay", new Vector3(0.188f, row1Y, 0f), new Vector2(0.176f, 0.054f),
                "四季延时", InteractableKind.BtnAutoPlay, boxMesh, matGlass, matBorder, out ctrl.txtBtnAutoPlay, out ctrl.btnAutoPlayBorderRenderer);

            CreateHudButton(hudRoot.transform, "BtnToggleSpace", new Vector3(0.376f, row1Y, 0f), new Vector2(0.176f, 0.054f),
                "缩回桌案沙盘", InteractableKind.BtnToggleSpace, boxMesh, matGlass, matCyan, out ctrl.txtBtnSpace, out ctrl.btnSpaceBorderRenderer);

            // Row 2: One-Click Solstice Toggle (冬夏瞬切) + 4 Solar Term Presets + Continuous 365-Day Date Scrubber Track
            // Strictly maintains [-0.464..+0.460] outer X envelope -> ZERO SharedVolume bounds change & 0 new materials!
            float row2Y = -0.030f;
            CreateHudButton(hudRoot.transform, "BtnSolsticeToggle", new Vector3(-0.372f, row2Y, 0f), new Vector2(0.184f, 0.052f),
                "冬夏瞬切: 冬", InteractableKind.BtnSolsticeToggle, boxMesh, matGlass, matGold,
                out ctrl.txtBtnSolsticeToggle, out ctrl.btnSolsticeToggleBorderRenderer, fontSize: 21);

            ctrl.termButtonBorderRenderers = new MeshRenderer[4];
            CreateHudButton(hudRoot.transform, "BtnTermWinter", new Vector3(-0.232f, row2Y, 0f), new Vector2(0.072f, 0.050f),
                "冬至", InteractableKind.BtnTermWinter, boxMesh, matGlass, matGold, out ctrl.txtBtnTermWinter, out ctrl.termButtonBorderRenderers[0], fontSize: 21);
            CreateHudButton(hudRoot.transform, "BtnTermSpring", new Vector3(-0.152f, row2Y, 0f), new Vector2(0.072f, 0.050f),
                "春分", InteractableKind.BtnTermSpring, boxMesh, matGlass, matBorder, out ctrl.txtBtnTermSpring, out ctrl.termButtonBorderRenderers[1], fontSize: 21);
            CreateHudButton(hudRoot.transform, "BtnTermSummer", new Vector3(-0.072f, row2Y, 0f), new Vector2(0.072f, 0.050f),
                "夏至", InteractableKind.BtnTermSummer, boxMesh, matGlass, matBorder, out ctrl.txtBtnTermSummer, out ctrl.termButtonBorderRenderers[2], fontSize: 21);
            CreateHudButton(hudRoot.transform, "BtnTermAutumn", new Vector3(0.008f, row2Y, 0f), new Vector2(0.072f, 0.050f),
                "秋分", InteractableKind.BtnTermAutumn, boxMesh, matGlass, matBorder, out ctrl.txtBtnTermAutumn, out ctrl.termButtonBorderRenderers[3], fontSize: 21);

            // Continuous Date Scrubber Track (x in [+0.072..+0.460], width 0.388m -> clean 2.8cm clearance from BtnTermAutumn!)
            GameObject dateTrack = CreateMeshChild("DateScrubberTrack", hudRoot.transform, boxMesh, matBorder,
                new Vector3(0.266f, row2Y, 0f), Quaternion.identity, new Vector3(0.388f, 0.012f, 0.010f));
            var dateCol = dateTrack.AddComponent<BoxCollider>();
            dateCol.size = new Vector3(1.06f, 4.2f, 3.6f);
            dateTrack.AddComponent<SpatialAdapterHoverEffect>();
            dateTrack.AddComponent<XiangYangInteractable>().kind = InteractableKind.DateScrubber;
            ctrl.dateTrackTr = dateTrack.transform;

            GameObject dateBead = CreateMeshChild("DateScrubberBead", hudRoot.transform, sphereMesh, matGold,
                new Vector3(0.44f, row2Y, -0.014f), Quaternion.identity, Vector3.one * 0.036f);
            var dateBeadCol = dateBead.AddComponent<SphereCollider>();
            dateBeadCol.radius = 1.1f;
            dateBead.AddComponent<SpatialAdapterHoverEffect>();
            dateBead.AddComponent<XiangYangInteractable>().kind = InteractableKind.DateScrubber;
            ctrl.dateBeadTr = dateBead.transform;

            // Row 3: Full-Width Continuous Time-of-Day Scrubber Track (06:00 - 19:00) with Segmented Direct-Sun Bars!
            float row3Y = -0.100f;
            ctrl.txtTimeStart = CreateNativeText("TimeLabelStart", hudRoot.transform, new Vector3(-0.430f, row3Y, -0.014f),
                "06:00", 20, new Vector2(0.080f, 0.038f), Color.white, new Color(0.06f, 0.09f, 0.14f, 0.55f));
            ctrl.txtTimeEnd = CreateNativeText("TimeLabelEnd", hudRoot.transform, new Vector3(0.430f, row3Y, -0.014f),
                "19:00", 20, new Vector2(0.080f, 0.038f), Color.white, new Color(0.06f, 0.09f, 0.14f, 0.55f));

            GameObject timeTrack = CreateMeshChild("TimeScrubberTrack", hudRoot.transform, boxMesh, matBorder,
                new Vector3(0.0f, row3Y, 0f), Quaternion.identity, new Vector3(0.740f, 0.012f, 0.010f));
            var timeCol = timeTrack.AddComponent<BoxCollider>();
            timeCol.size = new Vector3(1.04f, 4.2f, 3.6f);
            timeTrack.AddComponent<SpatialAdapterHoverEffect>();
            timeTrack.AddComponent<XiangYangInteractable>().kind = InteractableKind.TimeScrubber;
            ctrl.timeTrackTr = timeTrack.transform;

            // Pre-baked Segmented Golden Direct-Sun Bars (displays split 3F morning/afternoon windows with true shaded noon gap!)
            ctrl.daylightSpanBarTrs = new Transform[XiangYangConstants.MaxDaylightSpanSegments];
            for (int s = 0; s < XiangYangConstants.MaxDaylightSpanSegments; ++s)
            {
                GameObject spanBar = CreateMeshChild($"DaylightSpanBar_{s}", hudRoot.transform, boxMesh, matGold,
                    new Vector3(0.0f, row3Y, -0.005f), Quaternion.identity, Vector3.zero);
                ctrl.daylightSpanBarTrs[s] = spanBar.transform;
            }
            ctrl.daylightSpanBarTr = ctrl.daylightSpanBarTrs[0];

            GameObject timeBead = CreateMeshChild("TimeScrubberBead", hudRoot.transform, sphereMesh, matWhiteGold,
                new Vector3(0.03f, row3Y, -0.014f), Quaternion.identity, Vector3.one * 0.040f);
            var timeBeadCol = timeBead.AddComponent<SphereCollider>();
            timeBeadCol.radius = 1.1f;
            timeBead.AddComponent<SpatialAdapterHoverEffect>();
            timeBead.AddComponent<XiangYangInteractable>().kind = InteractableKind.TimeScrubber;
            ctrl.timeBeadTr = timeBead.transform;

            // Footer: Explicit Compliance Disclaimer (Fable R14 hard redline — always visible inside frame!)
            ctrl.txtDisclaimer = CreateNativeText(
                "HudComplianceDisclaimer", hudRoot.transform, new Vector3(0f, -0.168f, -0.014f),
                XiangYangConstants.ComplianceDisclaimer, 19, new Vector2(0.95f, 0.040f),
                new Color(0.86f, 0.90f, 0.96f, 1f), new Color(0.05f, 0.07f, 0.11f, 0.78f));

            ctrl.allHudNativeTexts = new[]
            {
                ctrl.txtHeader,
                ctrl.txtMetrics,
                ctrl.txtBtnCity,
                ctrl.txtBtnOrientation,
                ctrl.txtBtnOcclusion,
                ctrl.txtBtnAutoPlay,
                ctrl.txtBtnSpace,
                ctrl.txtBtnTermWinter,
                ctrl.txtBtnTermSpring,
                ctrl.txtBtnTermSummer,
                ctrl.txtBtnTermAutumn,
                ctrl.txtTimeStart,
                ctrl.txtTimeEnd,
                ctrl.txtDisclaimer,
                ctrl.txtBtnSolsticeToggle,
                ctrl.txtBoardTitle,
                ctrl.txtBoardGrade,
                ctrl.txtBoardQuilt,
                ctrl.txtBoardAdvice
            };
        }

        private static void CreateHudButton(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector2 size,
            string label,
            InteractableKind kind,
            Mesh boxMesh,
            Material glassMat,
            Material borderMat,
            out SpatialAdapterNativeText textComp,
            out MeshRenderer borderRenderer,
            int fontSize = 22)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;

            GameObject rim = CreateMeshChild("BorderRim", holder.transform, boxMesh, borderMat,
                new Vector3(0f, 0f, 0.002f), Quaternion.identity, new Vector3(size.x, size.y, 0.012f));
            borderRenderer = rim.GetComponent<MeshRenderer>();

            GameObject body = CreateMeshChild("GlassBody", holder.transform, boxMesh, glassMat,
                Vector3.zero, Quaternion.identity, new Vector3(size.x - 0.008f, size.y - 0.007f, 0.016f));
            var col = body.AddComponent<BoxCollider>();
            col.size = new Vector3(1.10f, 1.25f, 2.2f);
            body.AddComponent<SpatialAdapterHoverEffect>();
            body.AddComponent<XiangYangInteractable>().kind = kind;

            textComp = CreateNativeText(
                $"{name}_Label", holder.transform, new Vector3(0f, 0f, -0.017f),
                label, fontSize, new Vector2(size.x - 0.008f, size.y - 0.006f),
                Color.white, new Color(0.06f, 0.08f, 0.12f, 0.18f));
        }

        private static SpatialAdapterNativeText CreateNativeText(
            string name, Transform parent, Vector3 localPos, string text, int fontSize,
            Vector2 bgSize, Color textColor, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var nt = go.AddComponent<SpatialAdapterNativeText>();
            nt.Text = text;
            nt.TextSize = fontSize;
            nt.TextColor = textColor;
            nt.Justification = TextJustification.Center;
            nt.BackgroundColor = bgColor;
            nt.BackgroundSize = bgSize;
            nt.BackgroundCornerRadius = 10;
            return nt;
        }

        private static GameObject CreateMeshChild(
            string name, Transform parent, Mesh mesh, Material sharedMat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // =========================================================================
        // Settings, Shared Volume Config, Materials & Android Export Config
        // =========================================================================

        private static SpatialCameraConfiguration BuildOrLoadSharedVolumeCameraConfig()
        {
            SpatialCameraConfiguration cfg =
                AssetDatabase.LoadAssetAtPath<SpatialCameraConfiguration>(SharedVolumeCameraConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SpatialCameraConfiguration>();
                cfg.mode = SpatialCamera.CameraMode.Constrained;
                cfg.outputDimensions = XiangYangConstants.SharedVolumeOutputDimensions;
                AssetDatabase.CreateAsset(cfg, SharedVolumeCameraConfigPath);
            }
            else
            {
                cfg.mode = SpatialCamera.CameraMode.Constrained;
                cfg.outputDimensions = XiangYangConstants.SharedVolumeOutputDimensions;
                EditorUtility.SetDirty(cfg);
            }
            AssetDatabase.SaveAssets();
            return cfg;
        }

        private static void ConfigureSpatialAdapterSettings()
        {
            SpatialCameraConfiguration unconstrainedCfg =
                AssetDatabase.LoadAssetAtPath<SpatialCameraConfiguration>(UnconstrainedCameraConfigPath);

            var runtimeSettings = AssetDatabase.LoadAssetAtPath<SpatialAdapterRuntimeSettings>(RuntimeSettingsPath);
            if (runtimeSettings != null && unconstrainedCfg != null)
            {
                var so = new SerializedObject(runtimeSettings);
                so.FindProperty("m_enableSpatialAdapter").boolValue = true;
                so.FindProperty("m_defaultSpatialCameraConfiguration").objectReferenceValue = unconstrainedCfg;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(runtimeSettings);
            }

            var exporterSettings = AssetDatabase.LoadAssetAtPath<SpatialAdapterExporterSettings>(ExporterSettingsPath);
            if (exporterSettings != null)
            {
                var so = new SerializedObject(exporterSettings);
                so.FindProperty("m_exportMaterials").boolValue = true;
                so.FindProperty("m_exportShaderGraphs").boolValue = false;
                so.FindProperty("m_exportAssetBundle").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(exporterSettings);
            }

            AssetDatabase.SaveAssets();
        }

        private static void EnsureAndroidPlayerSettings()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.oliverluo.xiangyang");
            PlayerSettings.companyName = "OliverLuo";
            PlayerSettings.productName = "向阳";
            PlayerSettings.bundleVersion = "4.0.0";
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.SplashScreen.show = false;
#if UNITY_6000_0_OR_NEWER
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
#endif
#if UNITY_ANDROID
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.None;
#endif
#pragma warning disable CS0618
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
#pragma warning restore CS0618
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            AssignAppIcon();
            AssetDatabase.SaveAssets();
        }

        private static void AssignAppIcon()
        {
            Texture2D appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (appIcon == null)
                appIcon = XiangYangProceduralAssets.BuildAppIconTexture(AppIconPath);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Any);

            int[] anySizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Android, IconKind.Any);
            if (anySizes != null && anySizes.Length > 0)
            {
                var icons = new Texture2D[anySizes.Length];
                for (int i = 0; i < icons.Length; ++i) icons[i] = appIcon;
                PlayerSettings.SetIcons(NamedBuildTarget.Android, icons, IconKind.Any);
            }

#if UNITY_ANDROID
#pragma warning disable CS0618
            AssignPlatformIcons(UnityEditor.Android.AndroidPlatformIconKind.Round, appIcon);
            AssignPlatformIcons(UnityEditor.Android.AndroidPlatformIconKind.Legacy, appIcon);
#pragma warning restore CS0618
#endif
        }

#if UNITY_ANDROID
        private static void AssignPlatformIcons(PlatformIconKind kind, Texture2D appIcon)
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            if (icons == null || icons.Length == 0) return;
            for (int i = 0; i < icons.Length; ++i)
                icons[i].SetTexture(appIcon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
#endif

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(TexturesDir);
            Directory.CreateDirectory(MeshesDir);
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static void CleanObsoleteGeneratedMaterials()
        {
            if (!Directory.Exists(MaterialsDir)) return;
            foreach (string file in Directory.GetFiles(MaterialsDir, "*.mat", SearchOption.TopDirectoryOnly))
                AssetDatabase.DeleteAsset(file.Replace("\\", "/"));
        }

        private static void CleanObsoleteGeneratedTextures()
        {
            if (!Directory.Exists(TexturesDir)) return;
            foreach (string file in Directory.GetFiles(TexturesDir, "*.png", SearchOption.TopDirectoryOnly))
            {
                string fname = Path.GetFileName(file);
                if (!string.Equals(fname, "HudBevelAO.png", StringComparison.OrdinalIgnoreCase))
                    AssetDatabase.DeleteAsset(file.Replace("\\", "/"));
            }
        }

        private static void ConfigureHeroModelImporters()
        {
            if (!Directory.Exists(HeroModelsDir))
                throw new Exception($"[XiangYangSceneBuilder] Missing Hero models directory: {HeroModelsDir}");

            string[] objFiles = Directory.GetFiles(HeroModelsDir, "Hero_*.obj", SearchOption.TopDirectoryOnly);
            if (objFiles.Length < 7)
                throw new Exception($"[XiangYangSceneBuilder] Expected 7 Hero_*.obj models in {HeroModelsDir}, found {objFiles.Length}");

            foreach (string file in objFiles)
            {
                string assetPath = file.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; dirty = true; }
                if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; dirty = true; }
                if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
                if (importer.meshCompression != ModelImporterMeshCompression.Off) { importer.meshCompression = ModelImporterMeshCompression.Off; dirty = true; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
                if (importer.importCameras) { importer.importCameras = false; dirty = true; }
                if (importer.importLights) { importer.importLights = false; dirty = true; }
                if (importer.meshOptimizationFlags != 0) { importer.meshOptimizationFlags = 0; dirty = true; }

                if (dirty)
                    importer.SaveAndReimport();
            }
        }

        private static void ConfigurePbrTextureImporters()
        {
            string[] dirs = { HeroTexturesDir, ArchTexturesDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string file in Directory.GetFiles(dir, "*.png", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = file.Replace("\\", "/");
                    string fname = Path.GetFileName(assetPath);
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null) continue;

                    bool isNormal = fname.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                    bool isMS = fname.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase);
                    bool isAO = fname.EndsWith("_AO.png", StringComparison.OrdinalIgnoreCase);
                    bool isSoftFx = fname.Equals("SunPatchSoft.png", StringComparison.OrdinalIgnoreCase)
                        || fname.Equals("SunBeamFade.png", StringComparison.OrdinalIgnoreCase)
                        || fname.Equals("ContactShadowSoft.png", StringComparison.OrdinalIgnoreCase)
                        || fname.Equals("Arch_SheerLinen_BaseMap.png", StringComparison.OrdinalIgnoreCase);
                    bool repeatWrap = fname.StartsWith("Arch_FloorOak", StringComparison.OrdinalIgnoreCase)
                        || fname.StartsWith("Arch_WallPlaster", StringComparison.OrdinalIgnoreCase)
                        || fname.StartsWith("Arch_OppFacade", StringComparison.OrdinalIgnoreCase)
                        || fname.StartsWith("Arch_SheerLinen", StringComparison.OrdinalIgnoreCase);

                    importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.convertToNormalmap = false;
                    importer.sRGBTexture = !(isNormal || isMS || isAO);
                    importer.alphaSource = (isMS || isSoftFx)
                        ? TextureImporterAlphaSource.FromInput
                        : TextureImporterAlphaSource.None;
                    importer.alphaIsTransparency = isSoftFx;
                    // SpatialAdapter GLB exporter blits mip 0 on GPU & reads normal PNGs from disk:
                    // disabling Unity mipmaps & CPU isReadable eliminates duplicate runtime RAM / PSS bloat!
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = 1024;
                    importer.wrapMode = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.isReadable = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;

                    var androidSettings = new TextureImporterPlatformSettings
                    {
                        name = "Android",
                        overridden = true,
                        maxTextureSize = 1024,
                        resizeAlgorithm = TextureResizeAlgorithm.Mitchell,
                        compressionQuality = 100,
                        format = (isMS || isSoftFx)
                            ? TextureImporterFormat.RGBA32
                            : (isNormal || isAO)
                                ? TextureImporterFormat.ASTC_6x6
                                : TextureImporterFormat.ASTC_4x4
                    };
                    importer.SetPlatformTextureSettings(androidSettings);
                    importer.SaveAndReimport();
                }
            }
        }

        private static Texture2D LoadRequiredTexture(string assetPath)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
                throw new Exception($"[XiangYangSceneBuilder] Missing required PBR texture: {assetPath}");
            return tex;
        }

        private static void LoadHeroTextureSet(
            string heroName,
            out Texture2D baseMap,
            out Texture2D normalMap,
            out Texture2D msMap,
            out Texture2D aoMap)
        {
            baseMap = LoadRequiredTexture($"{HeroTexturesDir}/Hero_{heroName}_BaseMap.png");
            normalMap = LoadRequiredTexture($"{HeroTexturesDir}/Hero_{heroName}_Normal.png");
            msMap = LoadRequiredTexture($"{HeroTexturesDir}/Hero_{heroName}_MetallicSmoothness.png");
            aoMap = LoadRequiredTexture($"{HeroTexturesDir}/Hero_{heroName}_AO.png");
        }

        private static Mesh LoadRequiredHeroMesh(string assetPath)
        {
            Mesh found = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (found == null)
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                for (int i = 0; i < subAssets.Length; ++i)
                {
                    if (subAssets[i] is Mesh m)
                    {
                        found = m;
                        break;
                    }
                }
            }
            if (found == null)
                throw new Exception($"[XiangYangSceneBuilder] Failed to load Mesh from {assetPath}");

            Bounds b = found.bounds;
            Debug.Log(
                $"[XiangYangSceneBuilder] Loaded Hero Mesh '{found.name}' ({assetPath}): " +
                $"verts={found.vertexCount}, tris={found.triangles.Length / 3}, tangents={found.tangents.Length}, " +
                $"min=({b.min.x:0.000},{b.min.y:0.000},{b.min.z:0.000}), max=({b.max.x:0.000},{b.max.y:0.000},{b.max.z:0.000}), center=({b.center.x:0.0000},{b.center.y:0.0000},{b.center.z:0.0000})");
            return found;
        }

        private static string ResolveBuildOutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; ++i)
            {
                if (string.Equals(args[i], "-buildOutput", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(args[i], "--output", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(args[i + 1]))
                        return Path.GetFullPath(args[i + 1]);
                }
            }
            return Path.GetFullPath(DefaultApkPath);
        }

        private static Material BuildLitPbrMaterial(
            string name,
            Color baseColor,
            Texture2D baseMap,
            Texture2D normalMap,
            float bumpScale,
            Texture2D metallicSmoothnessMap,
            Texture2D aoMap,
            float metallic,
            float smoothness,
            float aoStrength,
            Color emission)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("Missing shader: Universal Render Pipeline/Lit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", lit, mat =>
            {
                mat.SetFloat("_Surface", 0f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.SetColor("_BaseColor", baseColor);
                mat.SetTexture("_BaseMap", baseMap);

                if (normalMap != null)
                {
                    mat.SetTexture("_BumpMap", normalMap);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");
                }

                if (metallicSmoothnessMap != null)
                {
                    mat.SetTexture("_MetallicGlossMap", metallicSmoothnessMap);
                    if (mat.HasProperty("_SmoothnessTextureChannel"))
                        mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
                    mat.SetFloat("_Metallic", metallic);
                    mat.SetFloat("_Smoothness", smoothness);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                else
                {
                    mat.SetTexture("_MetallicGlossMap", null);
                    mat.SetFloat("_Metallic", metallic);
                    mat.SetFloat("_Smoothness", smoothness);
                    mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (aoMap != null)
                {
                    mat.SetTexture("_OcclusionMap", aoMap);
                    mat.SetFloat("_OcclusionStrength", aoStrength);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
                else
                {
                    mat.SetTexture("_OcclusionMap", null);
                    mat.DisableKeyword("_OCCLUSIONMAP");
                }

                ConfigureEmission(mat, emission);
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
        }

        private static Material BuildTransparentLitMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color emission,
            int renderQueue,
            CullMode cull,
            Texture2D baseMap = null,
            Texture2D normalMap = null,
            float bumpScale = 0.65f)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("Missing shader: Universal Render Pipeline/Lit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", lit, mat =>
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", (float)cull);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetColor("_BaseColor", baseColor);
                mat.SetTexture("_BaseMap", baseMap);
                if (normalMap != null)
                {
                    mat.SetTexture("_BumpMap", normalMap);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                ConfigureEmission(mat, emission);
                int queueOffset = Mathf.Clamp(renderQueue - (int)RenderQueue.Transparent, -50, 50);
                if (mat.HasProperty("_QueueOffset"))
                    mat.SetFloat("_QueueOffset", queueOffset);
                mat.renderQueue = renderQueue;
            });
        }

        private static Material BuildLitMaterial(string name, Color baseColor, float metallic, float smoothness, Color emission)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("Missing shader: Universal Render Pipeline/Lit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", lit, mat =>
            {
                mat.SetFloat("_Surface", 0f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                ConfigureEmission(mat, emission);
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
        }

        private static Material BuildLitTexturedMaterial(string name, Color baseColor, Texture2D map, float metallic, float smoothness, Color emission)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("Missing shader: Universal Render Pipeline/Lit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", lit, mat =>
            {
                mat.SetFloat("_Surface", 0f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", baseColor);
                if (map != null) mat.SetTexture("_BaseMap", map);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                ConfigureEmission(mat, emission);
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
        }

        private static Material BuildOpaqueUnlitMaterial(string name, Color color)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) throw new Exception("Missing shader: Universal Render Pipeline/Unlit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", unlit, mat =>
            {
                mat.SetFloat("_Surface", 0f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", color);
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
        }

        private static Material BuildOpaqueUnlitTexturedMaterial(string name, Color color, Texture2D map, CullMode cull = CullMode.Back)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) throw new Exception("Missing shader: Universal Render Pipeline/Unlit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", unlit, mat =>
            {
                mat.SetFloat("_Surface", 0f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetFloat("_Cull", (float)cull);
                mat.SetColor("_BaseColor", color);
                if (map != null) mat.SetTexture("_BaseMap", map);
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
        }

        private static Material BuildTransparentUnlitMaterial(string name, Color tint, Texture2D map, int renderQueue, CullMode cull)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) throw new Exception("Missing shader: Universal Render Pipeline/Unlit");
            return CreateOrUpdateMaterial($"{MaterialsDir}/{name}.mat", unlit, mat =>
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", (float)cull);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetColor("_BaseColor", tint);
                if (map != null) mat.SetTexture("_BaseMap", map);
                int queueOffset = Mathf.Clamp(renderQueue - (int)RenderQueue.Transparent, -50, 50);
                if (mat.HasProperty("_QueueOffset"))
                    mat.SetFloat("_QueueOffset", queueOffset);
                mat.renderQueue = renderQueue;
            });
        }

        private static void ConfigureEmission(Material mat, Color emission)
        {
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Shader shader, Action<Material> configure)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                configure(mat);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
                configure(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
