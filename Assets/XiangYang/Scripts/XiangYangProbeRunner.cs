using System;
using System.Collections;
using System.Globalization;
using ByteDance.PICO.SpatialAdapter;
using UnityEngine;
using XiangYang.Sim;
using XiangYang.Visual;

namespace XiangYang
{
    /// <summary>
    /// ADB Intent Probe Runner & Telemetry Emitter for 《向阳》(XiangYang / Sunroom) v2.0.0.
    /// Supports `--es xiangyang_mode <winter_noon|summer_noon|west_sunset|tabletop_shared|full_1to1|switch100|occlusion_3f|demo_timelapse|solstice_flip_once|demo_solstice_flip|demo_solstice_flip_shared|default|shot1_cover_sunset|shot2_shared_closeup|shot2_shared_3f|shot3_winter_noon|shot4_summer_noon|shot5_occlusion_3f|shot6_sofa_lifestyle>`.
    /// Emits single-line JSON events to Android logcat under tag "SpatialProbe" (app="xiangyang").
    /// </summary>
    public sealed class XiangYangProbeRunner : MonoBehaviour
    {
        private const string ProbeTag = "SpatialProbe";
        private const string AppId = "xiangyang";

        public XiangYangController controller;
        public SpatialCamera fullSpaceCamera;
        public SpatialCamera sharedSpaceCamera;

        private string _mode = "default";

        private void Start()
        {
            _mode = ReadLaunchMode();
            if (controller != null)
                controller.OnSpaceModeChanged += HandleSpaceModeChanged;

            StartCoroutine(RunProbeRoutine());
        }

        private void OnDestroy()
        {
            if (controller != null)
                controller.OnSpaceModeChanged -= HandleSpaceModeChanged;
        }

        private IEnumerator RunProbeRoutine()
        {
            while (controller == null || !controller.IsInitialized)
                yield return null;

            yield return new WaitForSeconds(0.35f);

            EmitBootTelemetry();

            string m = _mode.ToLowerInvariant();
            switch (m)
            {
                case "winter_noon":
                {
                    // Beijing · South · 22F Unobstructed · Dec 21 True Solar Noon (~12:12, alt ~26.7 deg)
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_winter_noon");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("winter_noon");
                    break;
                }

                case "summer_noon":
                {
                    // Beijing · South · 22F Unobstructed · Jun 21 True Solar Noon (~12:16, alt ~73.5 deg — ebbing tide!)
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DaySummerSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DaySummerSolstice, (float)noonH, sharedSpace: false, reason: "intent_summer_noon");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("summer_noon");
                    break;
                }

                case "west_sunset":
                {
                    // Beijing · West (270 deg) · 22F Unobstructed · Summer Solstice 17:30 -> dramatic amber West-Sun!
                    controller.ApplyScenario(0, 3, 2, XiangYangConstants.DaySummerSolstice, 17.50f, sharedSpace: false, reason: "intent_west_sunset");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("west_sunset");
                    break;
                }

                case "occlusion_3f":
                {
                    // Beijing · South · 3F Heavily Occluded (18F neighbor @ 25m) · Dec 21 Solar Noon
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 0, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_occlusion_3f");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("occlusion_3f");
                    break;
                }

                case "tabletop_shared":
                {
                    // Shared Space (Constrained Volume) Tabletop Cutaway Diorama + 3D Solar Path Arc!
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, 13.0f, sharedSpace: true, reason: "intent_tabletop_shared");
                    yield return new WaitForSeconds(0.55f);
                    EmitModeTelemetry("tabletop_shared");
                    break;
                }

                case "full_1to1":
                {
                    // Full Space (Unconstrained Stage) 1:1 Walk-In Sunlit Room!
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, 13.0f, sharedSpace: false, reason: "intent_full_1to1");
                    yield return new WaitForSeconds(0.55f);
                    EmitModeTelemetry("full_1to1");
                    break;
                }

                case "switch100":
                {
                    yield return StartCoroutine(RunSwitch100StressProbe());
                    break;
                }

