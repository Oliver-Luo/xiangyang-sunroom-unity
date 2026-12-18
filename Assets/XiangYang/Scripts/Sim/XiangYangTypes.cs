using System;
using UnityEngine;

namespace XiangYang.Sim
{
    public static class XiangYangConstants
    {
        // Compliance disclaimer (Fable R14 hard redline — always visible on HUD footer & README)
        public const string ComplianceDisclaimer = "天文几何日照模拟 · 仅供参考，不构成购房或建筑日照合规依据";

        // 1:1 Living Room Interior Geometry (RoomRoot local coordinates, floor center at (0, 0, 0))
        // Front panoramic window wall is at +Z (+2.20m), user stands at z_local = -0.95m facing +Z.
        public const float RoomWidth = 3.80f;
        public const float RoomDepth = 4.40f;
        public const float RoomHeight = 2.80f;
        public const float RoomHalfW = RoomWidth * 0.5f;   // 1.90m
        public const float RoomHalfD = RoomDepth * 0.5f;   // 2.20m

        // Front panoramic casement window on +Z wall (2.20m W x 1.60m H, sill 0.75m)
        public const float WindowWidth = 2.20f;
        public const float WindowHalfW = WindowWidth * 0.5f; // 1.10m
        public const float WindowSillY = 0.75f;
        public const float WindowLintelY = 2.35f;
        public const float WindowHeight = WindowLintelY - WindowSillY; // 1.60m
        public const float WindowPlaneZ = RoomHalfD; // +2.20m

        // Furniture receiver rectangles (shared between Scene Builder and Analytic SunPatchProjector)
        // 1. Modern 3-seater oatmeal linen hero sofa along left interior facing +X (Hero_Sofa scale 2.02)
        public const float SofaSeatY = 0.442f;
        public const float SofaMinX = -1.52f;
        public const float SofaMaxX = -0.90f;
        public const float SofaMinZ = -0.40f;
        public const float SofaMaxZ = 1.32f;

        // 2. Warm white-oak hero coffee table in front of sofa (Hero_CoffeeTable scale 1.08, tabletop y ~ 0.40m)
        public const float CoffeeTableTopY = 0.406f;
        public const float CoffeeTableMinX = -0.52f;
        public const float CoffeeTableMaxX = 0.08f;
        public const float CoffeeTableMinZ = 0.08f;
        public const float CoffeeTableMaxZ = 1.04f;

        // 3. Scandinavian oak work desk against right wall (top y = 0.75m)
        public const float WorkDeskTopY = 0.756f;
        public const float WorkDeskMinX = 1.19f;
        public const float WorkDeskMaxX = 1.81f;
        public const float WorkDeskMinZ = 0.36f;
        public const float WorkDeskMaxZ = 1.68f;

        // Dual SpatialCamera Layout (Full Space 1:1 Walk-In <-> Shared Space Tabletop Architectural Diorama)
        // Standing slightly back at z_room = -1.45m frames the full window, sunlit oak floor, woven rug, coffee table & sofa!
        public static readonly Vector3 FullRoomPos = new Vector3(0.0f, 0.0f, 1.45f);
        public const float FullRoomScale = 1.0f;
        // Ergonomic lower-right floating lectern angled gently toward viewer: 100% of buttons, 32pt conclusion & 19:00 fit comfortably inside 1:1 & 16:9 FOV
        // while keeping the entire sunlit rug, coffee table, sofa, plant, windowsill props & panoramic window unobstructed!
        public static readonly Vector3 FullHudPos = new Vector3(0.32f, 1.06f, 1.04f);
        public const float FullHudPitchDeg = 10.0f;
        public const float FullHudYawDeg = 13.0f;
        public const float FullHudScale = 0.78f;

        // Shared Space Constrained Volume: EXACT 0.90x uniform aspect ratio across X, Y, Z -> ZERO stretching!
        // Covers Unity X [-0.80, +0.80], Y [0.72, 1.92], Z [0.36, 1.64] -> Output 1.44m x 1.08m x 1.152m bold tabletop window!
        public static readonly Vector3 SharedVolumeCenter = new Vector3(0.0f, 1.32f, 1.00f);
        public static readonly Vector3 SharedVolumeDimensions = new Vector3(1.60f, 1.20f, 1.28f);
        public static readonly Vector3 SharedVolumeOutputDimensions = new Vector3(1.44f, 1.08f, 1.152f);

        // Re-centered strictly inside SharedVolume bounds (all room, plinth, opposite tower, arcs, halo & rotated HUD corners >= 2.2cm margin!)
        public static readonly Vector3 SharedRoomPos = new Vector3(0.0f, 1.15f, 0.960f);
        public const float SharedRoomScale = 0.22f;
        public static readonly Vector3 SharedHudPos = new Vector3(0.0f, 0.91f, 0.54f);
        public const float SharedHudPitchDeg = 18.0f;
        public const float SharedHudScale = 0.78f;

