using System;
using UnityEngine;

namespace XiangYang.Sim
{
    /// <summary>
    /// Pure analytic 3D ray-plane sun patch & volumetric dust-beam projector with opposite-building
    /// roofline + lateral occlusion clipping.
    /// - Zero real-time shadow maps, zero physics raycasts, zero custom HLSL shaders.
    /// - Preallocated fixed vertex/index buffers -> strictly 0 B GC allocation per scrub evaluation!
    /// - Compatible with PICO SpatialAdapter 6.3.0 fixed-topology SyncMesh().
    /// </summary>
    public sealed class SunPatchProjector
    {
        public const int PatchVertexCount = XiangYangConstants.SunPatchQuadCapacity * 4;
        public const int PatchIndexCount = XiangYangConstants.SunPatchQuadCapacity * 6;
        public const int BeamVertexCount = XiangYangConstants.SunBeamQuadCapacity * 4;
        public const int BeamIndexCount = XiangYangConstants.SunBeamQuadCapacity * 6;

        // Preallocated mesh buffers (fixed topology, zero per-frame allocations)
        private readonly Vector3[] _patchVerts = new Vector3[PatchVertexCount];
        private readonly Vector3[] _patchNorms = new Vector3[PatchVertexCount];
        private readonly Vector2[] _patchUvs = new Vector2[PatchVertexCount];
        private readonly int[] _patchTris = new int[PatchIndexCount];

        private readonly Vector3[] _beamVerts = new Vector3[BeamVertexCount];
        private readonly Vector3[] _beamNorms = new Vector3[BeamVertexCount];
        private readonly Vector2[] _beamUvs = new Vector2[BeamVertexCount];
        private readonly int[] _beamTris = new int[BeamIndexCount];

        // Preallocated Sutherland-Hodgman 2D clipping scratch buffers
        private readonly Vector2[] _polyA = new Vector2[16];
        private readonly Vector2[] _polyB = new Vector2[16];
        private readonly Vector3[] _winCorners = new Vector3[4];
        private readonly Vector3[] _beamEndCorners = new Vector3[4];

        private struct ApertureRect
        {
            public float minX;
            public float maxX;
            public float minY;
            public float maxY;
        }

        private readonly ApertureRect[] _apertures = new ApertureRect[3];
        private readonly ApertureRect[] _paneApertures = new ApertureRect[6];

        // 3 physical vertical window glass panes separated by the 2 real mullions at x = -0.37 and +0.37
        private static readonly float[] WindowPaneMinX = { -1.065f, -0.350f,  0.390f };
        private static readonly float[] WindowPaneMaxX = { -0.390f,  0.350f,  1.065f };

        // Preallocated zero-GC Transform poses for 100% Transform-driven PICO SpatialAdapter rendering
        private readonly SunTransformPose[] _slabPoses = new SunTransformPose[XiangYangConstants.SunSlabPoolCapacity];
        private readonly SunTransformPose[] _beamPoses = new SunTransformPose[XiangYangConstants.SunBeamRibbonPoolCapacity];
        private readonly SunTransformPose[] _motePoses = new SunTransformPose[XiangYangConstants.SunDustMotePoolCapacity];
        private readonly int[] _beamPrimarySlots = new int[4];
        private SunTransformPose _coffeeTableShadowPose;
        private SunTransformPose _workDeskShadowPose;
        private int _activeSlabCount;
        private int _activeBeamRibbonCount;
        private int _activeDustMoteCount;

        // Collapsed point inside window sill so unused quads stay inside room bounds with zero area
        private static readonly Vector3 DegeneratePoint = new Vector3(0.0f, 0.012f, XiangYangConstants.WindowPlaneZ - 0.02f);

        public Vector3[] PatchVertices => _patchVerts;
        public Vector3[] PatchNormals => _patchNorms;
        public Vector2[] PatchUvs => _patchUvs;
        public int[] PatchTriangles => _patchTris;

        public Vector3[] BeamVertices => _beamVerts;
        public Vector3[] BeamNormals => _beamNorms;
        public Vector2[] BeamUvs => _beamUvs;
        public int[] BeamTriangles => _beamTris;

        public SunTransformPose[] SlabPoses => _slabPoses;
        public SunTransformPose[] BeamPoses => _beamPoses;
        public SunTransformPose[] DustMotePoses => _motePoses;
        public SunTransformPose CoffeeTableShadowPose => _coffeeTableShadowPose;
        public SunTransformPose WorkDeskShadowPose => _workDeskShadowPose;
        public int ActiveSlabCount => _activeSlabCount;
        public int ActiveBeamRibbonCount => _activeBeamRibbonCount;
        public int ActiveDustMoteCount => _activeDustMoteCount;

        public SunPatchProjector()
        {
            InitializeFixedTopologies();
        }

        private void InitializeFixedTopologies()
        {
            for (int q = 0; q < XiangYangConstants.SunPatchQuadCapacity; ++q)
            {
                int v = q * 4;
                int t = q * 6;
                _patchTris[t + 0] = v + 0;
                _patchTris[t + 1] = v + 1;
                _patchTris[t + 2] = v + 2;
                _patchTris[t + 3] = v + 0;
                _patchTris[t + 4] = v + 2;
                _patchTris[t + 5] = v + 3;

                _patchUvs[v + 0] = new Vector2(0f, 0f);
                _patchUvs[v + 1] = new Vector2(1f, 0f);
                _patchUvs[v + 2] = new Vector2(1f, 1f);
                _patchUvs[v + 3] = new Vector2(0f, 1f);

                for (int k = 0; k < 4; ++k)
                {
                    _patchVerts[v + k] = DegeneratePoint;
                    _patchNorms[v + k] = Vector3.up;
                }
            }

            for (int q = 0; q < XiangYangConstants.SunBeamQuadCapacity; ++q)
            {
                int v = q * 4;
                int t = q * 6;
                _beamTris[t + 0] = v + 0;
                _beamTris[t + 1] = v + 1;
                _beamTris[t + 2] = v + 2;
                _beamTris[t + 3] = v + 0;
                _beamTris[t + 4] = v + 2;
                _beamTris[t + 5] = v + 3;

                // v=1 at bright window opening, v=0 fading softly toward floor landing edge
                _beamUvs[v + 0] = new Vector2(0f, 1f);
                _beamUvs[v + 1] = new Vector2(1f, 1f);
                _beamUvs[v + 2] = new Vector2(1f, 0f);
                _beamUvs[v + 3] = new Vector2(0f, 0f);

                for (int k = 0; k < 4; ++k)
                {
                    _beamVerts[v + k] = DegeneratePoint;
                    _beamNorms[v + k] = Vector3.up;
                }
            }
        }

