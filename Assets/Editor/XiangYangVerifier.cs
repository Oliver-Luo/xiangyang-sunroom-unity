using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ByteDance.PICO.SpatialAdapter;
using UnityEditor;
using UnityEngine;
using XiangYang.Sim;
using XiangYang.Visual;

namespace XiangYang.Editor
{
    /// <summary>
    /// Automated verification gates for 《向阳》(XiangYang / Sunroom):
    /// 1. Astronomical Numerical & Physical Occlusion Gate (Beijing/Shanghai Dec 21 noon, Urumqi solar noon CST,
    ///    Summer vs Winter ebbing tide floor depth, 3F vs 22F building occlusion, West-Sunset alert).
    /// 2. 100x Shared <-> Full Space Dual SpatialCamera Switch Stress Gate (0 exceptions, exact scale & mode restoration).
    /// 3. Zero-GC Scrubbing (365d x 12h = 4,380 evaluations = 0 B GC) & Asset / Compliance Budget Gate
    ///    (0 custom HLSL, <= 32 shared materials, 0 runtime Instantiate, 0 network APIs, disclaimer verified).
    /// </summary>
    public static class XiangYangVerifier
    {
        private const string MaterialsDir = "Assets/XiangYang/Generated/Materials";
        private const string XiangYangAssetsRoot = "Assets/XiangYang";

        public struct VerificationReport
        {
            public double beijingDec21NoonAltDeg;
            public double beijingDec21NoonHour;
            public double shanghaiDec21NoonAltDeg;
            public double shanghaiDec21NoonHour;
            public double urumqiDec21NoonHour;
            public double urumqiEquinoxNoonHour;
            public float winterFloorMaxDepthM;
            public float summerFloorMaxDepthM;
            public bool solsticeToggleVerified;
            public double solsticeToggleTstDeltaMin;
            public float area3FDec21NoonSqm;
            public float area22FDec21NoonSqm;
            public float dailyHours3FDec21;
            public float dailyHours22FDec21;
            public int dailySegments3FDec21;
            public int dailySegments22FDec21;
            public bool westSunsetAlertTriggered;
            public int switch100Completed;
            public int switch100Exceptions;
            public long scrub4380GcBytes;
            public long dragPathGcBytes;
            public int sharedVolumeOverflowCount;
            public int sharedMaterialCount;
            public int customShaderCount;
            public int materialCountDelta;
        }