        // Brass 0-4m architectural floor depth ruler (in unobstructed oak/rug lane between Hero_Sofa and Hero_CoffeeTable)
        public const float FloorDepthRulerX = -0.715f;
        public const float FloorDepthRulerMaxMeters = 4.0f;

        // Fixed procedural mesh & Transform pool budgets (0 runtime Instantiate, 0 B GC during scrub)
        public const int MaxSharedMaterials = 36;
        public const int SunPatchQuadCapacity = 32; // 128 vertices, 64 triangles (kept for analytic telemetry compatibility)
        public const int SunBeamQuadCapacity = 16;  // 64 vertices, 32 triangles
        public const int SunSlabPoolCapacity = 24;  // 100% Transform-driven pre-baked unit sun patch slabs (3-pane mullion shadows!)
        public const int SunBeamRibbonPoolCapacity = 12; // 100% Transform-driven volumetric golden sunbeam curtains (3 panes x 3 ribbons + reserve)
        public const int SunDustMotePoolCapacity = 12;   // 100% Transform-driven backlit floating golden dust motes (pool=12, active=8 refined motes)
        public const int ActiveDustMoteCountTarget = 8;
        public const int SolarArcSegmentsPerCurve = 24;  // 3 curves (Winter/Equinox/Summer) x 24 = 72 capsules
        public const int MaxDaylightSpanSegments = 4;    // Segmented direct-sun timeline intervals (e.g. 3F morning + afternoon split)

        // Time-of-day scrubber range (Beijing Time, UTC+8)
        public const float MinScrubHour = 6.0f;
        public const float MaxScrubHour = 19.0f;
        public const int DaysInYear = 365;

        // Canonical solar term day-of-year (non-leap year: Jan 1 = 1)
        public const int DayWinterSolstice = 355; // Dec 21
        public const int DaySpringEquinox = 79;   // Mar 20
        public const int DaySummerSolstice = 172; // Jun 21
        public const int DayAutumnEquinox = 265;  // Sep 22

        // Default boot parameters: Beijing · South · 22F Unobstructed · Winter Solstice · 13:00
        public const int DefaultCityIndex = 0;        // 北京
        public const int DefaultOrientationIndex = 0; // 正南 (180°)
        public const int DefaultOcclusionIndex = 2;   // 高层开阔 22F (无遮挡)
        public const int DefaultDayOfYear = DayWinterSolstice;
        public const float DefaultBeijingHour = 13.0f;
    }

    [Serializable]
    public struct CitySpec
    {
        public string nameCn;
        public double latDeg;
        public double lonDeg;

        public CitySpec(string nameCn, double latDeg, double lonDeg)
        {
            this.nameCn = nameCn;
            this.latDeg = latDeg;
            this.lonDeg = lonDeg;
        }
    }

    [Serializable]
    public struct OrientationSpec
    {
        public string nameCn;
        public float azimuthDeg; // Compass azimuth the window faces outward toward (0=N, 90=E, 180=S, 270=W)

        public OrientationSpec(string nameCn, float azimuthDeg)
        {
            this.nameCn = nameCn;
            this.azimuthDeg = azimuthDeg;
        }
    }

    [Serializable]
    public struct OcclusionPreset
    {
        public string shortLabel;
        public string detailLabel;
        public int myFloor;
        public float myFloorElevationMeters;
        public int oppFloors;
        public float oppBuildingHeightMeters;
        public float oppBuildingDistanceMeters;
        public float oppBuildingHalfWidthMeters;

        public OcclusionPreset(
            string shortLabel,
            string detailLabel,
            int myFloor,
            float myFloorElevationMeters,
            int oppFloors,
            float oppBuildingHeightMeters,
            float oppBuildingDistanceMeters,
            float oppBuildingHalfWidthMeters)
        {
            this.shortLabel = shortLabel;
            this.detailLabel = detailLabel;
            this.myFloor = myFloor;
            this.myFloorElevationMeters = myFloorElevationMeters;
            this.oppFloors = oppFloors;
            this.oppBuildingHeightMeters = oppBuildingHeightMeters;
            this.oppBuildingDistanceMeters = oppBuildingDistanceMeters;
            this.oppBuildingHalfWidthMeters = oppBuildingHalfWidthMeters;
        }
    }

    [Serializable]
    public struct SolarPosition
    {
        public double altitudeDeg;
        public double azimuthDeg;        // 0=N, 90=E, 180=S, 270=W
        public double declinationDeg;
        public double equationOfTimeMin;
        public double trueSolarTimeMin;
        public double hourAngleDeg;
        public bool isAboveHorizon;
    }

    [Serializable]
    public struct SunTransformPose
    {
        public bool active;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;
        public bool isBackWall;
    }

    [Serializable]
    public struct SunPatchResult
    {
        public bool hasDirectSun;
        public bool isOccludedByOppositeBuilding;
        public float unoccludedWindowFraction;
        public float floorAreaSqm;
        public float wallAreaSqm;
        public float floorMaxDepthMeters;
        public bool sofaLit;
        public bool coffeeTableLit;
        public bool workDeskLit;
        public bool leftWallLit;
        public bool rightWallLit;
        public bool backWallLit;
        public bool isWestSunAlert;
        public Vector3 toSunRoomLocal;
        public int patchQuadCount;
        public int beamQuadCount;
        public int activeSlabCount;
        public int activeBeamRibbonCount;
        public int activeDustMoteCount;
    }