        /// <summary>
        /// Projects the sunlit window aperture onto floor, interior walls, sofa seat, coffee table, and work desk.
        /// Strictly 0 B GC allocation.
        /// </summary>
        public void Project(
            in SolarPosition solar,
            float windowOrientationDeg,
            in OcclusionPreset occlusion,
            bool writeMeshBuffers,
            out SunPatchResult result)
        {
            Vector3 toSun = SolarAstronomy.ComputeRoomToSunDirection(solar, windowOrientationDeg);
            result = new SunPatchResult
            {
                toSunRoomLocal = toSun
            };

            int patchQuadCount = 0;
            int beamQuadCount = 0;

            // Sun must be above horizon (> 1.0 deg) and in front of the window wall (+Z local)
            if (!solar.isAboveHorizon || solar.altitudeDeg <= 1.0 || toSun.z <= 0.035f || toSun.y <= 0.017f)
            {
                if (writeMeshBuffers)
                {
                    CollapseUnusedQuads(0, 0);
                    ClearTransformPoses();
                }
                return;
            }

            // Compute unoccluded rectangular sub-apertures of the 2.2m x 1.6m window against the opposite building
            int apertureCount = ComputeUnoccludedApertures(toSun, occlusion, out float unoccludedFraction);
            result.unoccludedWindowFraction = unoccludedFraction;

            if (apertureCount == 0 || unoccludedFraction <= 0.001f)
            {
                result.isOccludedByOppositeBuilding = true;
                if (writeMeshBuffers)
                {
                    CollapseUnusedQuads(0, 0);
                    ClearTransformPoses();
                }
                return;
            }

            // Ray direction traveling FROM window INTO room interior
            Vector3 rayDir = -toSun; // rayDir.y < 0, rayDir.z < 0

            float totalFloorArea = 0f;
            float totalWallArea = 0f;
            float maxFloorDepth = 0f;
            bool sofaLit = false;
            bool coffeeLit = false;
            bool deskLit = false;
            bool leftWallLit = false;
            bool rightWallLit = false;
            bool backWallLit = false;

            float floorLitMinX = float.MaxValue;
            float floorLitMaxX = float.MinValue;
            float floorLitMinZ = float.MaxValue;
            float floorLitMaxZ = float.MinValue;

            const float floorMinX = -XiangYangConstants.RoomHalfW + 0.02f;
            const float floorMaxX = XiangYangConstants.RoomHalfW - 0.02f;
            const float floorMinZ = -XiangYangConstants.RoomHalfD + 0.02f;
            const float floorMaxZ = XiangYangConstants.RoomHalfD - 0.02f;
            const float floorPatchY = 0.012f; // Slightly above 0.005m woven rug

            const float wallMinY = 0.015f;
            const float wallMaxY = XiangYangConstants.RoomHeight - 0.02f;

            // Pick largest aperture for clean volumetric sunbeam shaft
            int bestBeamApertureIdx = 0;
            float bestApertureArea = -1f;

            for (int a = 0; a < apertureCount; ++a)
            {
                ApertureRect ap = _apertures[a];
                float apArea = (ap.maxX - ap.minX) * (ap.maxY - ap.minY);
                if (apArea > bestApertureArea)
                {
                    bestApertureArea = apArea;
                    bestBeamApertureIdx = a;
                }

                // 1. Floor plane projection (y = floorPatchY)
                float fArea = ProjectRectToHorizontalPlane(
                    ap, rayDir, floorPatchY,
                    floorMinX, floorMaxX, floorMinZ, floorMaxZ,
                    writeMeshBuffers, ref patchQuadCount,
                    out float hitMinX, out float hitMaxX, out float hitMinZ, out float hitMaxZ);

                if (fArea > 0.0005f)
                {
                    totalFloorArea += fArea;
                    float depth = XiangYangConstants.WindowPlaneZ - hitMinZ;
                    if (depth > maxFloorDepth) maxFloorDepth = depth;
                    if (hitMinX < floorLitMinX) floorLitMinX = hitMinX;
                    if (hitMaxX > floorLitMaxX) floorLitMaxX = hitMaxX;
                    if (hitMinZ < floorLitMinZ) floorLitMinZ = hitMinZ;
                    if (hitMaxZ > floorLitMaxZ) floorLitMaxZ = hitMaxZ;
                }

                // 2. Sofa seat top projection (y = SofaSeatY)
                float sArea = ProjectRectToHorizontalPlane(
                    ap, rayDir, XiangYangConstants.SofaSeatY,
                    XiangYangConstants.SofaMinX, XiangYangConstants.SofaMaxX,
                    XiangYangConstants.SofaMinZ, XiangYangConstants.SofaMaxZ,
                    writeMeshBuffers, ref patchQuadCount, out _, out _, out _, out _);
                if (sArea > 0.012f) sofaLit = true;

                // 3. Coffee table top projection (y = CoffeeTableTopY)
                float cArea = ProjectRectToHorizontalPlane(
                    ap, rayDir, XiangYangConstants.CoffeeTableTopY,
                    XiangYangConstants.CoffeeTableMinX, XiangYangConstants.CoffeeTableMaxX,
                    XiangYangConstants.CoffeeTableMinZ, XiangYangConstants.CoffeeTableMaxZ,
                    writeMeshBuffers, ref patchQuadCount, out _, out _, out _, out _);
                if (cArea > 0.008f) coffeeLit = true;

                // 4. Work desk top projection (y = WorkDeskTopY)
                float dArea = ProjectRectToHorizontalPlane(
                    ap, rayDir, XiangYangConstants.WorkDeskTopY,
                    XiangYangConstants.WorkDeskMinX, XiangYangConstants.WorkDeskMaxX,
                    XiangYangConstants.WorkDeskMinZ, XiangYangConstants.WorkDeskMaxZ,
                    writeMeshBuffers, ref patchQuadCount, out _, out _, out _, out _);
                if (dArea > 0.012f) deskLit = true;

                // 5. Back interior wall projection (z = -RoomHalfD + 0.016)
                float bwArea = ProjectRectToBackWall(
                    ap, rayDir, -XiangYangConstants.RoomHalfD + 0.016f,
                    floorMinX, floorMaxX, wallMinY, wallMaxY,
                    writeMeshBuffers, ref patchQuadCount);
                if (bwArea > 0.015f) backWallLit = true;
                totalWallArea += bwArea;

                // 6. Left interior wall projection (x = -RoomHalfW + 0.016, only if ray travels toward -X)
                if (rayDir.x < -0.025f)
                {
                    float lwArea = ProjectRectToSideWall(
                        ap, rayDir, -XiangYangConstants.RoomHalfW + 0.016f, Vector3.right,
                        floorMinZ, floorMaxZ, wallMinY, wallMaxY,
                        writeMeshBuffers, ref patchQuadCount);
                    if (lwArea > 0.02f) leftWallLit = true;
                    totalWallArea += lwArea;
                }

                // 7. Right interior wall projection (x = +RoomHalfW - 0.016, only if ray travels toward +X)
                if (rayDir.x > 0.025f)
                {
                    float rwArea = ProjectRectToSideWall(
                        ap, rayDir, XiangYangConstants.RoomHalfW - 0.016f, Vector3.left,
                        floorMinZ, floorMaxZ, wallMinY, wallMaxY,
                        writeMeshBuffers, ref patchQuadCount);
                    if (rwArea > 0.02f) rightWallLit = true;
                    totalWallArea += rwArea;
                }
            }

            // 8. Volumetric golden dust-beam shaft connecting the primary unoccluded window aperture to interior landing points
            if (writeMeshBuffers && bestApertureArea > 0.01f && (totalFloorArea + totalWallArea) > 0.01f)
            {
                BuildVolumetricSunBeam(_apertures[bestBeamApertureIdx], rayDir, ref beamQuadCount);
            }

            if (writeMeshBuffers)
            {
                CollapseUnusedQuads(patchQuadCount, beamQuadCount);
                if ((totalFloorArea + totalWallArea) > 0.01f)
                {
                    BuildTransformDrivenSunAndBeams(
                        apertureCount, rayDir, toSun,
                        coffeeLit, deskLit,
                        totalFloorArea > 0.001f, floorLitMinX, floorLitMaxX, floorLitMinZ, floorLitMaxZ);
                }
                else
                {
                    ClearTransformPoses();
                }
            }

            bool hasSun = (totalFloorArea + totalWallArea) > 0.01f;
            bool isWestSun = hasSun
                && solar.azimuthDeg >= 225.0
                && solar.azimuthDeg <= 310.0
                && solar.altitudeDeg > 1.5
                && solar.altitudeDeg <= 42.0;

            result.hasDirectSun = hasSun;
            result.isOccludedByOppositeBuilding = !hasSun && unoccludedFraction < 0.05f;
            result.floorAreaSqm = totalFloorArea;
            result.wallAreaSqm = totalWallArea;
            result.floorMaxDepthMeters = maxFloorDepth;
            result.sofaLit = sofaLit;
            result.coffeeTableLit = coffeeLit;
            result.workDeskLit = deskLit;
            result.leftWallLit = leftWallLit;
            result.rightWallLit = rightWallLit;
            result.backWallLit = backWallLit;
            result.isWestSunAlert = isWestSun;
            result.patchQuadCount = patchQuadCount;
            result.beamQuadCount = beamQuadCount;
            result.activeSlabCount = _activeSlabCount;
            result.activeBeamRibbonCount = _activeBeamRibbonCount;
            result.activeDustMoteCount = _activeDustMoteCount;
        }

        /// <summary>
        /// Writes current preallocated buffers into fixed-topology Unity Meshes (0 B GC).
        /// </summary>
        public void ApplyToMeshes(Mesh sunPatchMesh, Mesh sunBeamMesh)
        {
            if (sunPatchMesh != null)
            {
                sunPatchMesh.SetVertices(_patchVerts);
                sunPatchMesh.SetNormals(_patchNorms);
                sunPatchMesh.RecalculateBounds();
            }

            if (sunBeamMesh != null)
            {
                sunBeamMesh.SetVertices(_beamVerts);
                sunBeamMesh.SetNormals(_beamNorms);
                sunBeamMesh.RecalculateBounds();
            }
        }