        public static VerificationReport RunAllGates(XiangYangController controller)
        {
            var failures = new List<string>();
            var report = new VerificationReport();

            if (controller == null)
                throw new Exception("[XiangYangVerifier] Missing XiangYangController in active scene!");

            controller.InitializeForHeadlessVerification();

            // =========================================================================
            // GATE 1: Astronomical Numerical & Physical Occlusion Gate
            // =========================================================================
            var projector = new SunPatchProjector();
            CitySpec beijing = XiangYangCatalog.Cities[0];  // 39.9042N, 116.4074E
            CitySpec shanghai = XiangYangCatalog.Cities[1]; // 31.2304N, 121.4737E
            CitySpec urumqi = XiangYangCatalog.Cities[6];   // 43.8256N, 87.6168E
            OrientationSpec south = XiangYangCatalog.Orientations[0]; // 180 deg
            OrientationSpec west = XiangYangCatalog.Orientations[3];  // 270 deg
            OcclusionPreset occ3F = XiangYangCatalog.Occlusions[0];   // 3F (opp 18F @ 25m)
            OcclusionPreset occ22F = XiangYangCatalog.Occlusions[2];  // 22F (unobstructed)

            // 1a. Beijing Dec 21 solar noon altitude within 26.7 +/- 0.4 deg
            SolarAstronomy.ComputeSolarNoon(beijing.latDeg, beijing.lonDeg, XiangYangConstants.DayWinterSolstice,
                out report.beijingDec21NoonHour, out report.beijingDec21NoonAltDeg);
            if (Math.Abs(report.beijingDec21NoonAltDeg - 26.7) > 0.4)
            {
                failures.Add($"Beijing Dec 21 solar noon altitude out of range: got {report.beijingDec21NoonAltDeg:0.00} deg (expected 26.7 +/- 0.4 deg).");
            }

            // 1b. Shanghai Dec 21 solar noon altitude within 35.3 +/- 0.4 deg
            SolarAstronomy.ComputeSolarNoon(shanghai.latDeg, shanghai.lonDeg, XiangYangConstants.DayWinterSolstice,
                out report.shanghaiDec21NoonHour, out report.shanghaiDec21NoonAltDeg);
            if (Math.Abs(report.shanghaiDec21NoonAltDeg - 35.3) > 0.4)
            {
                failures.Add($"Shanghai Dec 21 solar noon altitude out of range: got {report.shanghaiDec21NoonAltDeg:0.00} deg (expected 35.3 +/- 0.4 deg).");
            }

            // 1c. Urumqi solar noon Beijing time within 14:10 +/- 8 min (14.1667 +/- 0.1333h)
            SolarAstronomy.ComputeSolarNoon(urumqi.latDeg, urumqi.lonDeg, XiangYangConstants.DayWinterSolstice,
                out report.urumqiDec21NoonHour, out _);
            SolarAstronomy.ComputeSolarNoon(urumqi.latDeg, urumqi.lonDeg, XiangYangConstants.DaySpringEquinox,
                out report.urumqiEquinoxNoonHour, out _);

            double targetUrumqiNoonH = 14.0 + 10.0 / 60.0; // 14:10
            double tolHours = 8.0 / 60.0;                 // +/- 8 min
            if (Math.Abs(report.urumqiDec21NoonHour - targetUrumqiNoonH) > tolHours)
            {
                failures.Add($"Urumqi Dec 21 solar noon CST out of range: got {FormatHHMM(report.urumqiDec21NoonHour)} (expected 14:10 +/- 8 min).");
            }

            // 1d. Ebbing Tide Gate: Summer Solstice floor max depth < Winter Solstice floor max depth (Beijing South 22F)
            SolarPosition bjWinterNoon = SolarAstronomy.ComputeSolarPosition(
                beijing.latDeg, beijing.lonDeg, XiangYangConstants.DayWinterSolstice, report.beijingDec21NoonHour);
            projector.Project(bjWinterNoon, south.azimuthDeg, occ22F, writeMeshBuffers: false, out SunPatchResult winterRes);

            SolarAstronomy.ComputeSolarNoon(beijing.latDeg, beijing.lonDeg, XiangYangConstants.DaySummerSolstice,
                out double bjSummerNoonH, out double bjSummerNoonAlt);
            SolarPosition bjSummerNoon = SolarAstronomy.ComputeSolarPosition(
                beijing.latDeg, beijing.lonDeg, XiangYangConstants.DaySummerSolstice, bjSummerNoonH);
            projector.Project(bjSummerNoon, south.azimuthDeg, occ22F, writeMeshBuffers: false, out SunPatchResult summerRes);

            report.winterFloorMaxDepthM = winterRes.floorMaxDepthMeters;
            report.summerFloorMaxDepthM = summerRes.floorMaxDepthMeters;

            if (!winterRes.hasDirectSun || !summerRes.hasDirectSun || !(report.summerFloorMaxDepthM < report.winterFloorMaxDepthM))
            {
                failures.Add($"Ebbing tide check FAILED: summerDepth={report.summerFloorMaxDepthM:0.00}m must be < winterDepth={report.winterFloorMaxDepthM:0.00}m (summerAlt={bjSummerNoonAlt:0.0} deg).");
            }

            // 1e. Opposite Building Occlusion Gate: 3F direct sunlight area < 22F direct sunlight area (and daily hours!)
            projector.Project(bjWinterNoon, south.azimuthDeg, occ3F, writeMeshBuffers: false, out SunPatchResult occ3FRes);
            DailyDaylightMetrics daily3F = projector.ComputeDailyMetrics(beijing, south, occ3F, XiangYangConstants.DayWinterSolstice);
            DailyDaylightMetrics daily22F = projector.ComputeDailyMetrics(beijing, south, occ22F, XiangYangConstants.DayWinterSolstice);

            report.area3FDec21NoonSqm = occ3FRes.floorAreaSqm;
            report.area22FDec21NoonSqm = winterRes.floorAreaSqm;
            report.dailyHours3FDec21 = daily3F.directSunHours;
            report.dailyHours22FDec21 = daily22F.directSunHours;
            report.dailySegments3FDec21 = daily3F.segmentCount;
            report.dailySegments22FDec21 = daily22F.segmentCount;

            if (!(report.area3FDec21NoonSqm < report.area22FDec21NoonSqm) || !(report.dailyHours3FDec21 < report.dailyHours22FDec21))
            {
                failures.Add($"Occlusion check FAILED: 3F area={report.area3FDec21NoonSqm:0.00}m2 ({report.dailyHours3FDec21:0.0}h) must be < 22F area={report.area22FDec21NoonSqm:0.00}m2 ({report.dailyHours22FDec21:0.0}h).");
            }
            // Segmented Daylight Bar Gate: 3F MUST split into 2 intervals (morning + afternoon with noon gap), 22F MUST be 1 continuous bar!
            if (daily3F.segmentCount != 2 || daily22F.segmentCount != 1)
            {
                failures.Add($"Segmented Daylight Bar Gate FAILED: 3F segments={daily3F.segmentCount} (expected 2), 22F segments={daily22F.segmentCount} (expected 1).");
            }
            else
            {
                daily3F.GetSegment(0, out float s0a, out float s0b);
                daily3F.GetSegment(1, out float s1a, out float s1b);
                if (!(s0b < 11.0f && s1a > 13.5f))
                {
                    failures.Add($"3F noon occlusion gap check FAILED: seg0=[{s0a:0.00},{s0b:0.00}], seg1=[{s1a:0.00},{s1b:0.00}].");
                }
            }

            // 1f. West-Sun Alert Gate: Beijing West-facing 17:30 on Summer Solstice triggers West-Sun alert
            SolarPosition westSun = SolarAstronomy.ComputeSolarPosition(
                beijing.latDeg, beijing.lonDeg, XiangYangConstants.DaySummerSolstice, 17.50);
            projector.Project(westSun, west.azimuthDeg, occ22F, writeMeshBuffers: true, out SunPatchResult westRes);
            report.westSunsetAlertTriggered = westRes.hasDirectSun && westRes.isWestSunAlert;
            if (!report.westSunsetAlertTriggered)
            {
                failures.Add($"West-sunset check FAILED: hasDirectSun={westRes.hasDirectSun}, isWestSunAlert={westRes.isWestSunAlert}, alt={westSun.altitudeDeg:0.0}, az={westSun.azimuthDeg:0.0}.");
            }

            // 1g. Transform-Driven 3-Pane Sun Slabs, Volumetric Sunbeams, Refined Dust Motes & Moving Coffee-Table Shadow Gate
            projector.Project(bjWinterNoon, south.azimuthDeg, occ22F, writeMeshBuffers: true, out SunPatchResult winterVisRes);
            bool winterCoffeeShadowOk = projector.CoffeeTableShadowPose.active;
            projector.Project(bjSummerNoon, south.azimuthDeg, occ22F, writeMeshBuffers: true, out SunPatchResult summerVisRes);
            bool summerCoffeeShadowOk = !projector.CoffeeTableShadowPose.active;
            projector.Project(bjWinterNoon, south.azimuthDeg, occ3F, writeMeshBuffers: true, out SunPatchResult occ3FVisRes);
            bool occ3FCoffeeShadowOk = !projector.CoffeeTableShadowPose.active;

            if (winterVisRes.activeSlabCount < 3 || winterVisRes.activeBeamRibbonCount < 9 || winterVisRes.activeDustMoteCount != XiangYangConstants.ActiveDustMoteCountTarget || !winterCoffeeShadowOk)
                failures.Add($"Winter Transform-driven visuals FAILED: slabs={winterVisRes.activeSlabCount}, beams={winterVisRes.activeBeamRibbonCount}, motes={winterVisRes.activeDustMoteCount}, tableShadow={winterCoffeeShadowOk}.");
            if (summerVisRes.activeSlabCount < 3 || summerVisRes.activeBeamRibbonCount < 6 || summerVisRes.activeDustMoteCount != XiangYangConstants.ActiveDustMoteCountTarget || !summerCoffeeShadowOk)
                failures.Add($"Summer Transform-driven visuals FAILED: slabs={summerVisRes.activeSlabCount}, beams={summerVisRes.activeBeamRibbonCount}, motes={summerVisRes.activeDustMoteCount}, tableShadowHidden={summerCoffeeShadowOk}.");
            if (westRes.activeSlabCount < 3 || westRes.activeBeamRibbonCount < 9)
                failures.Add($"West-Sunset Transform-driven visuals FAILED: slabs={westRes.activeSlabCount}, beams={westRes.activeBeamRibbonCount}.");
            if (occ3FVisRes.activeSlabCount != 0 || occ3FVisRes.activeBeamRibbonCount != 0 || occ3FVisRes.activeDustMoteCount != 0 || !occ3FCoffeeShadowOk)
                failures.Add($"3F Occlusion zero-sun visual gate FAILED: slabs={occ3FVisRes.activeSlabCount}, beams={occ3FVisRes.activeBeamRibbonCount}, motes={occ3FVisRes.activeDustMoteCount}.");

            // 1h. Directional Wall Shading (Winter vs Summer contrast) & Full-Space Hidden Solar Arc Tubes Gate
            controller.ApplyScenario(0, 0, 2, XiangYangConstants.DayWinterSolstice, (float)report.beijingDec21NoonHour, sharedSpace: false, reason: "verify_winter_mood");
            if (controller.wallLeftRenderer != null && controller.wallLeftRenderer.sharedMaterial != controller.matWallSunlit)
                failures.Add("Directional Wall Mood FAILED: Winter Noon WallLeft should be MatWallSunlit.");
            if (controller.ceilingRenderer != null && controller.ceilingRenderer.sharedMaterial != controller.matWallSunlit)
                failures.Add("Directional Wall Mood FAILED: Winter Noon Ceiling should be MatWallSunlit (warm deep-sun bounce).");
            if (controller.windowWallRenderers != null && controller.windowWallRenderers.Length > 0 && controller.windowWallRenderers[0].sharedMaterial != controller.matWallShade)
                failures.Add("Directional Wall Mood FAILED: WindowWall should remain backlit MatWallShade.");
            if (controller.winterArcSegments != null)
            {
                for (int i = 0; i < controller.winterArcSegments.Length; ++i)
                {
                    if (controller.winterArcSegments[i] != null && controller.winterArcSegments[i].localScale.sqrMagnitude > 1e-6f)
                    {
                        failures.Add("Full Space Solar Arc Hide Gate FAILED: solar arc segment still visible in Full Space!");
                        break;
                    }
                }
            }

            controller.ApplyScenario(0, 0, 2, XiangYangConstants.DaySummerSolstice, (float)bjSummerNoonH, sharedSpace: false, reason: "verify_summer_mood");
            if (controller.wallLeftRenderer != null && controller.wallLeftRenderer.sharedMaterial != controller.matWallShade)
                failures.Add("Directional Wall Mood FAILED: Summer Noon (0.69m) WallLeft should be cool MatWallShade for strong winter-vs-summer contrast.");
            if (controller.ceilingRenderer != null && controller.ceilingRenderer.sharedMaterial != controller.matWallShade)
                failures.Add("Directional Wall Mood FAILED: Summer Noon (0.69m) Ceiling should be cool MatWallShade.");

            // 1i. One-Click Solstice Toggle (冬夏瞬切) Gate:
            // Non-solstice (Spring Equinox noon) -> Tap 1 snaps to Winter Solstice (4.38m, preserving TST & saving Spring ref)
            // -> Tap 2 flips to Summer Solstice (0.69m, preserving TST, cyan ref holds 4.38m + active ref span)
            // -> Tap 3 flips back to Winter Solstice (4.38m, cyan ref holds 0.69m)
            SolarAstronomy.ComputeSolarNoon(beijing.latDeg, beijing.lonDeg, XiangYangConstants.DaySpringEquinox, out double bjSpringNoonH, out _);
            controller.ApplyScenario(0, 0, 2, XiangYangConstants.DaySpringEquinox, (float)bjSpringNoonH, sharedSpace: false, reason: "verify_solstice_toggle");
            double tstBefore = controller.CurrentSolar.trueSolarTimeMin;
            float springDepth = controller.CurrentPatch.floorMaxDepthMeters;

            controller.ToggleSolsticeCompare(); // Tap 1: Spring -> Winter Solstice
            bool tap1Ok = controller.DayOfYear == XiangYangConstants.DayWinterSolstice
                && controller.CityIndex == 0 && controller.OrientationIndex == 0 && controller.OcclusionIndex == 2 && !controller.IsSharedSpace
                && Math.Abs(controller.CurrentSolar.trueSolarTimeMin - tstBefore) < 0.05
                && controller.HasReferenceDepth && Math.Abs(controller.ReferenceDepthMeters - springDepth) < 0.05f
                && controller.CurrentPatch.floorMaxDepthMeters >= 4.35f;

            controller.ToggleSolsticeCompare(); // Tap 2: Winter (4.38m) -> Summer (0.69m)
            double tstDeltaSummer = Math.Abs(controller.CurrentSolar.trueSolarTimeMin - tstBefore);
            bool refSpanVisible = controller.depthRulerRefSpanTr != null && controller.depthRulerRefSpanTr.localScale.z > 3.0f;
            bool tap2Ok = controller.DayOfYear == XiangYangConstants.DaySummerSolstice
                && controller.CityIndex == 0 && controller.OrientationIndex == 0 && controller.OcclusionIndex == 2 && !controller.IsSharedSpace
                && tstDeltaSummer < 0.05
                && controller.HasReferenceDepth && controller.ReferenceDepthMeters >= 4.35f
                && controller.ReferenceTermTag == "冬至"
                && controller.CurrentPatch.floorMaxDepthMeters > 0.65f && controller.CurrentPatch.floorMaxDepthMeters < 0.73f
                && refSpanVisible;

            controller.ToggleSolsticeCompare(); // Tap 3: Summer (0.69m) -> Winter (4.38m)
            double tstDeltaWinter = Math.Abs(controller.CurrentSolar.trueSolarTimeMin - tstBefore);
            bool tap3Ok = controller.DayOfYear == XiangYangConstants.DayWinterSolstice
                && tstDeltaWinter < 0.05
                && controller.HasReferenceDepth && controller.ReferenceDepthMeters > 0.65f && controller.ReferenceDepthMeters < 0.73f
                && controller.ReferenceTermTag == "夏至"
                && controller.CurrentPatch.floorMaxDepthMeters >= 4.35f;

            report.solsticeToggleTstDeltaMin = Math.Max(tstDeltaSummer, tstDeltaWinter);
            report.solsticeToggleVerified = tap1Ok && tap2Ok && tap3Ok;
            if (!report.solsticeToggleVerified)
            {
                failures.Add($"One-Click Solstice Toggle Gate FAILED: tap1Ok={tap1Ok}, tap2Ok={tap2Ok} (refSpan={refSpanVisible}), tap3Ok={tap3Ok}, tstDelta={report.solsticeToggleTstDeltaMin:0.000} min.");
            }

            controller.InitializeForHeadlessVerification();

            // 1j. Buyer Sunlight Rating Plaque Gate (S on Beijing South 22F, < S with split gap on 3F, High west-sun on West 22F)
            SunlightBuyerReport repSouth22F = controller.CurrentBuyerReport;
            bool south22FOk = repSouth22F.grade == DaylightGrade.S
                && repSouth22F.westSunLoad == WestSunLoadLevel.Low
                && repSouth22F.hasQuiltWindow
                && repSouth22F.winterDirectHours >= 8.0f;

            controller.ApplyScenario(0, 0, 0, XiangYangConstants.DayWinterSolstice, (float)report.beijingDec21NoonHour, sharedSpace: false, reason: "verify_buyer_3f");
            SunlightBuyerReport repSouth3F = controller.CurrentBuyerReport;
            bool south3FOk = repSouth3F.grade < DaylightGrade.S && repSouth3F.winterSegmentCount == 2;

            controller.ApplyScenario(0, 3, 2, XiangYangConstants.DaySummerSolstice, 17.50f, sharedSpace: false, reason: "verify_buyer_west");
            SunlightBuyerReport repWest22F = controller.CurrentBuyerReport;
            bool west22FOk = repWest22F.westSunLoad == WestSunLoadLevel.High && repWest22F.grade < DaylightGrade.S;

            if (!south22FOk || !south3FOk || !west22FOk)
            {
                failures.Add(
                    $"Buyer Daylight Rating Gate FAILED: S22F=({repSouth22F.grade},{repSouth22F.score},{repSouth22F.westSunLoad}), " +
                    $"S3F=({repSouth3F.grade},{repSouth3F.score},segs={repSouth3F.winterSegmentCount}), " +
                    $"W22F=({repWest22F.grade},{repWest22F.score},west={repWest22F.westSunLoad}/{repWest22F.summerWestHours:0.0}h).");
            }

            controller.InitializeForHeadlessVerification();

            if (controller.skyBackdropRenderers == null || controller.skyBackdropRenderers.Length != 4)
                failures.Add($"4-panel centered-box ExteriorSkyBackdrop missing! count={controller.skyBackdropRenderers?.Length ?? 0}.");
            controller.AuditHudTexts(out int hudTotal, out int hudNonEmpty, out int hudEmpty, out _);
            if (hudTotal < 19 || hudEmpty != 0)
                failures.Add($"HUD + Wall Rating Plaque NativeText audit FAILED: total={hudTotal}, nonEmpty={hudNonEmpty}, empty={hudEmpty}.");

            // =========================================================================
            // GATE 2: 100x Shared <-> Full Space Dual SpatialCamera Switch Stress Gate
            // =========================================================================
            if (controller.fullSpaceCamera == null || controller.sharedSpaceCamera == null)
            {
                failures.Add("Dual SpatialCamera references missing on XiangYangController.");
            }
            else
            {
                // Verify exact 1:1 uniform aspect ratio on Shared Volume camera (zero stretching!)
                Vector3 dims = controller.sharedSpaceCamera.Dimensions;
                Vector3 outDims = controller.sharedSpaceCamera.OutputConfiguration != null
                    ? controller.sharedSpaceCamera.OutputConfiguration.outputDimensions
                    : Vector3.zero;
                float rx = outDims.x / Mathf.Max(0.001f, dims.x);
                float ry = outDims.y / Mathf.Max(0.001f, dims.y);
                float rz = outDims.z / Mathf.Max(0.001f, dims.z);
                if (Mathf.Abs(rx - ry) > 0.001f || Mathf.Abs(rx - rz) > 0.001f)
                {
                    failures.Add($"Shared Space Volume aspect ratio mismatch! ratios=({rx:0.000}, {ry:0.000}, {rz:0.000}).");
                }
            }

            bool initialShared = controller.IsSharedSpace;
            int completedToggles = 0;
            int toggleExceptions = 0;
            for (int i = 0; i < 100; ++i)
            {
                try
                {
                    bool ok = controller.ToggleSpaceMode("verify_switch100", bypassDebounce: true);
                    if (!ok)
                        failures.Add($"ToggleSpaceMode returned false at iteration {i}.");
                    else
                        completedToggles++;

                    bool expectShared = ((i % 2) == 0) ? !initialShared : initialShared;
                    float expectedScale = expectShared ? XiangYangConstants.SharedRoomScale : XiangYangConstants.FullRoomScale;
                    bool expectedCeiling = !expectShared;
                    SpatialCamera expectedCam = expectShared ? controller.sharedSpaceCamera : controller.fullSpaceCamera;

                    if (controller.IsSharedSpace != expectShared)
                        failures.Add($"Switch100 iter {i}: IsSharedSpace mismatch.");
                    if (controller.ActiveSpaceCamera != expectedCam)
                        failures.Add($"Switch100 iter {i}: ActiveSpaceCamera mismatch.");
                    if (controller.roomRoot == null || Mathf.Abs(controller.roomRoot.localScale.x - expectedScale) > 0.0005f)
                        failures.Add($"Switch100 iter {i}: RoomRoot scale mismatch (expected {expectedScale}).");
                    if (controller.ceilingAndBackWallRoot == null || controller.ceilingAndBackWallRoot.activeSelf != expectedCeiling)
                        failures.Add($"Switch100 iter {i}: Ceiling/BackWall cutaway visibility mismatch.");
                }
                catch (Exception ex)
                {
                    toggleExceptions++;
                    failures.Add($"Switch100 exception at iter {i}: {ex.Message}");
                }
            }

            report.switch100Completed = completedToggles;
            report.switch100Exceptions = toggleExceptions;
            if (completedToggles != 100 || toggleExceptions != 0 || controller.IsSharedSpace != initialShared)
            {
                failures.Add($"Switch100 summary FAILED: completed={completedToggles}, exceptions={toggleExceptions}, restored={controller.IsSharedSpace == initialShared}.");
            }

            // =========================================================================
            // GATE 2B: Strict Shared Volume Bounding-Box Gate (3F / 10F / 22F + 6-deg closeup)
            // =========================================================================
            Vector3 volHalf = XiangYangConstants.SharedVolumeDimensions * 0.5f;
            Vector3 volMin = XiangYangConstants.SharedVolumeCenter - volHalf - Vector3.one * 0.005f;
            Vector3 volMax = XiangYangConstants.SharedVolumeCenter + volHalf + Vector3.one * 0.005f;
            int sharedOverflows = 0;

            for (int occIdx = 0; occIdx < XiangYangCatalog.Occlusions.Length; ++occIdx)
            {
                controller.ApplyScenario(0, 0, occIdx, XiangYangConstants.DayWinterSolstice, (float)report.beijingDec21NoonHour, sharedSpace: true, reason: "verify_shared_bounds");
                if (controller.dioramaSectionCapsRoot == null || !controller.dioramaSectionCapsRoot.activeSelf)
                    failures.Add($"Shared Space DioramaSectionCaps not active on occ={occIdx}.");
                if (controller.exteriorCourtyardStripGo != null && controller.exteriorCourtyardStripGo.activeSelf)
                    failures.Add($"Shared Space ExteriorCourtyardStrip must be hidden on occ={occIdx}.");

                sharedOverflows += AuditRootBoundsInsideSharedVolume(controller.roomRoot, volMin, volMax, $"occ={occIdx}_yaw0", failures);
                sharedOverflows += AuditRootBoundsInsideSharedVolume(controller.hudRoot, volMin, volMax, $"occ={occIdx}_hud", failures);

                // Also verify gentle 6-deg closeup yaw preset stays strictly inside SharedVolume!
                controller.ApplyCapturePoseOverrides(sharedRoomYawDeg: 6.0f);
                sharedOverflows += AuditRootBoundsInsideSharedVolume(controller.roomRoot, volMin, volMax, $"occ={occIdx}_yaw6", failures);
            }
            report.sharedVolumeOverflowCount = sharedOverflows;
            controller.InitializeForHeadlessVerification();

            // =========================================================================
            // GATE 3: Zero-GC 365-Day x 12-Hour Scrub Loop & Asset/Compliance Gate
            // =========================================================================
            int matCountBefore = Resources.FindObjectsOfTypeAll<Material>().Length;

            // Warm-up passes so JIT/internal Unity mesh buffers are settled before measuring allocations
            for (int w = 0; w < 10; ++w)
                controller.ApplyScrubGeometryZeroGC(1 + w * 30, 7.0f + w, syncMeshToBackend: false);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            int gen0Before = GC.CollectionCount(0);
            long allocBefore = GC.GetTotalMemory(false);
            for (int day = 1; day <= 365; ++day)
            {
                for (int h = 0; h < 12; ++h)
                {
                    controller.ApplyScrubGeometryZeroGC(day, 7.0f + h, syncMeshToBackend: false);
                }
            }
            long allocAfter = GC.GetTotalMemory(false);
            int gen0After = GC.CollectionCount(0);
            report.scrub4380GcBytes = Math.Max(0L, allocAfter - allocBefore);

            // Gate 3B: Full Continuous Drag Path Zero-GC Gate (BeginScrubDrag -> SetDayOfYear + SetBeijingHour -> EndScrubDrag)
            controller.BeginScrubDrag();
            for (int w = 0; w < 5; ++w)
            {
                controller.SetDayOfYear(1 + w * 70);
                controller.SetBeijingHour(8.0f + w * 2.0f);
            }
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            int dragGen0Before = GC.CollectionCount(0);
            long dragAllocBefore = GC.GetTotalMemory(false);
            for (int day = 1; day <= 365; day += 3)
            {
                controller.SetDayOfYear(day);
                for (int h = 0; h < 6; ++h)
                    controller.SetBeijingHour(7.0f + h * 2.0f);
            }
            long dragAllocAfter = GC.GetTotalMemory(false);
            int dragGen0After = GC.CollectionCount(0);
            controller.EndScrubDrag();
            report.dragPathGcBytes = Math.Max(0L, dragAllocAfter - dragAllocBefore);

            // Restore default hero pose on scene meshes after scrub stress!
            controller.InitializeForHeadlessVerification();

            int matCountAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            report.materialCountDelta = matCountAfter - matCountBefore;

            if (report.scrub4380GcBytes != 0L || gen0After != gen0Before)
            {
                failures.Add($"Zero-GC Scrub Gate FAILED: 365d x 12h (4,380 evals) allocated {report.scrub4380GcBytes} bytes, gen0Delta={gen0After - gen0Before} (must be 0 B!).");
            }
            if (report.dragPathGcBytes != 0L || dragGen0After != dragGen0Before)
            {
                failures.Add($"Zero-GC Full Drag Path Gate FAILED: SetDayOfYear+SetBeijingHour continuous drag allocated {report.dragPathGcBytes} bytes, gen0Delta={dragGen0After - dragGen0Before} (must be 0 B!).");
            }
            if (report.materialCountDelta != 0)
            {
                failures.Add($"Shared Material Clone Gate FAILED: materialCountDelta={report.materialCountDelta} (must be 0!).");
            }
            if (controller.PostLoadInstantiateCount != 0)
            {
                failures.Add($"Runtime Instantiate Gate FAILED: PostLoadInstantiateCount={controller.PostLoadInstantiateCount} (must be 0!).");
            }

            // Shared materials count <= 32
            string[] matFiles = Directory.Exists(MaterialsDir)
                ? Directory.GetFiles(MaterialsDir, "*.mat", SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();
            report.sharedMaterialCount = matFiles.Length;
            if (report.sharedMaterialCount == 0 || report.sharedMaterialCount > XiangYangConstants.MaxSharedMaterials)
            {
                failures.Add($"Shared material budget FAILED: {report.sharedMaterialCount} materials (must be 1..{XiangYangConstants.MaxSharedMaterials}).");
            }

            // 0 custom HLSL / .shader / .shadergraph files under Assets/XiangYang
            int customShaders = 0;
            if (Directory.Exists(XiangYangAssetsRoot))
            {
                customShaders += Directory.GetFiles(XiangYangAssetsRoot, "*.shader", SearchOption.AllDirectories).Length;
                customShaders += Directory.GetFiles(XiangYangAssetsRoot, "*.hlsl", SearchOption.AllDirectories).Length;
                customShaders += Directory.GetFiles(XiangYangAssetsRoot, "*.shadergraph", SearchOption.AllDirectories).Length;
            }
            report.customShaderCount = customShaders;
            if (customShaders != 0)
            {
                failures.Add($"Custom shader budget FAILED: found {customShaders} custom shader/HLSL files (must be 0!).");
            }

            // Verify compliance disclaimer text & zero network API usage in runtime scripts
            string serializedDisclaimer = null;
            if (controller.txtDisclaimer != null)
            {
                var soDisc = new SerializedObject(controller.txtDisclaimer);
                var propText = soDisc.FindProperty("_text");
                if (propText != null) serializedDisclaimer = propText.stringValue;
            }
            if (controller.txtDisclaimer == null ||
                controller.CurrentDisclaimerText != XiangYangConstants.ComplianceDisclaimer ||
                serializedDisclaimer != XiangYangConstants.ComplianceDisclaimer)
            {
                failures.Add($"Compliance disclaimer NativeText mismatch! runtime='{controller.CurrentDisclaimerText}', serialized='{serializedDisclaimer}'");
            }

            string scriptsDir = $"{XiangYangAssetsRoot}/Scripts";
            if (Directory.Exists(scriptsDir))
            {
                string[] bannedTokens = { "UnityWebRequest", "HttpClient", "WebClient", "System.Net.Sockets" };
                foreach (string cs in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories))
                {
                    string src = File.ReadAllText(cs);
                    foreach (string token in bannedTokens)
                    {
                        if (src.Contains(token))
                            failures.Add($"Compliance network ban violated in {cs}: contains '{token}'.");
                    }
                }
            }

            if (failures.Count > 0)
            {
                throw new Exception($"[XiangYangVerifier] FAILED ({failures.Count} issues):\n - " + string.Join("\n - ", failures));
            }

            Debug.Log(
                $"[XiangYangVerifier] ALL GATES PASSED!\n" +
                $"  * Beijing Dec 21 Solar Noon : {report.beijingDec21NoonAltDeg.ToString("0.00", CultureInfo.InvariantCulture)} deg @ {FormatHHMM(report.beijingDec21NoonHour)} CST (gate 26.7 +/- 0.4)\n" +
                $"  * Shanghai Dec 21 Solar Noon: {report.shanghaiDec21NoonAltDeg.ToString("0.00", CultureInfo.InvariantCulture)} deg @ {FormatHHMM(report.shanghaiDec21NoonHour)} CST (gate 35.3 +/- 0.4)\n" +
                $"  * Urumqi Dec 21 Solar Noon  : {FormatHHMM(report.urumqiDec21NoonHour)} CST (Equinox: {FormatHHMM(report.urumqiEquinoxNoonHour)} CST; gate 14:10 +/- 8m)\n" +
                $"  * Ebbing Tide Floor Depth   : Summer {report.summerFloorMaxDepthM.ToString("0.00", CultureInfo.InvariantCulture)}m < Winter {report.winterFloorMaxDepthM.ToString("0.00", CultureInfo.InvariantCulture)}m\n" +
                $"  * Solstice Toggle Compare   : passed={report.solsticeToggleVerified}, maxTstDelta={report.solsticeToggleTstDeltaMin.ToString("0.000", CultureInfo.InvariantCulture)} min\n" +
                $"  * Opposite Building 3F vs22F: 3F={report.area3FDec21NoonSqm.ToString("0.00", CultureInfo.InvariantCulture)}m2 ({report.dailyHours3FDec21.ToString("0.0", CultureInfo.InvariantCulture)}h, {report.dailySegments3FDec21} segs) < 22F={report.area22FDec21NoonSqm.ToString("0.00", CultureInfo.InvariantCulture)}m2 ({report.dailyHours22FDec21.ToString("0.0", CultureInfo.InvariantCulture)}h, {report.dailySegments22FDec21} seg)\n" +
                $"  * West-Sunset Alert         : {report.westSunsetAlertTriggered}\n" +
                $"  * Switch100 Stress Gate     : {report.switch100Completed}/100 toggles, {report.switch100Exceptions} exceptions, restored cleanly\n" +
                $"  * Shared Volume Bounds Gate : {report.sharedVolumeOverflowCount} overflows across 3F/10F/22F + 6-deg closeup\n" +
                $"  * Zero-GC Scrub (4,380 eval): {report.scrub4380GcBytes} B geometry, {report.dragPathGcBytes} B full drag path, matDelta={report.materialCountDelta}\n" +
                $"  * Asset Budgets             : {report.sharedMaterialCount}/{XiangYangConstants.MaxSharedMaterials} shared materials, {report.customShaderCount} custom HLSL, 0 runtime Instantiate");

            return report;
        }