                case "demo_timelapse":
                {
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, 12.2f, sharedSpace: false, reason: "intent_demo_timelapse");
                    controller.SetAutoPlay(true);
                    EmitModeTelemetry("demo_timelapse");
                    break;
                }

                case "solstice_flip_once":
                {
                    // Instant Winter Solstice Noon (4.38m) -> one-click ToggleSolsticeCompare() -> Summer Solstice Noon (0.69m + cyan 4.38m rail)
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_solstice_flip_once");
                    yield return new WaitForSeconds(0.70f);
                    PerformAndEmitSolsticeFlip("solstice_flip_once", 1);
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("solstice_flip_once");
                    break;
                }

                case "demo_solstice_flip":
                {
                    // Automated muted-emulator video capture choreography (Full Space 1:1):
                    // Holds Winter Noon 4.38m (2.4s) -> flips to Summer 0.69m w/ cyan 4.38m rail (2.8s) -> back to Winter (2.8s) -> Summer (2.8s)
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_demo_solstice_flip");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("demo_solstice_flip_start");
                    yield return new WaitForSeconds(2.00f);
                    for (int flipIdx = 1; flipIdx <= 3; ++flipIdx)
                    {
                        PerformAndEmitSolsticeFlip("demo_solstice_flip", flipIdx);
                        yield return new WaitForSeconds(2.80f);
                    }
                    EmitModeTelemetry("demo_solstice_flip_done");
                    break;
                }

                case "demo_solstice_flip_shared":
                {
                    // Automated muted-emulator video capture choreography (Shared Space Tabletop Diorama + 3D Solar Arcs):
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: true, reason: "intent_demo_solstice_flip_shared");
                    controller.ApplyCapturePoseOverrides(sharedRoomYawDeg: 6.0f);
                    yield return new WaitForSeconds(0.55f);
                    EmitModeTelemetry("demo_solstice_flip_shared_start");
                    yield return new WaitForSeconds(2.00f);
                    for (int flipIdx = 1; flipIdx <= 3; ++flipIdx)
                    {
                        PerformAndEmitSolsticeFlip("demo_solstice_flip_shared", flipIdx);
                        yield return new WaitForSeconds(2.80f);
                    }
                    EmitModeTelemetry("demo_solstice_flip_shared_done");
                    break;
                }

                // --- v2.0.0 Store Screenshot & Close-Up Capture Presets (6 distinct shots + 3F shared occlusion) ---
                case "shot1_cover_sunset":
                {
                    // Store Cover: Beijing West 22F Summer Solstice 17:30, amber beams + warm/cool split, HUD tucked cleanly aside
                    controller.ApplyScenario(0, 3, 2, XiangYangConstants.DaySummerSolstice, 17.50f, sharedSpace: false, reason: "intent_shot1_cover_sunset");
                    controller.ApplyCapturePoseOverrides(tuckHudForCover: true);
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("shot1_cover_sunset");
                    break;
                }

                case "shot2_shared_closeup":
                {
                    // Store Detail 1: Shared Space architectural diorama with gentle 6-deg architectural yaw (strictly inside SharedVolume!)
                    // Pair with pico-cli camera close-up + 20-deg orbit & -24-deg pitch so diorama fills 55-70% frame width!
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, 13.0f, sharedSpace: true, reason: "intent_shot2_shared_closeup");
                    controller.ApplyCapturePoseOverrides(sharedRoomYawDeg: 6.0f);
                    yield return new WaitForSeconds(0.55f);
                    EmitModeTelemetry("shot2_shared_closeup");
                    break;
                }

                case "shot2_shared_3f":
                {
                    // Shared Space 3F occlusion proof: orange sun direction ray terminates cleanly on opposite 18F facade!
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 0, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: true, reason: "intent_shot2_shared_3f");
                    controller.ApplyCapturePoseOverrides(sharedRoomYawDeg: 6.0f);
                    yield return new WaitForSeconds(0.55f);
                    EmitModeTelemetry("shot2_shared_3f");
                    break;
                }

                case "shot3_winter_noon":
                {
                    // Store Detail 2: Winter Solstice 4.38m deep sunlight reaching sofa + 0.81m coffee table shadow + brass ruler!
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_shot3_winter_noon");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("shot3_winter_noon");
                    break;
                }

                case "shot4_summer_noon":
                {
                    // Store Detail 3: Same-camera Summer Solstice 0.69m contrast + cyan 4.38m winter reference rail via genuine ToggleSolsticeCompare()!
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double winterNoonH, out _);
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)winterNoonH, sharedSpace: false, reason: "intent_shot4_summer_noon");
                    controller.ToggleSolsticeCompare();
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("shot4_summer_noon");
                    break;
                }

                case "shot5_occlusion_3f":
                {
                    // Store Detail 4: 3F opposite building occlusion + true split segmented daylight timeline (noon gap!)
                    SolarAstronomy.ComputeSolarNoon(39.9042, 116.4074, XiangYangConstants.DayWinterSolstice, out double noonH, out _);
                    controller.ApplyScenario(0, 0, 0, XiangYangConstants.DayWinterSolstice, (float)noonH, sharedSpace: false, reason: "intent_shot5_occlusion_3f");
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("shot5_occlusion_3f");
                    break;
                }

                case "shot6_sofa_lifestyle":
                {
                    // Store Detail 5: 1:1 human-scale afternoon lifestyle (oblique 14:30 shafts across sofa, plant, coffee table shadow & warm/cool walls)
                    controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, 14.50f, sharedSpace: false, reason: "intent_shot6_sofa_lifestyle");
                    controller.ApplyCapturePoseOverrides(tuckHudForCover: true);
                    yield return new WaitForSeconds(0.45f);
                    EmitModeTelemetry("shot6_sofa_lifestyle");
                    break;
                }

                default:
                {
                    EmitModeTelemetry("default");
                    break;
                }
            }
        }

        private IEnumerator RunSwitch100StressProbe()
        {
            int exceptions = 0;
            int completed = 0;
            int osWindowTransitions = 0;
            bool initialShared = controller.IsSharedSpace;
            float startUnscaled = Time.unscaledTime;

            // Execute 100 full state/layout/solar-arc/sun-patch/HUD transitions, pacing 10 real OS
            // SpatialCamera.OpenWindow() round-trips (5 Full->Shared + 5 Shared->Full) cleanly at 0.38s intervals
            // so Android ActivityManager destroys previous volume activities without accumulating zombie activities!
            for (int i = 0; i < 100; ++i)
            {
                bool doRealOsWindow = (i % 20 == 0) || (i % 20 == 1);
                try
                {
                    bool toggled = controller.ToggleSpaceMode("stress_switch100", bypassDebounce: true, invokeOsWindow: doRealOsWindow);
                    if (toggled)
                    {
                        completed++;
                        if (doRealOsWindow) osWindowTransitions++;
                    }
                }
                catch (Exception ex)
                {
                    exceptions++;
                    Debug.LogError($"[XiangYangProbeRunner] switch100 exception at iter {i}: {ex.Message}");
                }

                if (doRealOsWindow)
                    yield return new WaitForSeconds(0.38f);
                else if ((i + 1) % 10 == 0)
                    yield return null;
            }

            yield return new WaitForSeconds(0.30f);

            float durationSec = Time.unscaledTime - startUnscaled;
            bool restoredState = (controller.IsSharedSpace == initialShared);
            float expectedScale = initialShared ? XiangYangConstants.SharedRoomScale : XiangYangConstants.FullRoomScale;
            float actualScale = controller.roomRoot != null ? controller.roomRoot.localScale.x : -1f;
            bool scaleOk = Mathf.Abs(actualScale - expectedScale) < 0.001f;
            bool passed = completed == 100 && osWindowTransitions == 10 && exceptions == 0 && restoredState && scaleOk;

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"XIANGYANG_SWITCH100_RESULT\"," +
                $"\"togglesCompleted\":{completed},\"osWindowTransitions\":{osWindowTransitions},\"exceptions\":{exceptions}," +
                $"\"restoredState\":{BoolStr(restoredState)},\"finalShared\":{BoolStr(controller.IsSharedSpace)}," +
                $"\"finalRoomScale\":{Fmt(actualScale)},\"durationSec\":{Fmt(durationSec)}," +
                $"\"passed\":{BoolStr(passed)}}}");
        }

        private void EmitBootTelemetry()
        {
            SpatialCamera[] allCams = FindObjectsByType<SpatialCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int unconstrained = 0;
            int constrained = 0;
            for (int i = 0; i < allCams.Length; ++i)
            {
                if (allCams[i] == null || allCams[i].CurrentConfiguration == null) continue;
                if (allCams[i].CurrentConfiguration.mode == SpatialCamera.CameraMode.Unconstrained) unconstrained++;
                else if (allCams[i].CurrentConfiguration.mode == SpatialCamera.CameraMode.Constrained) constrained++;
            }

            bool dualReady = allCams.Length == 2 && unconstrained == 1 && constrained == 1;
            bool disclaimerOk = controller.txtDisclaimer != null &&
                controller.CurrentDisclaimerText == XiangYangConstants.ComplianceDisclaimer;

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"XIANGYANG_BOOT_OK\",\"mode\":\"{_mode}\"," +
                $"\"cameraCount\":{allCams.Length},\"unconstrainedCount\":{unconstrained},\"constrainedCount\":{constrained}," +
                $"\"dualSpaceReady\":{BoolStr(dualReady)},\"disclaimerPresent\":{BoolStr(disclaimerOk)}," +
                $"\"postLoadInstantiateCount\":{controller.PostLoadInstantiateCount},\"passed\":{BoolStr(dualReady && disclaimerOk)}}}");
        }

        private void PerformAndEmitSolsticeFlip(string modeName, int flipIndex)
        {
            int beforeDay = controller.DayOfYear;
            float beforeDepth = controller.CurrentPatch.floorMaxDepthMeters;
            double beforeTst = controller.CurrentSolar.trueSolarTimeMin;

            controller.ToggleSolsticeCompare();

            int afterDay = controller.DayOfYear;
            float afterDepth = controller.CurrentPatch.floorMaxDepthMeters;
            double afterTst = controller.CurrentSolar.trueSolarTimeMin;
            double tstDelta = Math.Abs(afterTst - beforeTst);
            float ratio = (beforeDepth > 0.05f && afterDepth > 0.05f)
                ? Mathf.Max(beforeDepth, afterDepth) / Mathf.Min(beforeDepth, afterDepth)
                : 0f;
            bool passed = beforeDay != afterDay && tstDelta < 0.15 && controller.HasReferenceDepth;

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"XIANGYANG_SOLSTICE_FLIPPED\",\"mode\":\"{modeName}\"," +
                $"\"flipIndex\":{flipIndex},\"beforeDay\":{beforeDay},\"afterDay\":{afterDay}," +
                $"\"beforeDepthM\":{Fmt(beforeDepth)},\"afterDepthM\":{Fmt(afterDepth)}," +
                $"\"refDepthM\":{Fmt(controller.ReferenceDepthMeters)},\"refTag\":\"{controller.ReferenceTermTag}\"," +
                $"\"tstBeforeMin\":{Fmt(beforeTst)},\"tstAfterMin\":{Fmt(afterTst)},\"tstDeltaMin\":{Fmt(tstDelta)}," +
                $"\"depthRatio\":{Fmt(ratio)},\"isSharedSpace\":{BoolStr(controller.IsSharedSpace)}," +
                $"\"passed\":{BoolStr(passed)}}}");
        }

        private void EmitModeTelemetry(string modeName)
        {
            SolarPosition sp = controller.CurrentSolar;
            SunPatchResult patch = controller.CurrentPatch;
            DailyDaylightMetrics daily = controller.CurrentDailyMetrics;
            SunlightBuyerReport buyer = controller.CurrentBuyerReport;
            controller.AuditHudTexts(out int hudTotal, out int hudNonEmpty, out int hudEmpty, out string hudJoined);

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"XIANGYANG_MODE_APPLIED\",\"mode\":\"{modeName}\"," +
                $"\"city\":\"{controller.CurrentCity.nameCn}\",\"orientation\":\"{controller.CurrentOrientation.nameCn}\"," +
                $"\"occlusion\":\"{controller.CurrentOcclusion.shortLabel}\",\"dayOfYear\":{controller.DayOfYear}," +
                $"\"beijingHour\":{Fmt(controller.BeijingHour)},\"trueSolarTimeMin\":{Fmt(sp.trueSolarTimeMin)}," +
                $"\"altitudeDeg\":{Fmt(sp.altitudeDeg)},\"azimuthDeg\":{Fmt(sp.azimuthDeg)}," +
                $"\"hasDirectSun\":{BoolStr(patch.hasDirectSun)}," +
                $"\"floorAreaSqm\":{Fmt(patch.floorAreaSqm)},\"floorMaxDepthM\":{Fmt(patch.floorMaxDepthMeters)}," +
                $"\"hasRefDepth\":{BoolStr(controller.HasReferenceDepth)},\"refDepthM\":{Fmt(controller.ReferenceDepthMeters)}," +
                $"\"buyerGrade\":\"{buyer.grade}\",\"buyerScore\":{buyer.score},\"westLoad\":\"{buyer.westSunLoad}\"," +
                $"\"activeSlabs\":{patch.activeSlabCount},\"activeBeams\":{patch.activeBeamRibbonCount}," +
                $"\"activeMotes\":{patch.activeDustMoteCount},\"hudTextsTotal\":{hudTotal},\"hudTextsEmpty\":{hudEmpty}," +
                $"\"sofaLit\":{BoolStr(patch.sofaLit)},\"isWestSunAlert\":{BoolStr(patch.isWestSunAlert)}," +
                $"\"dailySunHours\":{Fmt(daily.directSunHours)},\"dailySegments\":{daily.segmentCount}," +
                $"\"coffeeShadowActive\":{BoolStr(controller.CoffeeTableShadowPose.active)}," +
                $"\"deskShadowActive\":{BoolStr(controller.WorkDeskShadowPose.active)}," +
                $"\"isSharedSpace\":{BoolStr(controller.IsSharedSpace)}}}");

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"HUD_TEXT_AUDIT\",\"mode\":\"{modeName}\"," +
                $"\"total\":{hudTotal},\"nonEmpty\":{hudNonEmpty},\"empty\":{hudEmpty}," +
                $"\"passed\":{BoolStr(hudTotal >= 19 && hudEmpty == 0)},\"labels\":\"{hudJoined}\"}}");
        }

        private void HandleSpaceModeChanged(SpaceModeTelemetry t)
        {
            bool ok = t.isSharedSpace
                ? (t.cameraModeName == "Constrained" && !t.ceilingVisible && Mathf.Abs(t.roomScale - XiangYangConstants.SharedRoomScale) < 0.01f)
                : (t.cameraModeName == "Unconstrained" && t.ceilingVisible && Mathf.Abs(t.roomScale - XiangYangConstants.FullRoomScale) < 0.01f);

            EmitProbe(
                $"{{\"app\":\"{AppId}\",\"event\":\"SPACE_MODE_CHANGED\",\"mode\":\"{t.modeName}\"," +
                $"\"cameraMode\":\"{t.cameraModeName}\",\"activeCamera\":\"{t.activeCameraName}\"," +
                $"\"windowOpen\":{BoolStr(t.windowOpen)},\"roomScale\":{Fmt(t.roomScale)}," +
                $"\"ceilingVisible\":{BoolStr(t.ceilingVisible)}," +
                $"\"dimensions\":[{Fmt(t.dimensions.x)},{Fmt(t.dimensions.y)},{Fmt(t.dimensions.z)}]," +
                $"\"outputDimensions\":[{Fmt(t.outputDimensions.x)},{Fmt(t.outputDimensions.y)},{Fmt(t.outputDimensions.z)}]," +
                $"\"reason\":\"{t.reason}\",\"passed\":{BoolStr(ok)}}}");
        }

        private static string ReadLaunchMode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity?.Call<AndroidJavaObject>("getIntent"))
                {
                    if (intent != null)
                    {
                        string modeExtra = intent.Call<string>("getStringExtra", "xiangyang_mode");
                        if (!string.IsNullOrEmpty(modeExtra))
                            return modeExtra.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XiangYangProbeRunner] Intent read fallback: {ex.Message}");
            }
#endif
            return "default";
        }

        private static void EmitProbe(string json)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var androidLog = new AndroidJavaClass("android.util.Log"))
                {
                    androidLog.CallStatic<int>("i", ProbeTag, json);
                }
            }
            catch
            {
                Debug.Log($"[{ProbeTag}] {json}");
            }
#else
            Debug.Log($"[{ProbeTag}] {json}");
#endif
        }

        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string BoolStr(bool v) => v ? "true" : "false";
    }
}