        /// <summary>
        /// Populates brand-new Mesh assets during Editor scene baking with fixed index buffers.
        /// </summary>
        public void PopulateInitialMeshAssets(Mesh sunPatchMesh, Mesh sunBeamMesh)
        {
            if (sunPatchMesh != null)
            {
                sunPatchMesh.Clear();
                sunPatchMesh.SetVertices(_patchVerts);
                sunPatchMesh.SetNormals(_patchNorms);
                sunPatchMesh.SetUVs(0, _patchUvs);
                sunPatchMesh.SetTriangles(_patchTris, 0);
                sunPatchMesh.RecalculateBounds();
            }

            if (sunBeamMesh != null)
            {
                sunBeamMesh.Clear();
                sunBeamMesh.SetVertices(_beamVerts);
                sunBeamMesh.SetNormals(_beamNorms);
                sunBeamMesh.SetUVs(0, _beamUvs);
                sunBeamMesh.SetTriangles(_beamTris, 0);
                sunBeamMesh.RecalculateBounds();
            }
        }

        /// <summary>
        /// Computes full-day indoor daylight metrics (duration, segmented sunlight intervals, sofa illumination, west-sun risk)
        /// by sampling every 10 minutes across [05:00, 21:00]. Strictly 0 B GC!
        /// </summary>
        public DailyDaylightMetrics ComputeDailyMetrics(
            in CitySpec city,
            in OrientationSpec orientation,
            in OcclusionPreset occlusion,
            int dayOfYear)
        {
            const float stepHours = 1.0f / 6.0f; // 10 minutes
            const int sampleCount = 97;          // 05:00 .. 21:00 inclusive

            int litSamples = 0;
            float firstLit = -1f;
            float lastLit = -1f;
            bool everSofa = false;
            bool westRisk = false;

            bool inSegment = false;
            float curSegStart = 0f;
            float curSegEnd = 0f;
            int segCount = 0;
            DailyDaylightMetrics metrics = default;

            for (int i = 0; i < sampleCount; ++i)
            {
                float h = 5.0f + i * stepHours;
                bool isLit = false;
                SolarPosition sp = SolarAstronomy.ComputeSolarPosition(city.latDeg, city.lonDeg, dayOfYear, h);
                if (sp.isAboveHorizon && sp.altitudeDeg > 1.0)
                {
                    Project(sp, orientation.azimuthDeg, occlusion, writeMeshBuffers: false, out SunPatchResult r);
                    if (r.hasDirectSun)
                    {
                        isLit = true;
                        litSamples++;
                        if (firstLit < 0f) firstLit = h;
                        lastLit = h;
                        if (r.sofaLit) everSofa = true;
                        if (r.isWestSunAlert) westRisk = true;
                    }
                }

                if (isLit)
                {
                    if (!inSegment)
                    {
                        inSegment = true;
                        curSegStart = h;
                    }
                    curSegEnd = h;
                }
                else if (inSegment)
                {
                    if (segCount < XiangYangConstants.MaxDaylightSpanSegments)
                    {
                        metrics.SetSegment(segCount, curSegStart, Mathf.Max(curSegEnd, curSegStart + stepHours));
                        segCount++;
                    }
                    inSegment = false;
                }
            }

            if (inSegment && segCount < XiangYangConstants.MaxDaylightSpanSegments)
            {
                metrics.SetSegment(segCount, curSegStart, Mathf.Max(curSegEnd, curSegStart + stepHours));
                segCount++;
            }

            SolarAstronomy.ComputeSolarNoon(city.latDeg, city.lonDeg, dayOfYear, out double noonH, out double noonAlt);

            metrics.directSunHours = litSamples * stepHours;
            metrics.firstSunHour = firstLit;
            metrics.lastSunHour = lastLit;
            metrics.hasAnyDirectSun = litSamples > 0;
            metrics.everHitsSofa = everSofa;
            metrics.hasWestSunRisk = westRisk;
            metrics.solarNoonBeijingHour = noonH;
            metrics.solarNoonAltitudeDeg = noonAlt;
            metrics.segmentCount = segCount;
            return metrics;
        }

        /// <summary>
        /// Evaluates a transparent year-round buyer sunlight diagnosis (S/A/B/C grade, best continuous quilt-drying
        /// window on Winter Solstice, and Summer Solstice west-sun thermal load). Strictly 0 B GC!
        /// </summary>
        public SunlightBuyerReport ComputeBuyerReport(
            in CitySpec city,
            in OrientationSpec orientation,
            in OcclusionPreset occlusion)
        {
            const float stepHours = 1.0f / 6.0f; // 10 minutes
            const int sampleCount = 97;          // 05:00 .. 21:00 inclusive

            // 1. Winter Solstice (Dec 21) full-day sunlight, peak floor depth & continuous segments
            DailyDaylightMetrics winterDaily = ComputeDailyMetrics(city, orientation, occlusion, XiangYangConstants.DayWinterSolstice);
            float winterPeakDepth = 0f;
            for (int i = 0; i < sampleCount; ++i)
            {
                float h = 5.0f + i * stepHours;
                SolarPosition sp = SolarAstronomy.ComputeSolarPosition(city.latDeg, city.lonDeg, XiangYangConstants.DayWinterSolstice, h);
                if (!sp.isAboveHorizon || sp.altitudeDeg <= 1.0) continue;
                Project(sp, orientation.azimuthDeg, occlusion, writeMeshBuffers: false, out SunPatchResult r);
                if (r.hasDirectSun && r.floorMaxDepthMeters > winterPeakDepth)
                    winterPeakDepth = r.floorMaxDepthMeters;
            }

            // Pick longest continuous sunlit window on Dec 21 as prime quilt-drying interval
            float bestStart = 0f;
            float bestEnd = 0f;
            float bestSpan = 0f;
            for (int s = 0; s < winterDaily.segmentCount; ++s)
            {
                winterDaily.GetSegment(s, out float a, out float b);
                float span = b - a;
                if (span > bestSpan)
                {
                    bestSpan = span;
                    bestStart = a;
                    bestEnd = b;
                }
            }

            // 2. Summer Solstice (Jun 21) afternoon west-sun thermal load hours
            int summerWestSamples = 0;
            for (int i = 0; i < sampleCount; ++i)
            {
                float h = 5.0f + i * stepHours;
                SolarPosition sp = SolarAstronomy.ComputeSolarPosition(city.latDeg, city.lonDeg, XiangYangConstants.DaySummerSolstice, h);
                if (!sp.isAboveHorizon || sp.altitudeDeg <= 1.0) continue;
                Project(sp, orientation.azimuthDeg, occlusion, writeMeshBuffers: false, out SunPatchResult r);
                if (r.hasDirectSun && r.isWestSunAlert)
                    summerWestSamples++;
            }
            float summerWestHours = summerWestSamples * stepHours;

            WestSunLoadLevel westLoad = summerWestHours >= 2.5f
                ? WestSunLoadLevel.High
                : (summerWestHours >= 1.0f ? WestSunLoadLevel.Moderate : WestSunLoadLevel.Low);

            // 3. Transparent composite score (0..100)
            float hoursScore = Mathf.Clamp01(winterDaily.directSunHours / 6.0f) * 52.0f;
            float depthScore = Mathf.Clamp01(winterPeakDepth / 3.5f) * 24.0f;
            float sofaScore = winterDaily.everHitsSofa ? 12.0f : 0.0f;
            float continuityScore = (winterDaily.segmentCount == 1 && winterDaily.directSunHours >= 3.0f)
                ? 12.0f
                : (winterDaily.segmentCount >= 2 ? -18.0f : 0.0f);
            float westPenalty = westLoad == WestSunLoadLevel.High
                ? -16.0f
                : (westLoad == WestSunLoadLevel.Moderate ? -6.0f : 0.0f);

            int score = Mathf.Clamp(Mathf.RoundToInt(hoursScore + depthScore + sofaScore + continuityScore + westPenalty), 0, 100);

            DaylightGrade grade;
            if (score >= 82 && winterDaily.directSunHours >= 5.5f && westLoad != WestSunLoadLevel.High)
                grade = DaylightGrade.S;
            else if (score >= 64 && winterDaily.directSunHours >= 3.5f && westLoad != WestSunLoadLevel.High)
                grade = DaylightGrade.A;
            else if (score >= 42 && winterDaily.directSunHours >= 2.0f)
                grade = DaylightGrade.B;
            else
                grade = DaylightGrade.C;

            return new SunlightBuyerReport
            {
                grade = grade,
                score = score,
                winterDirectHours = winterDaily.directSunHours,
                winterPeakDepthMeters = winterPeakDepth,
                winterSegmentCount = winterDaily.segmentCount,
                winterSofaLit = winterDaily.everHitsSofa,
                bestQuiltStartHour = bestStart,
                bestQuiltEndHour = bestEnd,
                hasQuiltWindow = bestSpan >= 0.30f,
                summerWestHours = summerWestHours,
                westSunLoad = westLoad
            };
        }

        // =========================================================================
        // Analytic Opposite-Building Occlusion (Roofline + Lateral Facade Edges)
        // =========================================================================