    [Serializable]
    public struct DailyDaylightMetrics
    {
        public float directSunHours;
        public float firstSunHour;
        public float lastSunHour;
        public bool hasAnyDirectSun;
        public bool everHitsSofa;
        public bool hasWestSunRisk;
        public double solarNoonBeijingHour;
        public double solarNoonAltitudeDeg;

        // Fixed zero-GC segmented direct-sun windows (handles opposite-building noon occlusion splits cleanly!)
        public int segmentCount;
        public float seg0Start, seg0End;
        public float seg1Start, seg1End;
        public float seg2Start, seg2End;
        public float seg3Start, seg3End;

        public void GetSegment(int index, out float startHour, out float endHour)
        {
            switch (index)
            {
                case 0: startHour = seg0Start; endHour = seg0End; return;
                case 1: startHour = seg1Start; endHour = seg1End; return;
                case 2: startHour = seg2Start; endHour = seg2End; return;
                case 3: startHour = seg3Start; endHour = seg3End; return;
                default: startHour = 0f; endHour = 0f; return;
            }
        }

        public void SetSegment(int index, float startHour, float endHour)
        {
            switch (index)
            {
                case 0: seg0Start = startHour; seg0End = endHour; break;
                case 1: seg1Start = startHour; seg1End = endHour; break;
                case 2: seg2Start = startHour; seg2End = endHour; break;
                case 3: seg3Start = startHour; seg3End = endHour; break;
            }
        }
    }

    public enum DaylightGrade
    {
        C = 0,
        B = 1,
        A = 2,
        S = 3
    }

    public enum WestSunLoadLevel
    {
        Low = 0,
        Moderate = 1,
        High = 2
    }

    /// <summary>
    /// Precomputed year-round homebuyer daylight rating & practical advice for the current (city, orientation, floor)
    /// preset. Pure value struct (0 heap allocation).
    /// </summary>
    [Serializable]
    public struct SunlightBuyerReport
    {
        public DaylightGrade grade;
        public int score;                      // 0..100 transparent heuristic index
        public float winterDirectHours;        // Dec 21 full-day direct sunlight hours
        public float winterPeakDepthMeters;    // Dec 21 peak direct floor penetration depth
        public int winterSegmentCount;         // >= 2 indicates midday opposite-building occlusion split
        public bool winterSofaLit;
        public float bestQuiltStartHour;       // Longest continuous sunlit window (hours, Beijing time)
        public float bestQuiltEndHour;
        public bool hasQuiltWindow;
        public float summerWestHours;          // Jun 21 west-sun alert hours (az 225..310, alt <= 42 deg)
        public WestSunLoadLevel westSunLoad;
    }

    [Serializable]
    public struct SpaceModeTelemetry
    {
        public bool isSharedSpace;
        public string modeName;
        public string cameraModeName;
        public string activeCameraName;
        public bool windowOpen;
        public float roomScale;
        public bool ceilingVisible;
        public Vector3 dimensions;
        public Vector3 outputDimensions;
        public string reason;
    }

    public static class XiangYangCatalog
    {
        // Pure city coordinate table (8 iconic Chinese cities — ZERO maps, ZERO network)
        public static readonly CitySpec[] Cities =
        {
            new CitySpec("北京", 39.9042, 116.4074),
            new CitySpec("上海", 31.2304, 121.4737),
            new CitySpec("广州", 23.1291, 113.2644),
            new CitySpec("深圳", 22.5431, 114.0579),
            new CitySpec("成都", 30.5728, 104.0668),
            new CitySpec("哈尔滨", 45.8038, 126.5349),
            new CitySpec("乌鲁木齐", 43.8256, 87.6168),
            new CitySpec("拉萨", 29.6500, 91.1700),
        };

        public static readonly OrientationSpec[] Orientations =
        {
            new OrientationSpec("正南", 180f),
            new OrientationSpec("东南", 135f),
            new OrientationSpec("西南", 225f),
            new OrientationSpec("正西", 270f),
            new OrientationSpec("正东", 90f),
        };

        // 3 instant architectural floor / neighbor occlusion presets (3.0m floor-to-floor height)
        public static readonly OcclusionPreset[] Occlusions =
        {
            new OcclusionPreset("低层3F",  "低层遮挡 3F (对面18层·距25m)",  3,  6.0f, 18, 54.0f, 25.0f, 18.0f),
            new OcclusionPreset("中层10F", "中层标准 10F (对面18层·距35m)", 10, 27.0f, 18, 54.0f, 35.0f, 18.0f),
            new OcclusionPreset("高层22F", "高层开阔 22F (无遮挡)",         22, 63.0f, 18, 54.0f, 35.0f, 18.0f),
        };
    }
}