        private static int AuditRootBoundsInsideSharedVolume(Transform root, Vector3 volMin, Vector3 volMax, string label, List<string> failures)
        {
            if (root == null) return 0;
            int overflows = 0;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(includeInactive: false);
            for (int i = 0; i < renderers.Length; ++i)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.enabled) continue;
                if (mr.transform.lossyScale.sqrMagnitude < 1e-7f) continue;

                Bounds b = mr.bounds;
                bool outX = b.min.x < volMin.x || b.max.x > volMax.x;
                bool outY = b.min.y < volMin.y || b.max.y > volMax.y;
                bool outZ = b.min.z < volMin.z || b.max.z > volMax.z;
                if (outX || outY || outZ)
                {
                    overflows++;
                    failures.Add(
                        $"SharedVolume bounds overflow ({label}) on '{mr.gameObject.name}': " +
                        $"bounds=[({b.min.x:0.000},{b.min.y:0.000},{b.min.z:0.000})..({b.max.x:0.000},{b.max.y:0.000},{b.max.z:0.000})], " +
                        $"allowed=[({volMin.x:0.000},{volMin.y:0.000},{volMin.z:0.000})..({volMax.x:0.000},{volMax.y:0.000},{volMax.z:0.000})].");
                }
            }
            return overflows;
        }

        private static string FormatHHMM(double hour)
        {
            int totalMin = (int)Math.Round(hour * 60.0);
            int hh = (totalMin / 60) % 24;
            int mm = totalMin % 60;
            return $"{hh:D2}:{mm:D2}";
        }
    }
}