        private int ComputeUnoccludedApertures(Vector3 toSun, in OcclusionPreset occ, out float unoccludedFraction)
        {
            const float winMinX = -XiangYangConstants.WindowHalfW;
            const float winMaxX = XiangYangConstants.WindowHalfW;
            const float winMinY = XiangYangConstants.WindowSillY;
            const float winMaxY = XiangYangConstants.WindowLintelY;
            const float fullArea = XiangYangConstants.WindowWidth * XiangYangConstants.WindowHeight;

            // If my floor is already above opposite building roofline -> 100% unobstructed!
            if (occ.myFloorElevationMeters + winMinY >= occ.oppBuildingHeightMeters || occ.oppBuildingDistanceMeters <= 0.1f)
            {
                _apertures[0] = new ApertureRect { minX = winMinX, maxX = winMaxX, minY = winMinY, maxY = winMaxY };
                unoccludedFraction = 1.0f;
                return 1;
            }

            // Ray starting from (wx, wy, WindowPlaneZ) toward +toSun reaches opposite facade plane at t = oppDist / toSun.z:
            //   facadeX = wx + oppDist * (toSun.x / toSun.z)
            //   facadeY = myFloorElev + wy + oppDist * (toSun.y / toSun.z)
            // Roofline clears when facadeY > oppHeight  <=>  wy > oppHeight - myFloorElev - oppDist * (toSun.y / toSun.z)
            float invZ = 1.0f / toSun.z;
            float shiftX = occ.oppBuildingDistanceMeters * (toSun.x * invZ);
            float clearMinY = occ.oppBuildingHeightMeters - occ.myFloorElevationMeters - occ.oppBuildingDistanceMeters * (toSun.y * invZ);

            // Opposite building spans [-oppHalfW, +oppHalfW] in facadeX -> in window X that is [-oppHalfW - shiftX, +oppHalfW - shiftX]
            float occWinMinX = -occ.oppBuildingHalfWidthMeters - shiftX;
            float occWinMaxX = occ.oppBuildingHalfWidthMeters - shiftX;

            int count = 0;
            float litArea = 0f;

            // Left unoccluded strip (sun slipping past left lateral edge of opposite tower)
            float leftEnd = Mathf.Min(winMaxX, occWinMinX);
            if (leftEnd > winMinX + 0.01f)
            {
                _apertures[count++] = new ApertureRect { minX = winMinX, maxX = leftEnd, minY = winMinY, maxY = winMaxY };
                litArea += (leftEnd - winMinX) * (winMaxY - winMinY);
            }

            // Middle strip directly facing opposite tower (vertically clipped by roofline clearMinY)
            float midStart = Mathf.Max(winMinX, occWinMinX);
            float midEnd = Mathf.Min(winMaxX, occWinMaxX);
            if (midEnd > midStart + 0.01f)
            {
                float clippedMinY = Mathf.Max(winMinY, clearMinY);
                if (winMaxY > clippedMinY + 0.01f)
                {
                    _apertures[count++] = new ApertureRect { minX = midStart, maxX = midEnd, minY = clippedMinY, maxY = winMaxY };
                    litArea += (midEnd - midStart) * (winMaxY - clippedMinY);
                }
            }

            // Right unoccluded strip (sun slipping past right lateral edge of opposite tower)
            float rightStart = Mathf.Max(winMinX, occWinMaxX);
            if (winMaxX > rightStart + 0.01f)
            {
                _apertures[count++] = new ApertureRect { minX = rightStart, maxX = winMaxX, minY = winMinY, maxY = winMaxY };
                litArea += (winMaxX - rightStart) * (winMaxY - winMinY);
            }

            unoccludedFraction = Mathf.Clamp01(litArea / fullArea);
            return count;
        }

        // =========================================================================
        // Ray-Plane Projections & Zero-GC Sutherland-Hodgman Clipping
        // =========================================================================

        private float ProjectRectToHorizontalPlane(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeY,
            float clipMinX, float clipMaxX,
            float clipMinZ, float clipMaxZ,
            bool emitQuads,
            ref int quadCount,
            out float minXHit, out float maxXHit,
            out float minZHit, out float maxZHit)
        {
            minXHit = clipMaxX;
            maxXHit = clipMinX;
            minZHit = XiangYangConstants.WindowPlaneZ;
            maxZHit = clipMinZ;
            if (rayDir.y >= -0.015f || ap.maxY <= planeY + 0.005f)
                return 0f;

            // Clamp bottom of aperture to at least planeY (only light above planeY can project down onto planeY)
            float botY = Mathf.Max(ap.minY, planeY + 0.002f);
            float topY = ap.maxY;
            if (topY <= botY + 0.002f)
                return 0f;

            float invRayY = 1.0f / rayDir.y;

            // 4 corners in CCW order when projected onto XZ
            float tBot = (planeY - botY) * invRayY;
            float tTop = (planeY - topY) * invRayY;

            _polyA[0] = new Vector2(ap.minX + rayDir.x * tBot, XiangYangConstants.WindowPlaneZ + rayDir.z * tBot);
            _polyA[1] = new Vector2(ap.maxX + rayDir.x * tBot, XiangYangConstants.WindowPlaneZ + rayDir.z * tBot);
            _polyA[2] = new Vector2(ap.maxX + rayDir.x * tTop, XiangYangConstants.WindowPlaneZ + rayDir.z * tTop);
            _polyA[3] = new Vector2(ap.minX + rayDir.x * tTop, XiangYangConstants.WindowPlaneZ + rayDir.z * tTop);

            int n = ClipPolygon2DRect(4, clipMinX, clipMaxX, clipMinZ, clipMaxZ);
            if (n < 3)
                return 0f;

            float area = ComputePolygonArea2D(_polyA, n);
            if (area <= 0.0004f)
                return 0f;

            for (int i = 0; i < n; ++i)
            {
                Vector2 p = _polyA[i];
                if (p.x < minXHit) minXHit = p.x;
                if (p.x > maxXHit) maxXHit = p.x;
                if (p.y < minZHit) minZHit = p.y;
                if (p.y > maxZHit) maxZHit = p.y;
            }

            if (emitQuads)
            {
                EmitHorizontalFanQuads(_polyA, n, planeY, ref quadCount);
            }

            return area;
        }

        private float ProjectRectToBackWall(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeZ,
            float clipMinX, float clipMaxX,
            float clipMinY, float clipMaxY,
            bool emitQuads,
            ref int quadCount)
        {
            if (rayDir.z >= -0.02f)
                return 0f;

            float t = (planeZ - XiangYangConstants.WindowPlaneZ) / rayDir.z;
            if (t <= 0.01f)
                return 0f;

            float dx = rayDir.x * t;
            float dy = rayDir.y * t;

            _polyA[0] = new Vector2(ap.minX + dx, ap.minY + dy);
            _polyA[1] = new Vector2(ap.maxX + dx, ap.minY + dy);
            _polyA[2] = new Vector2(ap.maxX + dx, ap.maxY + dy);
            _polyA[3] = new Vector2(ap.minX + dx, ap.maxY + dy);

            int n = ClipPolygon2DRect(4, clipMinX, clipMaxX, clipMinY, clipMaxY);
            if (n < 3)
                return 0f;

            float area = ComputePolygonArea2D(_polyA, n);
            if (area <= 0.0005f)
                return 0f;

            if (emitQuads)
            {
                Vector3 p0 = new Vector3(_polyA[0].x, _polyA[0].y, planeZ);
                for (int i = 1; i + 1 < n && quadCount < XiangYangConstants.SunPatchQuadCapacity; )
                {
                    Vector3 p1 = new Vector3(_polyA[i].x, _polyA[i].y, planeZ);
                    Vector3 p2 = new Vector3(_polyA[i + 1].x, _polyA[i + 1].y, planeZ);
                    Vector3 p3 = (i + 2 < n) ? new Vector3(_polyA[i + 2].x, _polyA[i + 2].y, planeZ) : p2;
                    WritePatchQuad(quadCount++, p0, p1, p2, p3, Vector3.forward);
                    i += 2;
                }
            }

            return area;
        }

        private float ProjectRectToSideWall(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeX,
            Vector3 normal,
            float clipMinZ, float clipMaxZ,
            float clipMinY, float clipMaxY,
            bool emitQuads,
            ref int quadCount)
        {
            float invRayX = 1.0f / rayDir.x;
            float tLeft = (planeX - ap.minX) * invRayX;
            float tRight = (planeX - ap.maxX) * invRayX;

            if (tLeft <= 0.01f && tRight <= 0.01f)
                return 0f;

            // Clip window X so ray only projects forward (t > 0)
            float t0 = Mathf.Max(0.01f, Mathf.Min(tLeft, tRight));
            float t1 = Mathf.Max(0.01f, Mathf.Max(tLeft, tRight));
            if (t1 <= t0 + 0.005f)
                return 0f;

            _polyA[0] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t0, ap.minY + rayDir.y * t0);
            _polyA[1] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t1, ap.minY + rayDir.y * t1);
            _polyA[2] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t1, ap.maxY + rayDir.y * t1);
            _polyA[3] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t0, ap.maxY + rayDir.y * t0);

            int n = ClipPolygon2DRect(4, clipMinZ, clipMaxZ, clipMinY, clipMaxY);
            if (n < 3)
                return 0f;

            float area = ComputePolygonArea2D(_polyA, n);
            if (area <= 0.0005f)
                return 0f;

            if (emitQuads)
            {
                Vector3 p0 = new Vector3(planeX, _polyA[0].y, _polyA[0].x);
                for (int i = 1; i + 1 < n && quadCount < XiangYangConstants.SunPatchQuadCapacity; )
                {
                    Vector3 p1 = new Vector3(planeX, _polyA[i].y, _polyA[i].x);
                    Vector3 p2 = new Vector3(planeX, _polyA[i + 1].y, _polyA[i + 1].x);
                    Vector3 p3 = (i + 2 < n) ? new Vector3(planeX, _polyA[i + 2].y, _polyA[i + 2].x) : p2;
                    WritePatchQuad(quadCount++, p0, p1, p2, p3, normal);
                    i += 2;
                }
            }

            return area;
        }

        private void BuildVolumetricSunBeam(in ApertureRect ap, Vector3 rayDir, ref int beamQuadCount)
        {
            float zStart = XiangYangConstants.WindowPlaneZ - 0.04f;
            _winCorners[0] = new Vector3(ap.minX, ap.minY, zStart);
            _winCorners[1] = new Vector3(ap.maxX, ap.minY, zStart);
            _winCorners[2] = new Vector3(ap.maxX, ap.maxY, zStart);
            _winCorners[3] = new Vector3(ap.minX, ap.maxY, zStart);

            for (int i = 0; i < 4; ++i)
            {
                _beamEndCorners[i] = TraceCornerToRoomInterior(_winCorners[i], rayDir);
            }

            // 4 outer beam shell walls (bottom, right, top, left)
            for (int i = 0; i < 4 && beamQuadCount < XiangYangConstants.SunBeamQuadCapacity; ++i)
            {
                int next = (i + 1) & 3;
                WriteBeamQuad(beamQuadCount++, _winCorners[i], _winCorners[next], _beamEndCorners[next], _beamEndCorners[i]);
            }

            // 2 interior diagonal golden dust-veil curtains for rich 3D volume from every viewing angle!
            if (beamQuadCount + 2 <= XiangYangConstants.SunBeamQuadCapacity)
            {
                WriteBeamQuad(beamQuadCount++, _winCorners[0], _winCorners[2], _beamEndCorners[2], _beamEndCorners[0]);
                WriteBeamQuad(beamQuadCount++, _winCorners[1], _winCorners[3], _beamEndCorners[3], _beamEndCorners[1]);
            }
        }

        private static Vector3 TraceCornerToRoomInterior(Vector3 origin, Vector3 rayDir)
        {
            float tMin = 6.0f;

            // Floor y = 0.015
            if (rayDir.y < -1e-4f)
            {
                float t = (0.015f - origin.y) / rayDir.y;
                if (t > 0.02f && t < tMin) tMin = t;
            }
            // Back wall z = -RoomHalfD + 0.03
            if (rayDir.z < -1e-4f)
            {
                float t = (-XiangYangConstants.RoomHalfD + 0.03f - origin.z) / rayDir.z;
                if (t > 0.02f && t < tMin) tMin = t;
            }
            // Left wall x = -RoomHalfW + 0.03
            if (rayDir.x < -1e-4f)
            {
                float t = (-XiangYangConstants.RoomHalfW + 0.03f - origin.x) / rayDir.x;
                if (t > 0.02f && t < tMin) tMin = t;
            }
            // Right wall x = +RoomHalfW - 0.03
            if (rayDir.x > 1e-4f)
            {
                float t = (XiangYangConstants.RoomHalfW - 0.03f - origin.x) / rayDir.x;
                if (t > 0.02f && t < tMin) tMin = t;
            }

            return origin + rayDir * tMin;
        }

        private void EmitHorizontalFanQuads(Vector2[] poly, int count, float y, ref int quadCount)
        {
            Vector3 p0 = new Vector3(poly[0].x, y, poly[0].y);
            for (int i = 1; i + 1 < count && quadCount < XiangYangConstants.SunPatchQuadCapacity; )
            {
                Vector3 p1 = new Vector3(poly[i].x, y, poly[i].y);
                Vector3 p2 = new Vector3(poly[i + 1].x, y, poly[i + 1].y);
                Vector3 p3 = (i + 2 < count) ? new Vector3(poly[i + 2].x, y, poly[i + 2].y) : p2;
                WritePatchQuad(quadCount++, p0, p1, p2, p3, Vector3.up);
                i += 2;
            }
        }

        private void WritePatchQuad(int quadIndex, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
        {
            int v = quadIndex * 4;
            _patchVerts[v + 0] = p0;
            _patchVerts[v + 1] = p1;
            _patchVerts[v + 2] = p2;
            _patchVerts[v + 3] = p3;
            _patchNorms[v + 0] = normal;
            _patchNorms[v + 1] = normal;
            _patchNorms[v + 2] = normal;
            _patchNorms[v + 3] = normal;
        }

        private void WriteBeamQuad(int quadIndex, Vector3 w0, Vector3 w1, Vector3 e1, Vector3 e0)
        {
            int v = quadIndex * 4;
            _beamVerts[v + 0] = w0;
            _beamVerts[v + 1] = w1;
            _beamVerts[v + 2] = e1;
            _beamVerts[v + 3] = e0;

            Vector3 n = Vector3.Cross(w1 - w0, e0 - w0);
            float mag = n.magnitude;
            n = mag > 1e-5f ? n / mag : Vector3.up;

            _beamNorms[v + 0] = n;
            _beamNorms[v + 1] = n;
            _beamNorms[v + 2] = n;
            _beamNorms[v + 3] = n;
        }

        private void CollapseUnusedQuads(int usedPatchQuads, int usedBeamQuads)
        {
            for (int q = usedPatchQuads; q < XiangYangConstants.SunPatchQuadCapacity; ++q)
            {
                int v = q * 4;
                _patchVerts[v + 0] = DegeneratePoint;
                _patchVerts[v + 1] = DegeneratePoint;
                _patchVerts[v + 2] = DegeneratePoint;
                _patchVerts[v + 3] = DegeneratePoint;
            }

            for (int q = usedBeamQuads; q < XiangYangConstants.SunBeamQuadCapacity; ++q)
            {
                int v = q * 4;
                _beamVerts[v + 0] = DegeneratePoint;
                _beamVerts[v + 1] = DegeneratePoint;
                _beamVerts[v + 2] = DegeneratePoint;
                _beamVerts[v + 3] = DegeneratePoint;
            }
        }

        // Sutherland-Hodgman clipping of _polyA[0..count-1] against axis-aligned box [minX, maxX] x [minY, maxY]
        private int ClipPolygon2DRect(int count, float minX, float maxX, float minY, float maxY)
        {
            count = ClipEdge(_polyA, count, _polyB, 0, minX);  // x >= minX
            if (count < 3) return 0;
            count = ClipEdge(_polyB, count, _polyA, 1, maxX);  // x <= maxX
            if (count < 3) return 0;
            count = ClipEdge(_polyA, count, _polyB, 2, minY);  // y >= minY
            if (count < 3) return 0;
            count = ClipEdge(_polyB, count, _polyA, 3, maxY);  // y <= maxY
            return count;
        }

        private static int ClipEdge(Vector2[] src, int srcCount, Vector2[] dst, int edgeType, float limit)
        {
            int dstCount = 0;
            Vector2 prev = src[srcCount - 1];
            bool prevInside = IsInside(prev, edgeType, limit);

            for (int i = 0; i < srcCount; ++i)
            {
                Vector2 curr = src[i];
                bool currInside = IsInside(curr, edgeType, limit);

                if (currInside)
                {
                    if (!prevInside && dstCount < dst.Length)
                        dst[dstCount++] = Intersect(prev, curr, edgeType, limit);
                    if (dstCount < dst.Length)
                        dst[dstCount++] = curr;
                }
                else if (prevInside && dstCount < dst.Length)
                {
                    dst[dstCount++] = Intersect(prev, curr, edgeType, limit);
                }

                prev = curr;
                prevInside = currInside;
            }

            return dstCount;
        }

        private static bool IsInside(Vector2 p, int edgeType, float limit)
        {
            switch (edgeType)
            {
                case 0: return p.x >= limit;
                case 1: return p.x <= limit;
                case 2: return p.y >= limit;
                default: return p.y <= limit;
            }
        }

        private static Vector2 Intersect(Vector2 a, Vector2 b, int edgeType, float limit)
        {
            if (edgeType == 0 || edgeType == 1)
            {
                float dx = b.x - a.x;
                float t = Mathf.Abs(dx) > 1e-6f ? (limit - a.x) / dx : 0f;
                return new Vector2(limit, a.y + (b.y - a.y) * t);
            }
            else
            {
                float dy = b.y - a.y;
                float t = Mathf.Abs(dy) > 1e-6f ? (limit - a.y) / dy : 0f;
                return new Vector2(a.x + (b.x - a.x) * t, limit);
            }
        }

        // =========================================================================
        // 100% Transform-Driven 3-Pane Sun Slabs, Volumetric Ribbons & Dust Motes (0 B GC)
        // =========================================================================

        private void ClearTransformPoses()
        {
            _activeSlabCount = 0;
            _activeBeamRibbonCount = 0;
            _activeDustMoteCount = 0;
            _coffeeTableShadowPose.active = false;
            _workDeskShadowPose.active = false;
            for (int i = 0; i < _slabPoses.Length; ++i)
                _slabPoses[i].active = false;
            for (int i = 0; i < _beamPoses.Length; ++i)
                _beamPoses[i].active = false;
            for (int i = 0; i < _motePoses.Length; ++i)
                _motePoses[i].active = false;
        }

        private void BuildTransformDrivenSunAndBeams(
            int apertureCount,
            Vector3 rayDir,
            Vector3 toSun,
            bool coffeeTableLit,
            bool workDeskLit,
            bool hasFloorSunBounds,
            float floorLitMinX, float floorLitMaxX,
            float floorLitMinZ, float floorLitMaxZ)
        {
            ClearTransformPoses();

            // Intersect unoccluded apertures against the 3 physical vertical casement glass panes
            // so crisp architectural mullion shadows appear across the floor, rug, sofa, and walls!
            int paneCount = 0;
            const float glassMinY = XiangYangConstants.WindowSillY + 0.025f;
            const float glassMaxY = XiangYangConstants.WindowLintelY - 0.025f;

            for (int p = 0; p < 3 && paneCount < _paneApertures.Length; ++p)
            {
                float pMinX = WindowPaneMinX[p];
                float pMaxX = WindowPaneMaxX[p];
                for (int a = 0; a < apertureCount && paneCount < _paneApertures.Length; ++a)
                {
                    ApertureRect ap = _apertures[a];
                    float ix0 = Mathf.Max(ap.minX, pMinX);
                    float ix1 = Mathf.Min(ap.maxX, pMaxX);
                    float iy0 = Mathf.Max(ap.minY, glassMinY);
                    float iy1 = Mathf.Min(ap.maxY, glassMaxY);
                    if (ix1 - ix0 > 0.04f && iy1 - iy0 > 0.04f)
                    {
                        _paneApertures[paneCount++] = new ApertureRect { minX = ix0, maxX = ix1, minY = iy0, maxY = iy1 };
                    }
                }
            }

            if (paneCount == 0)
                return;

            const float floorMinX = -XiangYangConstants.RoomHalfW + 0.03f;
            const float floorMaxX = XiangYangConstants.RoomHalfW - 0.03f;
            const float floorMinZ = -XiangYangConstants.RoomHalfD + 0.03f;
            const float floorMaxZ = XiangYangConstants.RoomHalfD - 0.03f;
            const float floorSlabY = 0.016f; // Cleanly above 0.008m woven rug & oak planks

            const float wallMinY = 0.03f;
            const float wallMaxY = XiangYangConstants.RoomHeight - 0.06f;

            int slabIdx = 0;
            int beamIdx = 0;

            // 1. Floor / Rug 3-pane sunlit patches (priority 1 — always visible centerpiece!)
            for (int i = 0; i < paneCount; ++i)
            {
                EmitHorizontalSlabPose(
                    _paneApertures[i], rayDir, floorSlabY,
                    floorMinX, floorMaxX, floorMinZ, floorMaxZ,
                    minArea: 0.006f, ref slabIdx);
            }

            // 2. Sofa seat top 3-pane sunlit patches
            for (int i = 0; i < paneCount; ++i)
            {
                EmitHorizontalSlabPose(
                    _paneApertures[i], rayDir, XiangYangConstants.SofaSeatY + 0.008f,
                    XiangYangConstants.SofaMinX + 0.02f, XiangYangConstants.SofaMaxX - 0.02f,
                    XiangYangConstants.SofaMinZ + 0.02f, XiangYangConstants.SofaMaxZ - 0.02f,
                    minArea: 0.008f, ref slabIdx);
            }

            // 3. Coffee table top 3-pane sunlit patches
            for (int i = 0; i < paneCount; ++i)
            {
                EmitHorizontalSlabPose(
                    _paneApertures[i], rayDir, XiangYangConstants.CoffeeTableTopY + 0.005f,
                    XiangYangConstants.CoffeeTableMinX + 0.015f, XiangYangConstants.CoffeeTableMaxX - 0.015f,
                    XiangYangConstants.CoffeeTableMinZ + 0.015f, XiangYangConstants.CoffeeTableMaxZ - 0.015f,
                    minArea: 0.006f, ref slabIdx);
            }

            // 4. Work desk top 3-pane sunlit patches
            for (int i = 0; i < paneCount; ++i)
            {
                EmitHorizontalSlabPose(
                    _paneApertures[i], rayDir, XiangYangConstants.WorkDeskTopY + 0.005f,
                    XiangYangConstants.WorkDeskMinX + 0.015f, XiangYangConstants.WorkDeskMaxX - 0.015f,
                    XiangYangConstants.WorkDeskMinZ + 0.015f, XiangYangConstants.WorkDeskMaxZ - 0.015f,
                    minArea: 0.008f, ref slabIdx);
            }

            // 5. Interior Back Wall 3-pane patches (dramatic during low-angle West-Sunset!)
            for (int i = 0; i < paneCount; ++i)
            {
                EmitBackWallSlabPose(
                    _paneApertures[i], rayDir, -XiangYangConstants.RoomHalfD + 0.022f,
                    floorMinX, floorMaxX, wallMinY, wallMaxY, ref slabIdx);
            }

            // 6. Left / Right interior wall patches (morning / afternoon oblique shafts)
            if (rayDir.x < -0.025f)
            {
                for (int i = 0; i < paneCount; ++i)
                {
                    EmitSideWallSlabPose(
                        _paneApertures[i], rayDir, -XiangYangConstants.RoomHalfW + 0.022f, Vector3.right,
                        floorMinZ, floorMaxZ, wallMinY, wallMaxY, ref slabIdx);
                }
            }
            else if (rayDir.x > 0.025f)
            {
                for (int i = 0; i < paneCount; ++i)
                {
                    EmitSideWallSlabPose(
                        _paneApertures[i], rayDir, XiangYangConstants.RoomHalfW - 0.022f, Vector3.left,
                        floorMinZ, floorMaxZ, wallMinY, wallMaxY, ref slabIdx);
                }
            }

            // 7. Warm sunlit glow strip right along the oak window sill for each sunlit lower pane!
            for (int i = 0; i < paneCount && slabIdx < _slabPoses.Length; ++i)
            {
                ApertureRect ap = _paneApertures[i];
                if (ap.minY <= XiangYangConstants.WindowSillY + 0.25f)
                {
                    float pw = ap.maxX - ap.minX;
                    _slabPoses[slabIdx++] = new SunTransformPose
                    {
                        active = true,
                        localPosition = new Vector3(0.5f * (ap.minX + ap.maxX), XiangYangConstants.WindowSillY + 0.014f, XiangYangConstants.WindowPlaneZ - 0.055f),
                        localRotation = Quaternion.identity,
                        localScale = new Vector3(pw * 0.96f, 1f, 0.14f),
                        isBackWall = false
                    };
                }
            }

            // 7B. Analytical Moving Directional Floor Shadows for Coffee Table (0.81m winter vs 0.12m summer) & Work Desk!
            if (hasFloorSunBounds && toSun.y > 0.05f)
            {
                if (coffeeTableLit)
                {
                    ComputeMovingFurnitureShadowPose(
                        toSun,
                        XiangYangConstants.CoffeeTableTopY,
                        XiangYangConstants.CoffeeTableMinX, XiangYangConstants.CoffeeTableMaxX,
                        XiangYangConstants.CoffeeTableMinZ, XiangYangConstants.CoffeeTableMaxZ,
                        floorMinX, floorMaxX, floorMinZ, floorMaxZ,
                        floorLitMinX, floorLitMaxX, floorLitMinZ, floorLitMaxZ,
                        out _coffeeTableShadowPose);
                }
                if (workDeskLit)
                {
                    ComputeMovingFurnitureShadowPose(
                        toSun,
                        XiangYangConstants.WorkDeskTopY,
                        XiangYangConstants.WorkDeskMinX, XiangYangConstants.WorkDeskMaxX,
                        XiangYangConstants.WorkDeskMinZ, XiangYangConstants.WorkDeskMaxZ,
                        floorMinX, floorMaxX, floorMinZ, floorMaxZ,
                        floorLitMinX, floorLitMaxX, floorLitMinZ, floorLitMaxZ,
                        out _workDeskShadowPose);
                }
            }

            // 8. Volumetric Sunbeam Shafts: 2 crisp ribbons at steep high-noon sun (>= 45 deg), 3 rich curtains at low/oblique sun!
            bool highNoonSun = (-rayDir.y) >= 0.707f; // sin(45 deg)
            int ribbonsPerPane = highNoonSun ? 2 : 3;
            int beamPaneLimit = Mathf.Min(paneCount, Mathf.Min(_beamPoses.Length / ribbonsPerPane, _beamPrimarySlots.Length));
            Vector3 upAxis = (-rayDir).normalized; // Points from floor back up toward bright window (v=1 at +Y)
            Vector3 sideAxis = Vector3.Cross(Vector3.up, upAxis);
            if (sideAxis.sqrMagnitude < 1e-4f)
                sideAxis = Vector3.right;
            else
                sideAxis.Normalize();
            Vector3 perpAxis = Vector3.Cross(upAxis, sideAxis).normalized;
            Vector3 diagFwd = (perpAxis + sideAxis).normalized;

            Quaternion rotHoriz = Quaternion.LookRotation(perpAxis, upAxis);
            Quaternion rotVert = Quaternion.LookRotation(-sideAxis, upAxis);
            Quaternion rotDiag = Quaternion.LookRotation(diagFwd, upAxis);

            int activeBeamsForMotes = 0;
            for (int i = 0; i < beamPaneLimit; ++i)
            {
                ApertureRect ap = _paneApertures[i];
                float pw = ap.maxX - ap.minX;
                float ph = ap.maxY - ap.minY;
                Vector3 startPt = new Vector3(0.5f * (ap.minX + ap.maxX), 0.5f * (ap.minY + ap.maxY), XiangYangConstants.WindowPlaneZ - 0.05f);
                Vector3 endPt = TraceCornerToRoomInterior(startPt, rayDir);
                Vector3 diff = endPt - startPt;
                float beamLen = diff.magnitude;
                if (beamLen < 0.14f)
                    continue;

                // Keep tip cleanly kissing landing surface with zero floor poke-through
                float safeLen = Mathf.Max(0.12f, beamLen - 0.03f);
                Vector3 mid = startPt + (diff / beamLen) * (safeLen * 0.5f);
                float vertWidth = Mathf.Min(ph * 0.62f, safeLen * 0.65f);
                float diagWidth = 0.5f * (pw * 0.92f + vertWidth) * 0.80f;

                if (beamIdx + ribbonsPerPane <= _beamPoses.Length)
                {
                    _beamPrimarySlots[activeBeamsForMotes++] = beamIdx;
                    _beamPoses[beamIdx++] = new SunTransformPose
                    {
                        active = true,
                        localPosition = mid,
                        localRotation = rotHoriz,
                        localScale = new Vector3(pw * 0.94f, safeLen, 1f),
                        isBackWall = false
                    };
                    _beamPoses[beamIdx++] = new SunTransformPose
                    {
                        active = true,
                        localPosition = mid,
                        localRotation = rotVert,
                        localScale = new Vector3(vertWidth, safeLen, 1f),
                        isBackWall = false
                    };
                    if (ribbonsPerPane >= 3)
                    {
                        _beamPoses[beamIdx++] = new SunTransformPose
                        {
                            active = true,
                            localPosition = mid,
                            localRotation = rotDiag,
                            localScale = new Vector3(diagWidth, safeLen, 1f),
                            isBackWall = false
                        };
                    }
                }
            }

            // 9. Refined 8 Floating Backlit Golden Dust Motes (5.0-8.4mm diameter) inside the active sunbeam shafts!
            int moteIdx = 0;
            int targetMotes = Mathf.Min(XiangYangConstants.ActiveDustMoteCountTarget, _motePoses.Length);
            if (activeBeamsForMotes > 0)
            {
                for (int m = 0; m < targetMotes; ++m)
                {
                    int bSlot = _beamPrimarySlots[m % activeBeamsForMotes];
                    SunTransformPose bp = _beamPoses[bSlot];
                    if (!bp.active) continue;

                    float paneW = bp.localScale.x;
                    float bLen = bp.localScale.y;
                    float paneH = _beamPoses[bSlot + 1].localScale.x;

                    // Deterministic golden-ratio spread along and across the volumetric beam
                    float fAlong = ((m * 0.6180339887f) % 1.0f) - 0.5f;   // -0.5 .. +0.5
                    float fSide = (((m * 0.3819660113f + 0.17f) % 1.0f) - 0.5f) * 0.65f;
                    float fPerp = (((m * 0.7548776662f + 0.31f) % 1.0f) - 0.5f) * 0.55f;

                    Vector3 pos = bp.localPosition
                        + upAxis * (fAlong * bLen * 0.78f)
                        + sideAxis * (fSide * paneW)
                        + perpAxis * (fPerp * paneH);

                    // Clamp cleanly above floor & inside room walls
                    pos.x = Mathf.Clamp(pos.x, floorMinX + 0.08f, floorMaxX - 0.08f);
                    pos.y = Mathf.Clamp(pos.y, 0.22f, XiangYangConstants.RoomHeight - 0.25f);
                    pos.z = Mathf.Clamp(pos.z, floorMinZ + 0.08f, XiangYangConstants.WindowPlaneZ - 0.12f);

                    float sz = 0.0050f + (m % 3) * 0.0017f; // 5.0mm .. 8.4mm delicate sunlit dust motes
                    _motePoses[moteIdx++] = new SunTransformPose
                    {
                        active = true,
                        localPosition = pos,
                        localRotation = Quaternion.identity,
                        localScale = Vector3.one * sz,
                        isBackWall = false
                    };
                }
            }

            _activeSlabCount = slabIdx;
            _activeBeamRibbonCount = beamIdx;
            _activeDustMoteCount = moteIdx;
        }

        private static void ComputeMovingFurnitureShadowPose(
            Vector3 toSun,
            float receiverHeight,
            float furnMinX, float furnMaxX,
            float furnMinZ, float furnMaxZ,
            float floorMinX, float floorMaxX,
            float floorMinZ, float floorMaxZ,
            float floorLitMinX, float floorLitMaxX,
            float floorLitMinZ, float floorLitMaxZ,
            out SunTransformPose pose)
        {
            pose = default;
            float invY = 1.0f / Mathf.Max(toSun.y, 0.08f);
            float offsetX = -toSun.x * receiverHeight * invY;
            float offsetZ = -toSun.z * receiverHeight * invY;

            // Project tabletop rectangle along sunlight ray onto floor (y = 0.019m, cleanly above floor sun patch at 0.016m)
            float cx = 0.5f * (furnMinX + furnMaxX) + offsetX;
            float cz = 0.5f * (furnMinZ + furnMaxZ) + offsetZ;
            // Pad softly (1.22x) to compensate for ContactShadowSoft.png's smooth Gaussian edge falloff
            float halfW = 0.5f * (furnMaxX - furnMinX) * 1.22f;
            float halfD = 0.5f * (furnMaxZ - furnMinZ) * 1.22f;

            float x0 = Mathf.Max(cx - halfW, Mathf.Max(floorMinX, floorLitMinX - 0.08f));
            float x1 = Mathf.Min(cx + halfW, Mathf.Min(floorMaxX, floorLitMaxX + 0.08f));
            float z0 = Mathf.Max(cz - halfD, Mathf.Max(floorMinZ, floorLitMinZ - 0.08f));
            float z1 = Mathf.Min(cz + halfD, Mathf.Min(floorMaxZ, floorLitMaxZ + 0.08f));

            float w = x1 - x0;
            float d = z1 - z0;
            if (w < 0.10f || d < 0.10f)
                return;

            pose = new SunTransformPose
            {
                active = true,
                localPosition = new Vector3(0.5f * (x0 + x1), 0.019f, 0.5f * (z0 + z1)),
                localRotation = Quaternion.identity,
                localScale = new Vector3(w, 1f, d),
                isBackWall = false
            };
        }

        private void EmitHorizontalSlabPose(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeY,
            float clipMinX, float clipMaxX,
            float clipMinZ, float clipMaxZ,
            float minArea,
            ref int slabIdx)
        {
            if (slabIdx >= _slabPoses.Length) return;
            if (rayDir.y >= -0.015f || ap.maxY <= planeY + 0.005f) return;

            float botY = Mathf.Max(ap.minY, planeY + 0.002f);
            float topY = ap.maxY;
            if (topY <= botY + 0.002f) return;

            float invRayY = 1.0f / rayDir.y;
            float tBot = (planeY - botY) * invRayY;
            float tTop = (planeY - topY) * invRayY;

            _polyA[0] = new Vector2(ap.minX + rayDir.x * tBot, XiangYangConstants.WindowPlaneZ + rayDir.z * tBot);
            _polyA[1] = new Vector2(ap.maxX + rayDir.x * tBot, XiangYangConstants.WindowPlaneZ + rayDir.z * tBot);
            _polyA[2] = new Vector2(ap.maxX + rayDir.x * tTop, XiangYangConstants.WindowPlaneZ + rayDir.z * tTop);
            _polyA[3] = new Vector2(ap.minX + rayDir.x * tTop, XiangYangConstants.WindowPlaneZ + rayDir.z * tTop);

            int n = ClipPolygon2DRect(4, clipMinX, clipMaxX, clipMinZ, clipMaxZ);
            if (n < 3) return;

            float area = ComputePolygonArea2D(_polyA, n);
            if (area < minArea) return;

            // Align slab local +Z along horizontal sun-ray direction so mullion shadows run exactly parallel to rays!
            float hLen = Mathf.Sqrt(rayDir.x * rayDir.x + rayDir.z * rayDir.z);
            Vector2 uDir = hLen > 1e-4f ? new Vector2(rayDir.x / hLen, rayDir.z / hLen) : new Vector2(0f, -1f);
            Vector2 vDir = new Vector2(-uDir.y, uDir.x);

            float uMin = float.MaxValue, uMax = float.MinValue;
            float vMin = float.MaxValue, vMax = float.MinValue;
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < n; ++i)
            {
                Vector2 p = _polyA[i];
                centroid += p;
                float u = p.x * uDir.x + p.y * uDir.y;
                float v = p.x * vDir.x + p.y * vDir.y;
                if (u < uMin) uMin = u;
                if (u > uMax) uMax = u;
                if (v < vMin) vMin = v;
                if (v > vMax) vMax = v;
            }
            centroid /= n;

            float uLen = uMax - uMin;
            float vLen = vMax - vMin;
            if (uLen < 0.03f || vLen < 0.03f) return;

            // Keep OBB strictly inside receiver rectangle bounds (zero wall/furniture overhang!)
            Vector2 center = uDir * (0.5f * (uMin + uMax)) + vDir * (0.5f * (vMin + vMax));
            float absUx = Mathf.Abs(uDir.x), absUy = Mathf.Abs(uDir.y);
            float absVx = Mathf.Abs(vDir.x), absVy = Mathf.Abs(vDir.y);
            float halfX = 0.5f * (uLen * absUx + vLen * absVx);
            float halfZ = 0.5f * (uLen * absUy + vLen * absVy);

            float rectW = clipMaxX - clipMinX;
            float rectD = clipMaxZ - clipMinZ;
            float fitScale = 1.0f;
            if (halfX * 2f > rectW) fitScale = Mathf.Min(fitScale, rectW / (halfX * 2f));
            if (halfZ * 2f > rectD) fitScale = Mathf.Min(fitScale, rectD / (halfZ * 2f));
            uLen *= fitScale;
            vLen *= fitScale;
            halfX *= fitScale;
            halfZ *= fitScale;

            center.x = Mathf.Clamp(center.x, clipMinX + halfX, clipMaxX - halfX);
            center.y = Mathf.Clamp(center.y, clipMinZ + halfZ, clipMaxZ - halfZ);
            if (float.IsNaN(center.x) || float.IsNaN(center.y)) center = centroid;

            _slabPoses[slabIdx++] = new SunTransformPose
            {
                active = true,
                localPosition = new Vector3(center.x, planeY, center.y),
                localRotation = Quaternion.LookRotation(new Vector3(uDir.x, 0f, uDir.y), Vector3.up),
                localScale = new Vector3(vLen, 1f, uLen),
                isBackWall = false
            };
        }

        private void EmitBackWallSlabPose(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeZ,
            float clipMinX, float clipMaxX,
            float clipMinY, float clipMaxY,
            ref int slabIdx)
        {
            if (slabIdx >= _slabPoses.Length || rayDir.z >= -0.02f) return;

            float t = (planeZ - XiangYangConstants.WindowPlaneZ) / rayDir.z;
            if (t <= 0.01f) return;

            float x0 = Mathf.Max(clipMinX, ap.minX + rayDir.x * t);
            float x1 = Mathf.Min(clipMaxX, ap.maxX + rayDir.x * t);
            float y0 = Mathf.Max(clipMinY, ap.minY + rayDir.y * t);
            float y1 = Mathf.Min(clipMaxY, ap.maxY + rayDir.y * t);

            float w = x1 - x0;
            float h = y1 - y0;
            if (w < 0.04f || h < 0.04f) return;

            // SunQuadXZ rotated +90 deg around X -> normal +Z (into room), local X = +X (width), local Z = -Y (height)
            _slabPoses[slabIdx++] = new SunTransformPose
            {
                active = true,
                localPosition = new Vector3(0.5f * (x0 + x1), 0.5f * (y0 + y1), planeZ),
                localRotation = Quaternion.Euler(90f, 0f, 0f),
                localScale = new Vector3(w, 1f, h),
                isBackWall = true
            };
        }

        private void EmitSideWallSlabPose(
            in ApertureRect ap,
            Vector3 rayDir,
            float planeX,
            Vector3 wallNormal,
            float clipMinZ, float clipMaxZ,
            float clipMinY, float clipMaxY,
            ref int slabIdx)
        {
            if (slabIdx >= _slabPoses.Length) return;

            float invRayX = 1.0f / rayDir.x;
            float tLeft = (planeX - ap.minX) * invRayX;
            float tRight = (planeX - ap.maxX) * invRayX;
            if (tLeft <= 0.01f && tRight <= 0.01f) return;

            float t0 = Mathf.Max(0.01f, Mathf.Min(tLeft, tRight));
            float t1 = Mathf.Max(0.01f, Mathf.Max(tLeft, tRight));
            if (t1 <= t0 + 0.005f) return;

            _polyA[0] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t0, ap.minY + rayDir.y * t0);
            _polyA[1] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t1, ap.minY + rayDir.y * t1);
            _polyA[2] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t1, ap.maxY + rayDir.y * t1);
            _polyA[3] = new Vector2(XiangYangConstants.WindowPlaneZ + rayDir.z * t0, ap.maxY + rayDir.y * t0);

            int n = ClipPolygon2DRect(4, clipMinZ, clipMaxZ, clipMinY, clipMaxY);
            if (n < 3) return;
            if (ComputePolygonArea2D(_polyA, n) < 0.012f) return;

            // Fit clean axis-aligned rectangle inside wall plane bounds (zero ceiling/floor poke-through!)
            float zMin = float.MaxValue, zMax = float.MinValue;
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < n; ++i)
            {
                Vector2 p = _polyA[i];
                if (p.x < zMin) zMin = p.x;
                if (p.x > zMax) zMax = p.x;
                if (p.y < yMin) yMin = p.y;
                if (p.y > yMax) yMax = p.y;
            }

            float dz = zMax - zMin;
            float dy = yMax - yMin;
            if (dz < 0.04f || dy < 0.04f) return;

            // SunQuadXZ with local +Y = wallNormal, local +Z = Vector3.up -> local +X = Cross(wallNormal, Vector3.up) = +/-Z!
            _slabPoses[slabIdx++] = new SunTransformPose
            {
                active = true,
                localPosition = new Vector3(planeX, 0.5f * (yMin + yMax), 0.5f * (zMin + zMax)),
                localRotation = Quaternion.LookRotation(Vector3.up, wallNormal),
                localScale = new Vector3(dz, 1f, dy),
                isBackWall = false
            };
        }

        private static float ComputePolygonArea2D(Vector2[] poly, int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; ++i)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % count];
                sum += a.x * b.y - b.x * a.y;
            }
            return Mathf.Abs(sum) * 0.5f;
        }
    }
}
