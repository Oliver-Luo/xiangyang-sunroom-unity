using System;
using System.Globalization;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;
using UnityEngine;
using XiangYang.Sim;

namespace XiangYang.Visual
{
    /// <summary>
    /// Master runtime controller for 《向阳》(XiangYang / Sunroom) on PICO SpatialAdapter 6.3.0.
    /// - Drives exact NOAA double-precision solar astronomy across 8 Chinese cities, 5 orientations, 3 floor presets.
    /// - Updates pre-allocated analytic SunPatch & Volumetric SunBeam meshes with strictly 0 B GC during scrub.
    /// - Orchestrates Dual SpatialCamera transitions between 1:1 Walk-In Full Space (Unconstrained)
    ///   and Tabletop Architectural Cutaway Diorama + 3D Solar Path Arc Shared Space (Constrained, 1:1 aspect).
    /// - Zero runtime Instantiate(), zero material cloning, zero custom HLSL, zero network access.
    /// </summary>
    public sealed class XiangYangController : MonoBehaviour
    {
        [Header("Dual SpatialCameras (Full 1:1 Room <-> Shared Tabletop Diorama)")]
        public SpatialCamera fullSpaceCamera;
        public SpatialCamera sharedSpaceCamera;

        [Header("Room & Diorama Hierarchy")]
        public Transform roomRoot;
        public GameObject ceilingAndBackWallRoot;
        public GameObject dioramaPlinthRoot;
        public GameObject dioramaSectionCapsRoot;
        public GameObject exteriorCourtyardStripGo;
        public GameObject skyBackdropRoot;
        public MeshRenderer[] skyBackdropRenderers;
        public MeshRenderer[] roomWallMoodRenderers;
        public MeshRenderer wallLeftRenderer;
        public MeshRenderer wallRightRenderer;
        public MeshRenderer wallBackRenderer;
        public MeshRenderer ceilingRenderer;
        public MeshRenderer[] windowWallRenderers;

        [Header("100% Transform-Driven Sun Patch Slabs, Volumetric Beam Ribbons, Moving Shadows & Dust Motes")]
        public Transform[] sunPatchSlabTransforms;
        public MeshRenderer[] sunPatchSlabRenderers;
        public Transform[] sunBeamRibbonTransforms;
        public MeshRenderer[] sunBeamRibbonRenderers;
        public Transform[] sunDustMoteTransforms;
        public Transform movingShadowCoffeeTableTr;
        public Transform movingShadowWorkDeskTr;

        [Header("0-4m Brass Architectural Floor Depth Ruler")]
        public GameObject floorDepthRulerRoot;
        public Transform depthRulerFillTr;
        public Transform depthRulerMarkerTr;
        public Transform depthRulerRefMarkerTr;
        public Transform depthRulerRefSpanTr;

        [Header("Opposite Neighboring Building")]
        public Transform oppositeBuildingRoot;
        public Transform oppositeBuildingBodyTr;
        public Transform oppositeBuildingRoofTr;

        [Header("3D Solar Path Arc & Sun Orb")]
        public Transform solarArcRoot;
        public Transform[] winterArcSegments;
        public Transform[] equinoxArcSegments;
        public Transform[] summerArcSegments;
        public Transform sunOrbTr;
        public Transform sunOrbHaloTr;
        public Transform sunRayTr;
        public MeshRenderer sunRayRenderer;

        [Header("Floating 3D Architectural HUD Deck")]
        public Transform hudRoot;
        public Transform dateTrackTr;
        public Transform dateBeadTr;
        public Transform timeTrackTr;
        public Transform timeBeadTr;
        public Transform daylightSpanBarTr;
        public Transform[] daylightSpanBarTrs;
        public SpatialAdapterNativeText txtHeader;
        public SpatialAdapterNativeText txtMetrics;
        public SpatialAdapterNativeText txtBtnCity;
        public SpatialAdapterNativeText txtBtnOrientation;
        public SpatialAdapterNativeText txtBtnOcclusion;
        public SpatialAdapterNativeText txtBtnAutoPlay;
        public SpatialAdapterNativeText txtBtnSpace;
        public SpatialAdapterNativeText txtBtnTermWinter;
        public SpatialAdapterNativeText txtBtnTermSpring;
        public SpatialAdapterNativeText txtBtnTermSummer;
        public SpatialAdapterNativeText txtBtnTermAutumn;
        public SpatialAdapterNativeText txtBtnSolsticeToggle;
        public SpatialAdapterNativeText txtTimeStart;
        public SpatialAdapterNativeText txtTimeEnd;
        public SpatialAdapterNativeText txtDisclaimer;
        public SpatialAdapterNativeText[] allHudNativeTexts;
        public MeshRenderer btnAutoPlayBorderRenderer;
        public MeshRenderer btnSpaceBorderRenderer;
        public MeshRenderer btnSolsticeToggleBorderRenderer;
        public MeshRenderer[] termButtonBorderRenderers; // 0=Winter, 1=Spring, 2=Summer, 3=Autumn

        [Header("Right-Wall Architectural Buyer Daylight Rating Plaque")]
        public GameObject wallRatingBoardRoot;
        public MeshRenderer wallRatingAccentBarRenderer;
        public SpatialAdapterNativeText txtBoardTitle;
        public SpatialAdapterNativeText txtBoardGrade;
        public SpatialAdapterNativeText txtBoardQuilt;
        public SpatialAdapterNativeText txtBoardAdvice;

        [Header("Shared Pre-Baked Materials (0 Material Cloning)")]
        public Material matWallSunlit;
        public Material matWallSunset;
        public Material matWallShade;
        public Material matSkyDawn;
        public Material matSkyNoon;
        public Material matSkySunset;
        public Material matSkyDusk;
        public Material matSunPatchGold;
        public Material matSunPatchSunset;
        public Material matSunBeamShaft;
        public Material matSunBeamSunset;
        public Material matSolarArcWinter;
        public Material matHudAccentGold;
        public Material matHudAccentCyan;
        public Material matHudBorder;

        // Pre-cached zero-GC UI labels (eliminates continuous-drag & button-refresh string allocations!)
        private static readonly string[] CachedCityBtnLabels =
        {
            "城市: 北京", "城市: 上海", "城市: 广州", "城市: 深圳",
            "城市: 成都", "城市: 哈尔滨", "城市: 乌鲁木齐", "城市: 拉萨"
        };

        private static readonly string[] CachedOrientBtnLabels =
        {
            "朝向: 正南", "朝向: 东南", "朝向: 西南", "朝向: 正西", "朝向: 正东"
        };

        private static readonly string[] CachedOccBtnLabels =
        {
            "楼层: 低层3F", "楼层: 中层10F", "楼层: 高层22F"
        };

        private static readonly string[] CachedOccHeaderTags =
        {
            "3F(距25m)", "10F(距35m)", "22F(无遮挡)"
        };

        private static readonly string[] DragHeroStatusLabels =
        {
            "对面楼遮挡 · 当前无直射",
            "地面无直射 · 松手看详情",
            "午后西晒 · 沙发有直射",
            "午后西晒 · 室内有直射",
            "阳光深入客厅 · 沙发有阳光",
            "阳光照到茶几 · 室内明亮",
            "阳光停在窗边 · 松手看进深",
            "地面无直射 · 墙面受光"
        };

        private static readonly int[] CanonicalSolarTerms =
        {
            XiangYangConstants.DaySpringEquinox,   // 79
            XiangYangConstants.DaySummerSolstice,  // 172
            XiangYangConstants.DayAutumnEquinox,   // 265
            XiangYangConstants.DayWinterSolstice   // 355
        };

        private const string SolsticeBtnWinterLabel = "冬夏瞬切: 冬";
        private const string SolsticeBtnSummerLabel = "冬夏瞬切: 夏";
        private const string SolsticeBtnNeutralLabel = "冬至↔夏至";

        // Core zero-GC analytic projector
        private readonly SunPatchProjector _projector = new SunPatchProjector();
        private readonly Vector3[] _arcSampleScratch = new Vector3[XiangYangConstants.SolarArcSegmentsPerCurve + 1];
        private readonly Vector3[] _moteBasePositions = new Vector3[XiangYangConstants.SunDustMotePoolCapacity];
        private readonly string[] _hudTextMirror = new string[19];

        // Current simulation state
        private int _cityIndex = XiangYangConstants.DefaultCityIndex;
        private int _orientationIndex = XiangYangConstants.DefaultOrientationIndex;
        private int _occlusionIndex = XiangYangConstants.DefaultOcclusionIndex;
        private int _dayOfYear = XiangYangConstants.DefaultDayOfYear;
        private float _beijingHour = XiangYangConstants.DefaultBeijingHour;
        private bool _isSharedSpace;
        private bool _autoPlay;
        private bool _hudDetached;
        private bool _initialized;
        private bool _isScrubDragging;
        private int _lastDragStatusIndex = -1;
        private float _sharedRoomYawDeg;

        // Reference depth marker for instant winter-vs-summer comparison on the brass floor ruler
        private bool _hasReferenceDepth;
        private float _referenceDepthMeters;
        private string _referenceTermTag = "对照";

        // Visual proxy opposite-building geometry in RoomRoot local space (for Shared ray interception)
        private float _oppVisualDist = 3.30f;
        private float _oppVisualHalfW = 5.50f;
        private float _oppVisualHalfD = 0.425f;
        private float _oppVisualTopY = 4.0f;

        // Cached evaluation outputs
        private SolarPosition _currentSolar;
        private SunPatchResult _currentPatch;
        private DailyDaylightMetrics _dailyMetrics;
        private SunlightBuyerReport _buyerReport;
        private int _cachedDailyKey = -1;
        private int _cachedArcKey = -1;
        private int _cachedBuyerReportKey = -1;

        // Dirty keys & zero-GC delayed NativeText re-flush counters (prevents SpatialAdapter blank labels on boot/switch)
        private int _lastHudQuantizedKey = -1;
        private int _hudForceFlushFramesA = -1;
        private int _hudForceFlushFramesB = -1;
        private float _lastSpaceToggleUnscaledTime = -10f;
        private const float SpaceToggleDebounceSec = 0.35f;

        // Scientific 14s seasonal timelapse: time-of-day locked + 0.6s pauses at all 4 solstices/equinoxes
        private const float AutoPlayPauseSec = 0.60f;
        private const float AutoPlayDaysPerSec = 365.0f / (14.0f - 4.0f * AutoPlayPauseSec); // ~31.465 d/s -> exact 14.0s/year
        private float _autoPlayDayFloat = XiangYangConstants.DefaultDayOfYear;
        private float _autoPlayPauseTimer;
        private int _lastAutoPlayPausedTermDay = -1;
        private int _postLoadInstantiateCount;

        public event Action<SpaceModeTelemetry> OnSpaceModeChanged;

        // Public read-only accessors
        public bool IsInitialized => _initialized;
        public bool IsSharedSpace => _isSharedSpace;
        public bool IsAutoPlay => _autoPlay;
        public SpatialCamera ActiveSpaceCamera => _isSharedSpace ? sharedSpaceCamera : fullSpaceCamera;
        public int CityIndex => _cityIndex;
        public int OrientationIndex => _orientationIndex;
        public int OcclusionIndex => _occlusionIndex;
        public int DayOfYear => _dayOfYear;
        public float BeijingHour => _beijingHour;
        public CitySpec CurrentCity => XiangYangCatalog.Cities[_cityIndex];
        public OrientationSpec CurrentOrientation => XiangYangCatalog.Orientations[_orientationIndex];
        public OcclusionPreset CurrentOcclusion => XiangYangCatalog.Occlusions[_occlusionIndex];
        public SolarPosition CurrentSolar => _currentSolar;
        public SunPatchResult CurrentPatch => _currentPatch;
        public DailyDaylightMetrics CurrentDailyMetrics => _dailyMetrics;
        public SunlightBuyerReport CurrentBuyerReport => _buyerReport;
        public SunTransformPose CoffeeTableShadowPose => _projector.CoffeeTableShadowPose;
        public SunTransformPose WorkDeskShadowPose => _projector.WorkDeskShadowPose;
        public int PostLoadInstantiateCount => _postLoadInstantiateCount;
        public string CurrentDisclaimerText { get; private set; }
        public bool IsScrubDragging => _isScrubDragging;
        public bool HasReferenceDepth => _hasReferenceDepth;
        public float ReferenceDepthMeters => _referenceDepthMeters;
        public string ReferenceTermTag => _referenceTermTag;

        private void Start()
        {
            InitializeInternal(syncBackend: true);
        }

        /// <summary>
        /// Allows Editor batchmode verifier to initialize and exercise the live scene controller cleanly.
        /// </summary>
        public void InitializeForHeadlessVerification()
        {
            InitializeInternal(syncBackend: false);
        }

        private void InitializeInternal(bool syncBackend)
        {
            _cityIndex = XiangYangConstants.DefaultCityIndex;
            _orientationIndex = XiangYangConstants.DefaultOrientationIndex;
            _occlusionIndex = XiangYangConstants.DefaultOcclusionIndex;
            _dayOfYear = XiangYangConstants.DefaultDayOfYear;
            _beijingHour = XiangYangConstants.DefaultBeijingHour;
            _autoPlayDayFloat = _dayOfYear;
            _autoPlayPauseTimer = 0f;
            _lastAutoPlayPausedTermDay = -1;
            _isSharedSpace = false;
            _autoPlay = false;
            _hudDetached = false;
            _isScrubDragging = false;
            _lastDragStatusIndex = -1;
            _sharedRoomYawDeg = 0f;
            _hasReferenceDepth = false;
            _referenceDepthMeters = 0f;
            _referenceTermTag = "对照";
            _cachedDailyKey = -1;
            _cachedArcKey = -1;
            _cachedBuyerReportKey = -1;
            _lastHudQuantizedKey = -1;

            if (txtDisclaimer != null)
            {
                txtDisclaimer.Text = XiangYangConstants.ComplianceDisclaimer;
                CurrentDisclaimerText = XiangYangConstants.ComplianceDisclaimer;
            }

            ApplySpaceModeLayout();
            UpdateOppositeBuildingVisual();
            RebuildDailyMetricsIfDirty();
            RebuildBuyerReportIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: syncBackend);
            RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
            ScheduleHudForceFlush();

            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
                return;

            // Zero-GC frame-countdown NativeText force-flush (+3 and +12 rendered frames after boot/scenario/mode change)
            bool triggerHudFlush = false;
            if (_hudForceFlushFramesA > 0)
            {
                _hudForceFlushFramesA--;
                if (_hudForceFlushFramesA == 0)
                    triggerHudFlush = true;
            }
            if (_hudForceFlushFramesB > 0)
            {
                _hudForceFlushFramesB--;
                if (_hudForceFlushFramesB == 0)
                    triggerHudFlush = true;
            }
            if (triggerHudFlush)
            {
                RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: true);
            }

            // Gentle backlit dust-mote float inside active volumetric sunbeams (0 B GC)
            if (Application.isPlaying && _currentPatch.hasDirectSun && sunDustMoteTransforms != null)
            {
                float t = Time.time;
                int count = Mathf.Min(_currentPatch.activeDustMoteCount, sunDustMoteTransforms.Length);
                for (int i = 0; i < count; ++i)
                {
                    Transform mote = sunDustMoteTransforms[i];
                    if (mote == null) continue;
                    Vector3 b = _moteBasePositions[i];
                    float phase = i * 1.17f;
                    mote.localPosition = new Vector3(
                        b.x + Mathf.Sin(t * 0.55f + phase) * 0.014f,
                        b.y + Mathf.Sin(t * 0.80f + phase * 1.3f) * 0.022f,
                        b.z + Mathf.Cos(t * 0.45f + phase * 0.7f) * 0.012f);
                }
            }

            if (!_autoPlay)
                return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_autoPlayPauseTimer > 0f)
            {
                _autoPlayPauseTimer -= dt;
                return;
            }

            // Scientific 14-second 1-year seasonal tide timelapse:
            // Beijing time-of-day stays strictly LOCKED while date sweeps 365 days with 0.6s solstice/equinox pauses!
            float prevDayFloat = _autoPlayDayFloat;
            float nextDayFloat = prevDayFloat + dt * AutoPlayDaysPerSec;

            // Check if this step crossed any canonical solstice/equinox (79, 172, 265, 355)
            int hitTerm = FindCrossedSolarTerm(prevDayFloat, nextDayFloat);
            if (hitTerm > 0 && hitTerm != _lastAutoPlayPausedTermDay)
            {
                _autoPlayDayFloat = hitTerm;
                _dayOfYear = hitTerm;
                _autoPlayPauseTimer = AutoPlayPauseSec;
                _lastAutoPlayPausedTermDay = hitTerm;
                RebuildDailyMetricsIfDirty();
                RebuildSolarArcsIfDirty();
                ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: true);
                RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
                return;
            }

            if (nextDayFloat > XiangYangConstants.DaysInYear)
            {
                nextDayFloat -= XiangYangConstants.DaysInYear;
                _lastAutoPlayPausedTermDay = -1;
            }
            _autoPlayDayFloat = nextDayFloat;

            int newDay = Mathf.Clamp(Mathf.RoundToInt(_autoPlayDayFloat), 1, XiangYangConstants.DaysInYear);
            if (newDay != _dayOfYear)
            {
                _dayOfYear = newDay;
                RebuildDailyMetricsIfDirty();
                RebuildSolarArcsIfDirty();
                ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: true);
                UpdateZeroGcDragHudStatus();
            }
        }

        private static int FindCrossedSolarTerm(float prevDay, float nextDay)
        {
            for (int i = 0; i < CanonicalSolarTerms.Length; ++i)
            {
                int term = CanonicalSolarTerms[i];
                if (prevDay < term && nextDay >= term)
                    return term;
                // Handle wraparound past Dec 31 -> Jan 1
                if (nextDay > XiangYangConstants.DaysInYear)
                {
                    float wrapped = nextDay - XiangYangConstants.DaysInYear;
                    if (wrapped >= term)
                        return term;
                }
            }
            return -1;
        }

        private void ScheduleHudForceFlush()
        {
            if (!Application.isPlaying) return;
            _hudForceFlushFramesA = 3;
            _hudForceFlushFramesB = 12;
        }

        // =========================================================================
        // Parameter Mutators (City / Orientation / Occlusion / Date / Time / Play)
        // =========================================================================

        public void CycleCity()
        {
            SetCityIndex((_cityIndex + 1) % XiangYangCatalog.Cities.Length);
        }

        public void SetCityIndex(int index)
        {
            int clamped = ((index % XiangYangCatalog.Cities.Length) + XiangYangCatalog.Cities.Length) % XiangYangCatalog.Cities.Length;
            _cityIndex = clamped;
            _hasReferenceDepth = false;
            _referenceDepthMeters = 0f;
            _referenceTermTag = "对照";
            _cachedDailyKey = -1;
            _cachedArcKey = -1;
            _cachedBuyerReportKey = -1;
            RebuildDailyMetricsIfDirty();
            RebuildBuyerReportIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            RefreshHudTextAndHighlights(force: true);
        }

        public void CycleOrientation()
        {
            SetOrientationIndex((_orientationIndex + 1) % XiangYangCatalog.Orientations.Length);
        }

        public void SetOrientationIndex(int index)
        {
            int clamped = ((index % XiangYangCatalog.Orientations.Length) + XiangYangCatalog.Orientations.Length) % XiangYangCatalog.Orientations.Length;
            _orientationIndex = clamped;
            _hasReferenceDepth = false;
            _referenceDepthMeters = 0f;
            _referenceTermTag = "对照";
            _cachedDailyKey = -1;
            _cachedArcKey = -1;
            _cachedBuyerReportKey = -1;
            RebuildDailyMetricsIfDirty();
            RebuildBuyerReportIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            RefreshHudTextAndHighlights(force: true);
        }

        public void CycleOcclusion()
        {
            SetOcclusionIndex((_occlusionIndex + 1) % XiangYangCatalog.Occlusions.Length);
        }

        public void SetOcclusionIndex(int index)
        {
            int clamped = ((index % XiangYangCatalog.Occlusions.Length) + XiangYangCatalog.Occlusions.Length) % XiangYangCatalog.Occlusions.Length;
            if (clamped != _occlusionIndex)
            {
                if (_currentPatch.hasDirectSun && _currentPatch.floorMaxDepthMeters > 0.05f)
                {
                    _hasReferenceDepth = true;
                    _referenceDepthMeters = _currentPatch.floorMaxDepthMeters;
                    _referenceTermTag = "原楼层";
                }
                else
                {
                    _hasReferenceDepth = false;
                    _referenceDepthMeters = 0f;
                    _referenceTermTag = "对照";
                }
            }
            _occlusionIndex = clamped;
            _cachedDailyKey = -1;
            _cachedBuyerReportKey = -1;
            UpdateOppositeBuildingVisual();
            RebuildDailyMetricsIfDirty();
            RebuildBuyerReportIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            RefreshHudTextAndHighlights(force: true);
        }

        public void BeginScrubDrag()
        {
            _isScrubDragging = true;
            _lastDragStatusIndex = -1;
        }

        public void EndScrubDrag()
        {
            if (!_isScrubDragging) return;
            _isScrubDragging = false;
            _lastDragStatusIndex = -1;
            RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
        }

        public void SetDepthReferenceMeters(float depthMeters, string label = "对照")
        {
            _hasReferenceDepth = depthMeters > 0.04f;
            _referenceDepthMeters = Mathf.Clamp(depthMeters, 0f, XiangYangConstants.RoomDepth);
            _referenceTermTag = string.IsNullOrEmpty(label) ? "对照" : label;
            _lastHudQuantizedKey = -1;
            UpdateFloorDepthRulerZeroGC();
            if (_initialized)
                RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
        }

        public void ClearDepthReference()
        {
            _hasReferenceDepth = false;
            _referenceDepthMeters = 0f;
            _referenceTermTag = "对照";
            _lastHudQuantizedKey = -1;
            UpdateFloorDepthRulerZeroGC();
            if (_initialized)
                RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
        }

        /// <summary>
        /// One-click Winter Solstice (Dec 21, day=355) <-> Summer Solstice (Jun 21, day=172) instant toggle.
        /// Strictly fixes city, room facing, True Solar Time, floor occlusion level, and user/camera pose.
        /// First tap from any non-winter day jumps to Winter Solstice (saving previous depth in the cyan reference marker);
        /// next tap flips to Summer Solstice (holding Winter's 4.38m on the cyan reference marker/rail while live beam snaps to 0.69m).
        /// </summary>
        public void ToggleSolsticeCompare()
        {
            _autoPlay = false;
            _isScrubDragging = false;
            _lastDragStatusIndex = -1;

            bool currentlyWinter = Math.Abs(_dayOfYear - XiangYangConstants.DayWinterSolstice) <= 2;
            int targetDay = currentlyWinter
                ? XiangYangConstants.DaySummerSolstice
                : XiangYangConstants.DayWinterSolstice;

            if (_currentPatch.hasDirectSun && _currentPatch.floorMaxDepthMeters > 0.05f)
            {
                _hasReferenceDepth = true;
                _referenceDepthMeters = _currentPatch.floorMaxDepthMeters;
                _referenceTermTag = ResolveTermReferenceTag(_dayOfYear);
            }
            else
            {
                _hasReferenceDepth = false;
                _referenceDepthMeters = 0f;
                _referenceTermTag = "对照";
            }

            CitySpec city = XiangYangCatalog.Cities[_cityIndex];
            double preservedTstMin = _currentSolar.trueSolarTimeMin;
            double solvedBeijingHour = SolarAstronomy.ComputeBeijingHourForTrueSolarTime(
                city.latDeg, city.lonDeg, targetDay, preservedTstMin);

            _dayOfYear = targetDay;
            _autoPlayDayFloat = targetDay;
            _beijingHour = Mathf.Clamp((float)solvedBeijingHour, XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour);
            _lastHudQuantizedKey = -1;

            RebuildDailyMetricsIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
        }

        private static string ResolveTermReferenceTag(int dayOfYear)
        {
            if (Math.Abs(dayOfYear - XiangYangConstants.DayWinterSolstice) <= 2) return "冬至";
            if (Math.Abs(dayOfYear - XiangYangConstants.DaySummerSolstice) <= 2) return "夏至";
            if (Math.Abs(dayOfYear - XiangYangConstants.DaySpringEquinox) <= 2) return "春分";
            if (Math.Abs(dayOfYear - XiangYangConstants.DayAutumnEquinox) <= 2) return "秋分";
            return "上次";
        }

        public void SetDayOfYear(int dayOfYear)
        {
            int clamped = Mathf.Clamp(dayOfYear, 1, XiangYangConstants.DaysInYear);
            if (!_isScrubDragging && Math.Abs(clamped - _dayOfYear) >= 20 &&
                _currentPatch.hasDirectSun && _currentPatch.floorMaxDepthMeters > 0.05f)
            {
                _hasReferenceDepth = true;
                _referenceDepthMeters = _currentPatch.floorMaxDepthMeters;
                _referenceTermTag = ResolveTermReferenceTag(_dayOfYear);
            }
            _dayOfYear = clamped;
            _autoPlayDayFloat = clamped;
            RebuildDailyMetricsIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            if (_isScrubDragging)
                UpdateZeroGcDragHudStatus();
            else
                RefreshHudTextAndHighlights(force: false);
        }

        public void SetBeijingHour(float hour)
        {
            _beijingHour = Mathf.Clamp(hour, XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour);
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            if (_isScrubDragging)
                UpdateZeroGcDragHudStatus();
            else
                RefreshHudTextAndHighlights(force: false);
        }

        public void ApplyScenario(int cityIdx, int orientIdx, int occIdx, int dayOfYear, float beijingHour, bool sharedSpace, string reason = "scenario")
        {
            _autoPlay = false;
            _isScrubDragging = false;
            _lastDragStatusIndex = -1;
            _sharedRoomYawDeg = 0f;
            _hudDetached = false;
            _hasReferenceDepth = false;
            _referenceDepthMeters = 0f;
            _referenceTermTag = "对照";
            _cityIndex = Mathf.Clamp(cityIdx, 0, XiangYangCatalog.Cities.Length - 1);
            _orientationIndex = Mathf.Clamp(orientIdx, 0, XiangYangCatalog.Orientations.Length - 1);
            _occlusionIndex = Mathf.Clamp(occIdx, 0, XiangYangCatalog.Occlusions.Length - 1);
            _dayOfYear = Mathf.Clamp(dayOfYear, 1, XiangYangConstants.DaysInYear);
            _autoPlayDayFloat = _dayOfYear;
            _beijingHour = Mathf.Clamp(beijingHour, 0f, 24f);
            _cachedDailyKey = -1;
            _cachedArcKey = -1;
            _cachedBuyerReportKey = -1;

            SetSpaceMode(sharedSpace, reason, forceEmit: true, invokeOsWindow: true);
            UpdateOppositeBuildingVisual();
            RebuildDailyMetricsIfDirty();
            RebuildBuyerReportIfDirty();
            RebuildSolarArcsIfDirty();
            ApplyScrubGeometryZeroGC(_dayOfYear, _beijingHour, syncMeshToBackend: Application.isPlaying);
            RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: true);
            ScheduleHudForceFlush();
        }

        /// <summary>
        /// Optional staging override used exclusively by ADB store-capture presets (e.g. 3/4 Shared closeup yaw
        /// or tucked cover HUD position). Leaves default user launch layout 100% untouched.
        /// </summary>
        public void ApplyCapturePoseOverrides(float sharedRoomYawDeg = 0f, bool tuckHudForCover = false)
        {
            _sharedRoomYawDeg = _isSharedSpace ? Mathf.Clamp(sharedRoomYawDeg, -22f, 22f) : 0f;
            if (roomRoot != null && _isSharedSpace)
            {
                roomRoot.rotation = Quaternion.Euler(0f, _sharedRoomYawDeg, 0f);
            }

            if (tuckHudForCover && hudRoot != null && !_isSharedSpace)
            {
                _hudDetached = true;
                hudRoot.position = new Vector3(0.56f, 0.92f, 1.06f);
                hudRoot.rotation = Quaternion.Euler(12.0f, 22.0f, 0f);
                hudRoot.localScale = Vector3.one * 0.64f;
            }
        }

        public void ToggleAutoPlay()
        {
            SetAutoPlay(!_autoPlay);
        }

        public void SetAutoPlay(bool enabled)
        {
            if (_autoPlay == enabled) return;
            _autoPlay = enabled;
            if (_autoPlay)
            {
                _autoPlayDayFloat = _dayOfYear;
                _autoPlayPauseTimer = 0f;
                // Mark current day as visited if starting right on a solstice so playback starts gliding immediately
                _lastAutoPlayPausedTermDay = _dayOfYear;
                _lastDragStatusIndex = -1;
            }
            RefreshHudTextAndHighlights(force: true);
        }

        public void MoveHudPanel(Vector3 newWorldPos)
        {
            if (hudRoot == null) return;
            _hudDetached = true;
            if (_isSharedSpace)
            {
                // Clamp cleanly inside Shared Volume box accounting for rotated HUD half-extents (X +-0.38, Y +-0.16, Z +-0.08)
                Vector3 c = XiangYangConstants.SharedVolumeCenter;
                Vector3 half = XiangYangConstants.SharedVolumeDimensions * 0.5f;
                newWorldPos.x = Mathf.Clamp(newWorldPos.x, c.x - (half.x - 0.39f), c.x + (half.x - 0.39f));
                newWorldPos.y = Mathf.Clamp(newWorldPos.y, c.y - (half.y - 0.18f), c.y + (half.y - 0.18f));
                newWorldPos.z = Mathf.Clamp(newWorldPos.z, c.z - (half.z - 0.10f), c.z + (half.z - 0.10f));
            }
            hudRoot.position = newWorldPos;
        }

        // =========================================================================
        // Dual SpatialCamera Switching (Shared Tabletop Diorama <-> Full 1:1 Room)
        // =========================================================================

        public bool ToggleSpaceMode(string reason = "ui_button", bool bypassDebounce = false, bool invokeOsWindow = true)
        {
            if (!bypassDebounce && Application.isPlaying &&
                (Time.unscaledTime - _lastSpaceToggleUnscaledTime) < SpaceToggleDebounceSec)
            {
                return false;
            }
            return SetSpaceMode(!_isSharedSpace, reason, forceEmit: false, invokeOsWindow: invokeOsWindow);
        }

        public bool SetSpaceMode(bool sharedSpace, string reason = "script", bool forceEmit = false, bool invokeOsWindow = true)
        {
            bool changed = _isSharedSpace != sharedSpace;
            if (!changed && !forceEmit)
                return false;

            _isSharedSpace = sharedSpace;
            if (Application.isPlaying)
                _lastSpaceToggleUnscaledTime = Time.unscaledTime;

            if (_isSharedSpace)
                _hudDetached = false;
            else
                _sharedRoomYawDeg = 0f;

            SpatialCamera targetCam = _isSharedSpace ? sharedSpaceCamera : fullSpaceCamera;
            if (invokeOsWindow)
                OpenTargetSpatialCamera(targetCam);

            ApplySpaceModeLayout();
            _cachedArcKey = -1;
            RebuildSolarArcsIfDirty();
            UpdateOppositeBuildingVisual();
            ApplyTransformDrivenSunVisualsZeroGC();
            UpdateSunOrbAndRayVisual();
            RefreshHudTextAndHighlights(force: true, forceDirtyAllTexts: false);
            ScheduleHudForceFlush();

            bool windowOpen = false;
            string camModeName = _isSharedSpace ? "Constrained" : "Unconstrained";
            string camName = targetCam != null ? targetCam.gameObject.name : (_isSharedSpace ? "SpatialCamera_Shared" : "SpatialCamera_Full");
            Vector3 dims = _isSharedSpace ? XiangYangConstants.SharedVolumeDimensions : Vector3.one;
            Vector3 outDims = _isSharedSpace ? XiangYangConstants.SharedVolumeOutputDimensions : Vector3.one;

            if (targetCam != null)
            {
                windowOpen = targetCam.WindowOpen;
                dims = targetCam.Dimensions;
                SpatialCameraConfiguration cfg = targetCam.CurrentConfiguration;
                if (cfg != null)
                {
                    camModeName = cfg.mode.ToString();
                    outDims = cfg.outputDimensions;
                }
            }

            OnSpaceModeChanged?.Invoke(new SpaceModeTelemetry
            {
                isSharedSpace = _isSharedSpace,
                modeName = _isSharedSpace ? "Shared" : "Full",
                cameraModeName = camModeName,
                activeCameraName = camName,
                windowOpen = windowOpen,
                roomScale = roomRoot != null ? roomRoot.localScale.x : 1f,
                ceilingVisible = ceilingAndBackWallRoot != null && ceilingAndBackWallRoot.activeSelf,
                dimensions = dims,
                outputDimensions = outDims,
                reason = string.IsNullOrEmpty(reason) ? "script" : reason
            });

            return true;
        }

        private static void OpenTargetSpatialCamera(SpatialCamera targetCam)
        {
            if (targetCam == null || !Application.isPlaying)
                return;

            try
            {
                if (SpatialAdapterRuntime.Instance != null && SpatialCamera.Current != targetCam)
                {
                    targetCam.OpenWindow();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XiangYangController] SpatialCamera.OpenWindow fallback: {ex.Message}");
            }
        }

        private void ApplySpaceModeLayout()
        {
            if (roomRoot != null)
            {
                if (_isSharedSpace)
                {
                    roomRoot.position = XiangYangConstants.SharedRoomPos;
                    roomRoot.rotation = Quaternion.Euler(0f, _sharedRoomYawDeg, 0f);
                    roomRoot.localScale = Vector3.one * XiangYangConstants.SharedRoomScale;
                }
                else
                {
                    roomRoot.position = XiangYangConstants.FullRoomPos;
                    roomRoot.rotation = Quaternion.identity;
                    roomRoot.localScale = Vector3.one * XiangYangConstants.FullRoomScale;
                }
            }

            // Cutaway dollhouse in Shared Space vs full 1:1 enclosed apartment in Full Space
            if (ceilingAndBackWallRoot != null)
                ceilingAndBackWallRoot.SetActive(!_isSharedSpace);

            if (dioramaPlinthRoot != null)
                dioramaPlinthRoot.SetActive(_isSharedSpace);

            if (dioramaSectionCapsRoot != null)
                dioramaSectionCapsRoot.SetActive(_isSharedSpace);

            // Hide wide 14m exterior courtyard strip in Shared Space so nothing overflows SharedVolume!
            if (exteriorCourtyardStripGo != null)
                exteriorCourtyardStripGo.SetActive(!_isSharedSpace);

            // Exterior sky panorama shown in 1:1 Full Space; transparent passthrough around tabletop model in Shared Space
            if (skyBackdropRoot != null)
                skyBackdropRoot.SetActive(!_isSharedSpace);

            if (hudRoot != null && (!_hudDetached || _isSharedSpace))
            {
                if (_isSharedSpace)
                {
                    hudRoot.position = XiangYangConstants.SharedHudPos;
                    hudRoot.rotation = Quaternion.Euler(XiangYangConstants.SharedHudPitchDeg, 0f, 0f);
                    hudRoot.localScale = Vector3.one * XiangYangConstants.SharedHudScale;
                }
                else
                {
                    hudRoot.position = XiangYangConstants.FullHudPos;
                    hudRoot.rotation = Quaternion.Euler(XiangYangConstants.FullHudPitchDeg, XiangYangConstants.FullHudYawDeg, 0f);
                    hudRoot.localScale = Vector3.one * XiangYangConstants.FullHudScale;
                }
            }
        }

        // =========================================================================
        // Zero-GC Scrub Evaluation & Geometry Update (0 B GC per call!)
        // =========================================================================

        /// <summary>
        /// Evaluates solar astronomy and updates 100% Transform-driven pre-baked 3-pane Sun Patch Slabs,
        /// Volumetric Sunbeam Ribbons, Backlit Dust Motes, Sky Backdrop, Sun Orb & Scrubber Beads with strictly 0 B GC!
        /// </summary>
        public void ApplyScrubGeometryZeroGC(int dayOfYear, float beijingHour, bool syncMeshToBackend)
        {
            CitySpec city = XiangYangCatalog.Cities[_cityIndex];
            OrientationSpec orient = XiangYangCatalog.Orientations[_orientationIndex];
            OcclusionPreset occ = XiangYangCatalog.Occlusions[_occlusionIndex];

            _dayOfYear = dayOfYear;
            _beijingHour = beijingHour;

            _currentSolar = SolarAstronomy.ComputeSolarPosition(city.latDeg, city.lonDeg, dayOfYear, beijingHour);
            _projector.Project(_currentSolar, orient.azimuthDeg, occ, writeMeshBuffers: true, out _currentPatch);

            ApplyTransformDrivenSunVisualsZeroGC();
            UpdateSkyMaterialZeroGC();
            UpdateRoomWallMoodZeroGC();
            UpdateSunOrbAndRayVisual();
            UpdateScrubberBeadPositions();
        }

        private void ApplyTransformDrivenSunVisualsZeroGC()
        {
            bool useWarmAmber = _currentPatch.isWestSunAlert || _currentSolar.altitudeDeg < 18.0;
            Material targetPatchMat = useWarmAmber && matSunPatchSunset != null ? matSunPatchSunset : matSunPatchGold;
            Material targetBeamMat = useWarmAmber && matSunBeamSunset != null ? matSunBeamSunset : matSunBeamShaft;

            // 1. 3-Pane Window-Mullion Sun Patch Slabs (floor, rug, sofa, coffee table, desk, walls, sill)
            if (sunPatchSlabTransforms != null)
            {
                SunTransformPose[] poses = _projector.SlabPoses;
                int poolLen = sunPatchSlabTransforms.Length;
                int poseLen = poses.Length;
                for (int i = 0; i < poolLen; ++i)
                {
                    Transform tr = sunPatchSlabTransforms[i];
                    if (tr == null) continue;

                    bool active = _currentPatch.hasDirectSun && i < poseLen && poses[i].active;
                    if (active && _isSharedSpace && poses[i].isBackWall)
                        active = false; // Hide back-wall patch in Shared Space architectural cutaway mode

                    if (!active)
                    {
                        tr.localScale = Vector3.zero;
                        continue;
                    }

                    tr.localPosition = poses[i].localPosition;
                    tr.localRotation = poses[i].localRotation;
                    tr.localScale = poses[i].localScale;

                    if (sunPatchSlabRenderers != null && i < sunPatchSlabRenderers.Length)
                    {
                        MeshRenderer mr = sunPatchSlabRenderers[i];
                        if (mr != null && targetPatchMat != null && mr.sharedMaterial != targetPatchMat)
                            mr.sharedMaterial = targetPatchMat;
                    }
                }
            }

            // 2. Volumetric Sunbeam Curtains (3 crossed ribbons per sunlit glass pane)
            if (sunBeamRibbonTransforms != null)
            {
                SunTransformPose[] beams = _projector.BeamPoses;
                int poolLen = sunBeamRibbonTransforms.Length;
                int beamLen = beams.Length;
                for (int i = 0; i < poolLen; ++i)
                {
                    Transform tr = sunBeamRibbonTransforms[i];
                    if (tr == null) continue;

                    bool active = _currentPatch.hasDirectSun && i < beamLen && beams[i].active;
                    if (!active)
                    {
                        tr.localScale = Vector3.zero;
                        continue;
                    }

                    tr.localPosition = beams[i].localPosition;
                    tr.localRotation = beams[i].localRotation;
                    tr.localScale = beams[i].localScale;

                    if (sunBeamRibbonRenderers != null && i < sunBeamRibbonRenderers.Length)
                    {
                        MeshRenderer mr = sunBeamRibbonRenderers[i];
                        if (mr != null && targetBeamMat != null && mr.sharedMaterial != targetBeamMat)
                            mr.sharedMaterial = targetBeamMat;
                    }
                }
            }

            // 3. Backlit Golden Floating Dust Motes inside the active volumetric sunbeams
            if (sunDustMoteTransforms != null)
            {
                SunTransformPose[] motes = _projector.DustMotePoses;
                int poolLen = sunDustMoteTransforms.Length;
                int moteLen = motes.Length;
                for (int i = 0; i < poolLen; ++i)
                {
                    Transform tr = sunDustMoteTransforms[i];
                    if (tr == null) continue;

                    bool active = _currentPatch.hasDirectSun && i < moteLen && motes[i].active;
                    if (!active)
                    {
                        tr.localScale = Vector3.zero;
                        continue;
                    }

                    _moteBasePositions[i] = motes[i].localPosition;
                    tr.localPosition = motes[i].localPosition;
                    tr.localRotation = Quaternion.identity;
                    tr.localScale = motes[i].localScale;
                }
            }

            // 4. Analytical Moving Floor Shadows for Hero_CoffeeTable (0.81m winter vs 0.12m summer) & WorkDesk
            ApplyPoseToTransformZeroGC(movingShadowCoffeeTableTr, _projector.CoffeeTableShadowPose, _currentPatch.hasDirectSun);
            ApplyPoseToTransformZeroGC(movingShadowWorkDeskTr, _projector.WorkDeskShadowPose, _currentPatch.hasDirectSun);

            // 5. 0-4m Brass Floor Depth Ruler live indicator & seasonal reference marker
            UpdateFloorDepthRulerZeroGC();
        }

        private static void ApplyPoseToTransformZeroGC(Transform tr, in SunTransformPose pose, bool allowActive)
        {
            if (tr == null) return;
            if (!allowActive || !pose.active)
            {
                tr.localScale = Vector3.zero;
                return;
            }
            tr.localPosition = pose.localPosition;
            tr.localRotation = pose.localRotation;
            tr.localScale = pose.localScale;
        }

        private void UpdateFloorDepthRulerZeroGC()
        {
            // Brass rail marks 0..4.0m with a double-bar 4m+ end-cap; readings > 4.0m (e.g. 4.38m)
            // extend cleanly onto the 4m+ cap (4.08m) while the 32pt HUD banner reads the exact 4.38m(4m+) value.
            const float visualMaxSpan = XiangYangConstants.FloorDepthRulerMaxMeters + 0.08f; // 4.08m (4m+ cap)
            float rulerX = XiangYangConstants.FloorDepthRulerX;
            float zStart = XiangYangConstants.WindowPlaneZ;

            bool hasLiveDepth = _currentPatch.hasDirectSun && _currentPatch.floorMaxDepthMeters > 0.04f;
            float curVisualD = hasLiveDepth ? Mathf.Clamp(_currentPatch.floorMaxDepthMeters, 0.04f, visualMaxSpan) : 0f;

            if (depthRulerFillTr != null || depthRulerMarkerTr != null)
            {
                if (!hasLiveDepth)
                {
                    if (depthRulerFillTr != null) depthRulerFillTr.localScale = Vector3.zero;
                    if (depthRulerMarkerTr != null) depthRulerMarkerTr.localScale = Vector3.zero;
                }
                else
                {
                    float zEnd = zStart - curVisualD;
                    if (depthRulerFillTr != null)
                    {
                        depthRulerFillTr.localPosition = new Vector3(rulerX, 0.020f, 0.5f * (zStart + zEnd));
                        depthRulerFillTr.localScale = new Vector3(0.032f, 0.008f, curVisualD);
                    }
                    if (depthRulerMarkerTr != null)
                    {
                        depthRulerMarkerTr.localPosition = new Vector3(rulerX + 0.035f, 0.026f, zEnd);
                        depthRulerMarkerTr.localScale = new Vector3(0.24f, 0.014f, 0.038f);
                    }
                }
            }

            float curActualD = hasLiveDepth ? _currentPatch.floorMaxDepthMeters : 0f;
            bool showRef = _hasReferenceDepth && _referenceDepthMeters > 0.04f &&
                           Mathf.Abs(_referenceDepthMeters - curActualD) > 0.25f;

            if (depthRulerRefMarkerTr != null)
            {
                if (showRef)
                {
                    float refVisualD = Mathf.Clamp(_referenceDepthMeters, 0.04f, visualMaxSpan);
                    float refZ = zStart - refVisualD;
                    depthRulerRefMarkerTr.localPosition = new Vector3(rulerX + 0.035f, 0.029f, refZ);
                    depthRulerRefMarkerTr.localScale = new Vector3(0.22f, 0.012f, 0.030f);
                }
                else
                {
                    depthRulerRefMarkerTr.localScale = Vector3.zero;
                }
            }

            if (depthRulerRefSpanTr != null)
            {
                if (showRef)
                {
                    float refVisualD = Mathf.Clamp(_referenceDepthMeters, 0.04f, visualMaxSpan);
                    if (refVisualD > curVisualD + 0.08f)
                    {
                        float zA = zStart - curVisualD;
                        float zB = zStart - refVisualD;
                        depthRulerRefSpanTr.localPosition = new Vector3(rulerX, 0.019f, 0.5f * (zA + zB));
                        depthRulerRefSpanTr.localScale = new Vector3(0.028f, 0.007f, refVisualD - curVisualD);
                    }
                    else
                    {
                        depthRulerRefSpanTr.localScale = Vector3.zero;
                    }
                }
                else
                {
                    depthRulerRefSpanTr.localScale = Vector3.zero;
                }
            }
        }

        private void UpdateSkyMaterialZeroGC()
        {
            if (skyBackdropRenderers == null || skyBackdropRenderers.Length == 0) return;

            Material targetSky;
            if (!_currentSolar.isAboveHorizon || _currentSolar.altitudeDeg < 3.0)
            {
                targetSky = matSkyDusk;
            }
            else if (_currentPatch.isWestSunAlert || (_currentSolar.hourAngleDeg > 15.0 && _currentSolar.altitudeDeg < 26.0))
            {
                targetSky = matSkySunset;
            }
            else if (_currentSolar.hourAngleDeg < -15.0 && _currentSolar.altitudeDeg < 24.0)
            {
                targetSky = matSkyDawn;
            }
            else
            {
                targetSky = matSkyNoon;
            }

            if (targetSky == null) return;
            for (int i = 0; i < skyBackdropRenderers.Length; ++i)
            {
                MeshRenderer mr = skyBackdropRenderers[i];
                if (mr != null && mr.sharedMaterial != targetSky)
                    mr.sharedMaterial = targetSky;
            }
        }

        private void UpdateRoomWallMoodZeroGC()
        {
            if (matWallShade == null || matWallSunlit == null) return;

            bool hasDirectionalRefs = wallLeftRenderer != null || wallRightRenderer != null ||
                                      ceilingRenderer != null || wallBackRenderer != null ||
                                      (windowWallRenderers != null && windowWallRenderers.Length > 0);

            if (!hasDirectionalRefs)
            {
                if (roomWallMoodRenderers == null || roomWallMoodRenderers.Length == 0) return;
                Material fallback = !_currentPatch.hasDirectSun
                    ? matWallShade
                    : ((_currentPatch.isWestSunAlert || _currentSolar.altitudeDeg < 18.0) && matWallSunset != null
                        ? matWallSunset
                        : matWallSunlit);
                for (int i = 0; i < roomWallMoodRenderers.Length; ++i)
                    AssignSharedMaterialZeroGC(roomWallMoodRenderers[i], fallback);
                return;
            }

            if (!_currentPatch.hasDirectSun)
            {
                AssignSharedMaterialZeroGC(wallLeftRenderer, matWallShade);
                AssignSharedMaterialZeroGC(wallRightRenderer, matWallShade);
                AssignSharedMaterialZeroGC(wallBackRenderer, matWallShade);
                AssignSharedMaterialZeroGC(ceilingRenderer, matWallShade);
                if (windowWallRenderers != null)
                {
                    for (int i = 0; i < windowWallRenderers.Length; ++i)
                        AssignSharedMaterialZeroGC(windowWallRenderers[i], matWallShade);
                }
                return;
            }

            bool isWarmSunset = _currentPatch.isWestSunAlert || _currentSolar.altitudeDeg < 18.0;
            Material warmMat = (isWarmSunset && matWallSunset != null) ? matWallSunset : matWallSunlit;
            Vector3 rayDir = -_currentPatch.toSunRoomLocal;
            // Deep winter-style sunlight floods past the coffee table & sofa (> 2.2m), bouncing warm light into the room;
            // shallow summer noon sunlight (0.69m) stops at the window edge, leaving the room a cool shaded sanctuary!
            bool deepSunBounce = _currentPatch.floorMaxDepthMeters >= 2.20f || _currentPatch.sofaLit;

            // 1. Window wall interior is always backlit -> cool neutral shade silhouettes the bright panoramic window!
            if (windowWallRenderers != null)
            {
                for (int i = 0; i < windowWallRenderers.Length; ++i)
                    AssignSharedMaterialZeroGC(windowWallRenderers[i], matWallShade);
            }

            // 2. Ceiling never receives direct downward sunlight; only warm bounce during broad daytime deep sun (never muddy brown at sunset!)
            Material ceilMat = (deepSunBounce && !isWarmSunset) ? matWallSunlit : matWallShade;
            AssignSharedMaterialZeroGC(ceilingRenderer, ceilMat);

            // 3. Back wall switches warm only when actually struck by direct low-angle sunlight
            AssignSharedMaterialZeroGC(wallBackRenderer, _currentPatch.backWallLit ? warmMat : matWallShade);

            // 4. Directional warm-vs-cool side wall modeling: lit side wall warms while opposite side stays cool shade!
            Material leftMat;
            Material rightMat;
            if (Mathf.Abs(rayDir.x) > 0.14f || _currentPatch.leftWallLit != _currentPatch.rightWallLit)
            {
                leftMat = (_currentPatch.leftWallLit || rayDir.x < -0.14f) ? warmMat : matWallShade;
                rightMat = (_currentPatch.rightWallLit || rayDir.x > 0.14f) ? warmMat : matWallShade;
            }
            else
            {
                // Straight-on solar noon: deep winter sun (4.38m) illuminates both side walls warmly; shallow summer sun (0.69m) keeps walls in cool shade!
                leftMat = deepSunBounce ? warmMat : matWallShade;
                rightMat = deepSunBounce ? warmMat : matWallShade;
            }

            AssignSharedMaterialZeroGC(wallLeftRenderer, leftMat);
            AssignSharedMaterialZeroGC(wallRightRenderer, rightMat);
        }

        private static void AssignSharedMaterialZeroGC(MeshRenderer mr, Material target)
        {
            if (mr != null && target != null && mr.sharedMaterial != target)
                mr.sharedMaterial = target;
        }

        private void UpdateOppositeBuildingVisual()
        {
            if (oppositeBuildingRoot == null || oppositeBuildingBodyTr == null)
                return;

            OcclusionPreset occ = XiangYangCatalog.Occlusions[_occlusionIndex];
            // Keep opposite tower strictly inside SharedVolume (Z <= 1.64m) in Shared Space,
            // and inside exterior sky cyclorama (Z = 5.50m < 6.85m) in Full Space!
            float visualDist = _isSharedSpace ? 0.42f : 3.30f;
            float windowMidY = 0.5f * (XiangYangConstants.WindowSillY + XiangYangConstants.WindowLintelY); // 1.55m
            float slope = (occ.oppBuildingHeightMeters - (occ.myFloorElevationMeters + windowMidY)) / Mathf.Max(1.0f, occ.oppBuildingDistanceMeters);
            float visualTopY = windowMidY + visualDist * slope;

            float clampedTopY;
            if (_isSharedSpace)
            {
                bool unobstructedFloor = occ.myFloorElevationMeters + XiangYangConstants.WindowSillY >= occ.oppBuildingHeightMeters;
                if (unobstructedFloor)
                {
                    // 22F sits physically 9m ABOVE the opposite 18F roofline -> show low miniature roofline cleanly below sill!
                    clampedTopY = 0.55f;
                }
                else
                {
                    // Preserve unmistakable 3F (towers above lintel 2.35m) vs 10F (mid-window) silhouettes strictly inside SharedVolume Y!
                    float lintelSlope = (occ.oppBuildingHeightMeters - (occ.myFloorElevationMeters + XiangYangConstants.WindowLintelY)) / Mathf.Max(1.0f, occ.oppBuildingDistanceMeters);
                    float refTop = lintelSlope > 0.6f ? Mathf.Max(visualTopY, 2.72f) : visualTopY;
                    clampedTopY = Mathf.Clamp(refTop, 0.40f, 3.00f);
                }
            }
            else
            {
                clampedTopY = Mathf.Clamp(visualTopY, 0.56f, 7.60f);
            }

            float baseY = _isSharedSpace ? 0.0f : -2.20f;
            float bodyH = Mathf.Max(0.28f, clampedTopY - baseY);
            float width = _isSharedSpace ? 3.55f : 11.0f;
            float depth = _isSharedSpace ? 0.18f : 0.85f;

            _oppVisualDist = visualDist;
            _oppVisualHalfW = width * 0.5f;
            _oppVisualHalfD = depth * 0.5f;
            _oppVisualTopY = baseY + bodyH + 0.08f;

            oppositeBuildingRoot.localPosition = new Vector3(0f, 0f, XiangYangConstants.WindowPlaneZ + visualDist);
            oppositeBuildingBodyTr.localPosition = new Vector3(0f, baseY + bodyH * 0.5f, 0f);
            oppositeBuildingBodyTr.localScale = new Vector3(width, bodyH, depth);

            if (oppositeBuildingRoofTr != null)
            {
                oppositeBuildingRoofTr.localPosition = new Vector3(0f, baseY + bodyH + 0.04f, 0f);
                oppositeBuildingRoofTr.localScale = new Vector3(width + 0.08f, 0.08f, depth + 0.06f);
            }
        }

        private void RebuildDailyMetricsIfDirty()
        {
            int key = (_cityIndex << 16) | (_orientationIndex << 12) | (_occlusionIndex << 9) | _dayOfYear;
            if (key == _cachedDailyKey)
                return;

            _cachedDailyKey = key;
            _dailyMetrics = _projector.ComputeDailyMetrics(
                XiangYangCatalog.Cities[_cityIndex],
                XiangYangCatalog.Orientations[_orientationIndex],
                XiangYangCatalog.Occlusions[_occlusionIndex],
                _dayOfYear);

            UpdateDaylightSpanBar();
        }

        private int ComputeActiveSeasonArcIndex()
        {
            int dWinter = CyclicDayDistance(_dayOfYear, XiangYangConstants.DayWinterSolstice);
            int dSummer = CyclicDayDistance(_dayOfYear, XiangYangConstants.DaySummerSolstice);
            int dSpring = CyclicDayDistance(_dayOfYear, XiangYangConstants.DaySpringEquinox);
            int dAutumn = CyclicDayDistance(_dayOfYear, XiangYangConstants.DayAutumnEquinox);
            int dEquinox = dSpring < dAutumn ? dSpring : dAutumn;

            if (dWinter <= dEquinox && dWinter <= dSummer) return 0; // Winter
            if (dSummer <= dEquinox && dSummer < dWinter) return 2;  // Summer
            return 1;                                                // Equinox
        }

        private static int CyclicDayDistance(int a, int b)
        {
            int d = Math.Abs(a - b);
            int wrap = XiangYangConstants.DaysInYear - d;
            return d < wrap ? d : wrap;
        }

        private void RebuildSolarArcsIfDirty()
        {
            int activeSeason = _isSharedSpace ? ComputeActiveSeasonArcIndex() : 0;
            int key = (_cityIndex << 12) | (_orientationIndex << 4) | (activeSeason << 1) | (_isSharedSpace ? 1 : 0);
            if (key == _cachedArcKey)
                return;

            _cachedArcKey = key;

            GetSolarArcAnchorAndRadius(out Vector3 arcCenter, out float arcRadius, out _);
            if (solarArcRoot != null)
                solarArcRoot.localPosition = arcCenter;

            // Hide colored 3D solar arc tubes in 1:1 Full Space so the apartment window stays photorealistic!
            // Keep all 3 curves visible as a museum-grade celestial dome in Shared Space tabletop diorama!
            if (!_isSharedSpace)
            {
                CollapseArcSegments(winterArcSegments);
                CollapseArcSegments(equinoxArcSegments);
                CollapseArcSegments(summerArcSegments);
                return;
            }

            CitySpec city = XiangYangCatalog.Cities[_cityIndex];
            float winAz = XiangYangCatalog.Orientations[_orientationIndex].azimuthDeg;

            const float activeTubeR = 0.052f;
            const float secondaryTubeR = 0.025f;

            PlaceSolarArcCurve(winterArcSegments, city, winAz, XiangYangConstants.DayWinterSolstice, arcRadius, activeSeason == 0 ? activeTubeR : secondaryTubeR);
            PlaceSolarArcCurve(equinoxArcSegments, city, winAz, XiangYangConstants.DaySpringEquinox, arcRadius, activeSeason == 1 ? activeTubeR : secondaryTubeR);
            PlaceSolarArcCurve(summerArcSegments, city, winAz, XiangYangConstants.DaySummerSolstice, arcRadius, activeSeason == 2 ? activeTubeR : secondaryTubeR);
        }

        private static void CollapseArcSegments(Transform[] segments)
        {
            if (segments == null) return;
            for (int i = 0; i < segments.Length; ++i)
            {
                if (segments[i] != null)
                    segments[i].localScale = Vector3.zero;
            }
        }

        private void GetSolarArcAnchorAndRadius(out Vector3 localCenter, out float radius, out float tubeRadius)
        {
            if (_isSharedSpace)
            {
                // Overhead celestial dome centered cleanly above the diorama & strictly inside SharedVolume bounds!
                localCenter = new Vector3(0f, 0.76f, 0.58f);
                radius = 2.12f;
                tubeRadius = 0.052f;
            }
            else
            {
                // Exterior sky celestial anchor for SunOrb / SunHalo between opposite tower (5.50m) and sky panel (6.85m)!
                localCenter = new Vector3(0f, 1.55f, XiangYangConstants.WindowPlaneZ);
                radius = 4.10f;
                tubeRadius = 0.046f;
            }
        }

        private void PlaceSolarArcCurve(
            Transform[] segments,
            in CitySpec city,
            float winAz,
            int dayOfYear,
            float radius,
            float tubeRadius)
        {
            if (segments == null || segments.Length == 0)
                return;

            int count = segments.Length;
            // Sample from 04:30 to 20:30 Beijing time (covers earliest Harbin summer sunrise & latest Urumqi summer sunset!)
            const double startH = 4.5;
            const double endH = 20.5;
            double stepH = (endH - startH) / count;

            for (int i = 0; i <= count; ++i)
            {
                double h = startH + i * stepH;
                SolarPosition sp = SolarAstronomy.ComputeSolarPosition(city.latDeg, city.lonDeg, dayOfYear, h);
                Vector3 dir = SolarAstronomy.ComputeRoomToSunDirection(sp, winAz);
                _arcSampleScratch[i] = dir * radius;
            }

            for (int i = 0; i < count; ++i)
            {
                Transform seg = segments[i];
                if (seg == null) continue;

                Vector3 a = _arcSampleScratch[i];
                Vector3 b = _arcSampleScratch[i + 1];

                // Hide segments below horizon (and in 1:1 Full Space, show exterior sky portion +Z only so arc never enters room!)
                bool visible = (a.y > -0.05f || b.y > -0.05f);
                if (!_isSharedSpace && a.z < 0.15f && b.z < 0.15f)
                    visible = false;

                if (!visible)
                {
                    seg.localScale = Vector3.zero;
                    continue;
                }

                if (a.y < 0f) a.y = 0f;
                if (b.y < 0f) b.y = 0f;

                Vector3 diff = b - a;
                float len = diff.magnitude;
                if (len < 0.005f)
                {
                    seg.localScale = Vector3.zero;
                    continue;
                }

                seg.localPosition = (a + b) * 0.5f;
                seg.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
                seg.localScale = new Vector3(tubeRadius, len * 0.52f, tubeRadius);
            }
        }

        private void UpdateSunOrbAndRayVisual()
        {
            GetSolarArcAnchorAndRadius(out Vector3 arcCenter, out float radius, out _);
            Vector3 toSun = _currentPatch.toSunRoomLocal;
            bool sunVisible = _currentSolar.isAboveHorizon && _currentSolar.altitudeDeg > 0.5;
            if (!_isSharedSpace && toSun.z < 0.05f)
                sunVisible = false;

            if (sunOrbTr != null)
            {
                if (!sunVisible)
                {
                    sunOrbTr.localScale = Vector3.zero;
                }
                else
                {
                    float orbSize = _isSharedSpace ? 0.40f : 0.50f;
                    sunOrbTr.localPosition = toSun * radius;
                    sunOrbTr.localScale = Vector3.one * orbSize;
                }
            }

            if (sunOrbHaloTr != null)
            {
                if (!sunVisible)
                {
                    sunOrbHaloTr.localScale = Vector3.zero;
                }
                else
                {
                    // Trim Full Space halo (0.86 vs old 1.38) so no oversized pale disc crowds the top of the window!
                    float haloSize = _isSharedSpace ? 0.58f : 0.86f;
                    sunOrbHaloTr.localPosition = toSun * radius;
                    sunOrbHaloTr.localScale = Vector3.one * haloSize;
                }
            }

            // Physically constructed incident sun direction ray in Shared Space diorama:
            // Constructed along toSunRoomLocal from window center & terminated cleanly on the opposite tower facade when occluded!
            if (sunRayTr != null)
            {
                bool showRay = _isSharedSpace && sunVisible && toSun.z > 0.035f &&
                               (_currentPatch.hasDirectSun || _currentPatch.isOccludedByOppositeBuilding);
                if (showRay)
                {
                    Vector3 winCenter = new Vector3(0f, 1.55f, XiangYangConstants.WindowPlaneZ);
                    // Clamp skyward ray start cleanly inside SharedVolume local bounds (Z <= 2.99, Y <= 3.00, |X| <= 2.35)
                    float tSky = 1.05f;
                    if (toSun.z > 1e-4f) tSky = Mathf.Min(tSky, (2.99f - winCenter.z) / toSun.z);
                    if (toSun.y > 1e-4f) tSky = Mathf.Min(tSky, (3.00f - winCenter.y) / toSun.y);
                    if (Mathf.Abs(toSun.x) > 1e-4f) tSky = Mathf.Min(tSky, 2.35f / Mathf.Abs(toSun.x));
                    tSky = Mathf.Max(0.25f, tSky);

                    Vector3 skyStartRoom = winCenter + toSun * tSky;
                    Vector3 incomingDir = -toSun;

                    float oppCenterZ = XiangYangConstants.WindowPlaneZ + _oppVisualDist;
                    Vector3 oppMin = new Vector3(-_oppVisualHalfW, 0f, oppCenterZ - _oppVisualHalfD);
                    Vector3 oppMax = new Vector3(_oppVisualHalfW, _oppVisualTopY, oppCenterZ + _oppVisualHalfD);

                    Vector3 rayEndRoom;
                    bool blockedVisual = _currentPatch.isOccludedByOppositeBuilding;
                    if (IntersectRayAabb(skyStartRoom, incomingDir, oppMin, oppMax, out float tEnter) && tEnter > 0.02f && tEnter < tSky)
                    {
                        rayEndRoom = skyStartRoom + incomingDir * tEnter;
                        blockedVisual = true;
                    }
                    else if (_currentPatch.isOccludedByOppositeBuilding)
                    {
                        // Physically occluded by real 25m tower -> stop cleanly at sun-facing outer facade (z = oppMax.z)
                        float tFacade = incomingDir.z < -1e-4f ? (oppMax.z - skyStartRoom.z) / incomingDir.z : tSky * 0.5f;
                        tFacade = Mathf.Clamp(tFacade, 0.05f, tSky);
                        rayEndRoom = skyStartRoom + incomingDir * tFacade;
                        rayEndRoom.y = Mathf.Clamp(rayEndRoom.y, 0.15f, _oppVisualTopY);
                    }
                    else
                    {
                        // Unobstructed: pierce cleanly through the panoramic window into the sunlit interior!
                        float tInside = 0.45f;
                        if (incomingDir.y < -1e-4f)
                            tInside = Mathf.Min(tInside, (0.08f - winCenter.y) / incomingDir.y);
                        rayEndRoom = winCenter + incomingDir * Mathf.Max(0.10f, tInside);
                    }

                    Vector3 pStartLocal = skyStartRoom - arcCenter;
                    Vector3 pEndLocal = rayEndRoom - arcCenter;
                    Vector3 diff = pEndLocal - pStartLocal;
                    float len = diff.magnitude;
                    if (len > 0.04f)
                    {
                        sunRayTr.localPosition = (pStartLocal + pEndLocal) * 0.5f;
                        sunRayTr.localRotation = Quaternion.FromToRotation(Vector3.up, diff / len);
                        sunRayTr.localScale = new Vector3(0.030f, len * 0.5f, 0.030f);

                        if (sunRayRenderer != null)
                        {
                            Material rayMat = blockedVisual && matSolarArcWinter != null ? matSolarArcWinter : matHudAccentGold;
                            AssignSharedMaterialZeroGC(sunRayRenderer, rayMat);
                        }
                    }
                    else
                    {
                        sunRayTr.localScale = Vector3.zero;
                    }
                }
                else
                {
                    sunRayTr.localScale = Vector3.zero;
                }
            }
        }

        private static bool IntersectRayAabb(Vector3 origin, Vector3 dir, Vector3 bMin, Vector3 bMax, out float tEnter)
        {
            tEnter = 0f;
            float tMin = 0f;
            float tMax = float.MaxValue;

            if (!SlabIntersect(origin.x, dir.x, bMin.x, bMax.x, ref tMin, ref tMax)) return false;
            if (!SlabIntersect(origin.y, dir.y, bMin.y, bMax.y, ref tMin, ref tMax)) return false;
            if (!SlabIntersect(origin.z, dir.z, bMin.z, bMax.z, ref tMin, ref tMax)) return false;

            tEnter = tMin;
            return tMax >= tMin && tMin >= 0f;
        }

        private static bool SlabIntersect(float o, float d, float minB, float maxB, ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(d) < 1e-6f)
                return o >= minB && o <= maxB;
            float invD = 1f / d;
            float t0 = (minB - o) * invD;
            float t1 = (maxB - o) * invD;
            if (t0 > t1) { float tmp = t0; t0 = t1; t1 = tmp; }
            if (t0 > tMin) tMin = t0;
            if (t1 < tMax) tMax = t1;
            return tMax >= tMin;
        }

        private void UpdateScrubberBeadPositions()
        {
            if (dateBeadTr != null && dateTrackTr != null)
            {
                float u = (_dayOfYear - 1f) / (XiangYangConstants.DaysInYear - 1f);
                float trackW = dateTrackTr.localScale.x;
                Vector3 basePos = dateTrackTr.localPosition;
                dateBeadTr.localPosition = new Vector3(basePos.x + (u - 0.5f) * trackW, basePos.y, basePos.z - 0.014f);
            }

            if (timeBeadTr != null && timeTrackTr != null)
            {
                float u = Mathf.InverseLerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, _beijingHour);
                float trackW = timeTrackTr.localScale.x;
                Vector3 basePos = timeTrackTr.localPosition;
                timeBeadTr.localPosition = new Vector3(basePos.x + (u - 0.5f) * trackW, basePos.y, basePos.z - 0.014f);
            }
        }

        private void UpdateDaylightSpanBar()
        {
            if (timeTrackTr == null) return;

            float trackW = timeTrackTr.localScale.x;
            Vector3 basePos = timeTrackTr.localPosition;

            if (daylightSpanBarTrs != null && daylightSpanBarTrs.Length > 0)
            {
                int barPool = daylightSpanBarTrs.Length;
                int segCount = _dailyMetrics.hasAnyDirectSun ? _dailyMetrics.segmentCount : 0;

                for (int i = 0; i < barPool; ++i)
                {
                    Transform bar = daylightSpanBarTrs[i];
                    if (bar == null) continue;

                    if (i >= segCount)
                    {
                        bar.localScale = Vector3.zero;
                        continue;
                    }

                    _dailyMetrics.GetSegment(i, out float segStart, out float segEnd);
                    // Intersect strictly with [06:00, 19:00] scrubber bounds -> zero false endpoint blobs!
                    float clampedStart = Mathf.Max(segStart, XiangYangConstants.MinScrubHour);
                    float clampedEnd = Mathf.Min(segEnd, XiangYangConstants.MaxScrubHour);
                    if (clampedEnd <= clampedStart + 0.01f)
                    {
                        bar.localScale = Vector3.zero;
                        continue;
                    }

                    float u0 = Mathf.InverseLerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, clampedStart);
                    float u1 = Mathf.InverseLerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, clampedEnd);
                    float span = Mathf.Max(0.014f, u1 - u0);

                    bar.localPosition = new Vector3(basePos.x + ((u0 + u1) * 0.5f - 0.5f) * trackW, basePos.y, basePos.z - 0.005f);
                    bar.localScale = new Vector3(span * trackW, 0.016f, 0.008f);
                }
                return;
            }

            // Legacy single-bar fallback if older scene lacked daylightSpanBarTrs
            if (daylightSpanBarTr == null) return;
            if (!_dailyMetrics.hasAnyDirectSun)
            {
                daylightSpanBarTr.localScale = Vector3.zero;
                return;
            }

            float f0 = Mathf.Max(_dailyMetrics.firstSunHour, XiangYangConstants.MinScrubHour);
            float f1 = Mathf.Min(_dailyMetrics.lastSunHour, XiangYangConstants.MaxScrubHour);
            if (f1 <= f0 + 0.01f)
            {
                daylightSpanBarTr.localScale = Vector3.zero;
                return;
            }
            float lu0 = Mathf.InverseLerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, f0);
            float lu1 = Mathf.InverseLerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, f1);
            float lspan = Mathf.Max(0.018f, lu1 - lu0);
            daylightSpanBarTr.localPosition = new Vector3(basePos.x + ((lu0 + lu1) * 0.5f - 0.5f) * trackW, basePos.y, basePos.z - 0.005f);
            daylightSpanBarTr.localScale = new Vector3(lspan * trackW, 0.016f, 0.008f);
        }

        // =========================================================================
        // Zero-GC Drag HUD Sync & Dirty-Gated Precision HUD Hierarchy
        // =========================================================================

        private int ComputeDiscreteHeroStatusIndex()
        {
            if (_currentPatch.isOccludedByOppositeBuilding ||
                (!_currentPatch.hasDirectSun && _currentSolar.isAboveHorizon && _currentPatch.toSunRoomLocal.z > 0.035f))
                return 0; // Opposite building occluded
            if (!_currentPatch.hasDirectSun)
                return 1; // No direct sun
            if (_currentPatch.isWestSunAlert)
                return _currentPatch.sofaLit ? 2 : 3;
            if (_currentPatch.floorMaxDepthMeters > 0.05f)
            {
                if (_currentPatch.sofaLit) return 4;
                if (_currentPatch.coffeeTableLit) return 5;
                return 6;
            }
            return 7; // Wall only
        }

        /// <summary>
        /// Strictly 0 B GC HUD status & button highlight update used during continuous pinch-scrubbing and timelapse!
        /// </summary>
        private void UpdateZeroGcDragHudStatus()
        {
            int statusIdx = ComputeDiscreteHeroStatusIndex();
            if (statusIdx != _lastDragStatusIndex)
            {
                _lastDragStatusIndex = statusIdx;
                SetNativeTextSafe(1, txtMetrics, DragHeroStatusLabels[statusIdx], forceDirty: false);
            }
            UpdateTermButtonHighlightsZeroGC();
        }

        private void UpdateTermButtonHighlightsZeroGC()
        {
            int activeTerm = -1;
            if (Math.Abs(_dayOfYear - XiangYangConstants.DayWinterSolstice) <= 2) activeTerm = 0;
            else if (Math.Abs(_dayOfYear - XiangYangConstants.DaySpringEquinox) <= 2) activeTerm = 1;
            else if (Math.Abs(_dayOfYear - XiangYangConstants.DaySummerSolstice) <= 2) activeTerm = 2;
            else if (Math.Abs(_dayOfYear - XiangYangConstants.DayAutumnEquinox) <= 2) activeTerm = 3;

            if (termButtonBorderRenderers != null && termButtonBorderRenderers.Length >= 4)
            {
                for (int i = 0; i < 4; ++i)
                    AssignSharedMaterialZeroGC(termButtonBorderRenderers[i], (i == activeTerm) ? matHudAccentGold : matHudBorder);
            }

            if (btnSolsticeToggleBorderRenderer != null)
            {
                Material toggleRim = (activeTerm == 2) ? matHudAccentCyan : matHudAccentGold;
                AssignSharedMaterialZeroGC(btnSolsticeToggleBorderRenderer, toggleRim);
            }
        }

        private void RefreshHudTextAndHighlights(bool force, bool forceDirtyAllTexts = false)
        {
            int minute5 = Mathf.RoundToInt(_beijingHour * 12f); // Quantize HUD readout to 5-min steps
            int hudKey =
                (_cityIndex << 24)
                | (_orientationIndex << 20)
                | (_occlusionIndex << 17)
                | (_dayOfYear << 8)
                | (minute5 & 0xFF)
                | (_isSharedSpace ? (1 << 29) : 0)
                | (_autoPlay ? (1 << 30) : 0);

            if (!force && !forceDirtyAllTexts && hudKey == _lastHudQuantizedKey)
                return;

            _lastHudQuantizedKey = hudKey;

            CitySpec city = XiangYangCatalog.Cities[_cityIndex];
            OrientationSpec orient = XiangYangCatalog.Orientations[_orientationIndex];

            SolarAstronomy.DayOfYearToMonthDay(_dayOfYear, out int month, out int day);
            string term = SolarAstronomy.GetSolarTermLabelOrEmpty(_dayOfYear);
            string dateStr = string.IsNullOrEmpty(term) ? $"{month}月{day}日" : $"{term} {month}-{day:D2}";
            string timeStr = FormatHourMinute(_beijingHour);
            string altStr = _currentSolar.isAboveHorizon
                ? $"仰角{_currentSolar.altitudeDeg.ToString("0.0", CultureInfo.InvariantCulture)}°"
                : "已日落";
            string occTag = _occlusionIndex < CachedOccHeaderTags.Length
                ? CachedOccHeaderTags[_occlusionIndex]
                : XiangYangCatalog.Occlusions[_occlusionIndex].shortLabel;

            // Context header line (24pt): city · orientation · floor(spacing) | date · time · elevation
            string headerStr = $"{city.nameCn} · {orient.nameCn} · {occTag}  |  {dateStr} {timeStr} · {altStr}";

            // Hero conclusion line (32pt!): leads with direct-sun floor penetration depth, 4m+ ruler transparency & solstice comparison!
            string durStr = _dailyMetrics.directSunHours.ToString("0.0", CultureInfo.InvariantCulture);
            float curActualDepth = _currentPatch.hasDirectSun ? _currentPatch.floorMaxDepthMeters : 0f;
            string depthStr = _currentPatch.floorMaxDepthMeters.ToString("0.00", CultureInfo.InvariantCulture);
            string depthToken = _currentPatch.floorMaxDepthMeters > XiangYangConstants.FloorDepthRulerMaxMeters
                ? $"{depthStr}m(4m+)"
                : $"{depthStr}m";
            bool showRefCompare = _hasReferenceDepth && _referenceDepthMeters > 0.04f &&
                                  Mathf.Abs(_referenceDepthMeters - curActualDepth) > 0.25f;
            string refTag = string.IsNullOrEmpty(_referenceTermTag) ? "对照" : _referenceTermTag;
            string refStr = _referenceDepthMeters.ToString("0.00", CultureInfo.InvariantCulture);

            string metricsStr;
            if (_currentPatch.isOccludedByOppositeBuilding ||
                (!_currentPatch.hasDirectSun && _currentSolar.isAboveHorizon && _currentPatch.toSunRoomLocal.z > 0.035f))
            {
                metricsStr = showRefCompare
                    ? $"对面楼遮挡 · 无直射 ({refTag}{refStr}m) · 今日 {durStr}h"
                    : $"对面楼遮挡 · 当前无直射 · 今日 {durStr}h";
            }
            else if (!_currentPatch.hasDirectSun)
            {
                metricsStr = showRefCompare
                    ? $"地面无直射 ({refTag}{refStr}m) · 今日 {durStr}h"
                    : $"地面无直射 · 今日采光 {durStr}h";
            }
            else if (_currentPatch.isWestSunAlert)
            {
                metricsStr = _currentPatch.sofaLit
                    ? $"午后西晒 · 进深 {depthToken} · 沙发有直射"
                    : $"午后西晒 · 进深 {depthToken} · 今日 {durStr}h";
            }
            else if (_currentPatch.floorMaxDepthMeters > 0.05f)
            {
                string reachTag = _currentPatch.sofaLit
                    ? "沙发有阳光"
                    : (_currentPatch.coffeeTableLit ? "照到茶几" : "停在窗边");
                if (showRefCompare)
                {
                    if (_currentPatch.floorMaxDepthMeters > XiangYangConstants.FloorDepthRulerMaxMeters)
                    {
                        metricsStr = $"直射进深 {depthToken} ({refTag}{refStr}m) · {reachTag}";
                    }
                    else
                    {
                        float delta = _currentPatch.floorMaxDepthMeters - _referenceDepthMeters;
                        string sign = delta >= 0f ? "+" : string.Empty;
                        metricsStr = $"直射进深 {depthToken} ({refTag}{refStr}m, {sign}{delta.ToString("0.00", CultureInfo.InvariantCulture)}m) · {reachTag}";
                    }
                }
                else
                {
                    metricsStr = $"直射进深 {depthToken} · {reachTag} · 今日 {durStr}h";
                }
            }
            else
            {
                metricsStr = $"地面无直射 · 墙面受光 · 今日 {durStr}h";
            }

            string solsticeBtnStr = Math.Abs(_dayOfYear - XiangYangConstants.DayWinterSolstice) <= 2
                ? SolsticeBtnWinterLabel
                : (Math.Abs(_dayOfYear - XiangYangConstants.DaySummerSolstice) <= 2
                    ? SolsticeBtnSummerLabel
                    : SolsticeBtnNeutralLabel);

            SetNativeTextSafe(0, txtHeader, headerStr, forceDirtyAllTexts);
            SetNativeTextSafe(1, txtMetrics, metricsStr, forceDirtyAllTexts);
            SetNativeTextSafe(2, txtBtnCity, CachedCityBtnLabels[_cityIndex], forceDirtyAllTexts);
            SetNativeTextSafe(3, txtBtnOrientation, CachedOrientBtnLabels[_orientationIndex], forceDirtyAllTexts);
            SetNativeTextSafe(4, txtBtnOcclusion, CachedOccBtnLabels[_occlusionIndex], forceDirtyAllTexts);
            SetNativeTextSafe(5, txtBtnAutoPlay, _autoPlay ? "暂停演示" : "四季延时", forceDirtyAllTexts);
            SetNativeTextSafe(6, txtBtnSpace, _isSharedSpace ? "走进 1:1 房间" : "缩回桌案沙盘", forceDirtyAllTexts);

            // Always mirror static button/label strings (and force-dirty them on scheduled boot/scenario/mode flushes)
            SetNativeTextSafe(7, txtBtnTermWinter, "冬至", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(8, txtBtnTermSpring, "春分", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(9, txtBtnTermSummer, "夏至", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(10, txtBtnTermAutumn, "秋分", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(11, txtTimeStart, "06:00", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(12, txtTimeEnd, "19:00", forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(13, txtDisclaimer, XiangYangConstants.ComplianceDisclaimer, forceDirtyAllTexts, writeStatic: forceDirtyAllTexts);
            SetNativeTextSafe(14, txtBtnSolsticeToggle, solsticeBtnStr, forceDirtyAllTexts);

            RefreshWallRatingBoardTexts(city, orient, occTag, forceDirtyAllTexts);

            AssignSharedMaterialZeroGC(btnAutoPlayBorderRenderer, _autoPlay ? matHudAccentGold : matHudBorder);
            AssignSharedMaterialZeroGC(btnSpaceBorderRenderer, _isSharedSpace ? matHudAccentGold : matHudAccentCyan);
            UpdateTermButtonHighlightsZeroGC();
        }

        private void RebuildBuyerReportIfDirty()
        {
            int key = (_cityIndex << 16) | (_orientationIndex << 8) | _occlusionIndex;
            if (key == _cachedBuyerReportKey) return;
            _cachedBuyerReportKey = key;

            CitySpec city = XiangYangCatalog.Cities[_cityIndex];
            OrientationSpec orient = XiangYangCatalog.Orientations[_orientationIndex];
            OcclusionPreset occ = XiangYangCatalog.Occlusions[_occlusionIndex];
            _buyerReport = _projector.ComputeBuyerReport(city, orient, occ);
        }

        private void RefreshWallRatingBoardTexts(in CitySpec city, in OrientationSpec orient, string occTag, bool forceDirty)
        {
            RebuildBuyerReportIfDirty();

            string titleStr = $"买房采光评级 · {city.nameCn} · {orient.nameCn} · {occTag}";
            string gradeStr;
            Material accentMat;
            switch (_buyerReport.grade)
            {
                case DaylightGrade.S:
                    gradeStr = $"★ S 级 · 黄金采光 ({_buyerReport.score}分)";
                    accentMat = matHudAccentGold;
                    break;
                case DaylightGrade.A:
                    gradeStr = $"★ A 级 · 优质采光 ({_buyerReport.score}分)";
                    accentMat = matSolarArcWinter;
                    break;
                case DaylightGrade.B:
                    gradeStr = $"★ B 级 · 采光一般 ({_buyerReport.score}分)";
                    accentMat = matHudAccentCyan;
                    break;
                default:
                    gradeStr = $"★ C 级 · 采光偏弱 ({_buyerReport.score}分)";
                    accentMat = matHudBorder;
                    break;
            }

            string winHrs = _buyerReport.winterDirectHours.ToString("0.0", CultureInfo.InvariantCulture);
            string quiltStr = _buyerReport.hasQuiltWindow
                ? $"{FormatHourMinute(_buyerReport.bestQuiltStartHour)}-{FormatHourMinute(_buyerReport.bestQuiltEndHour)}"
                : "冬至无连续直晒";
            string quiltLine = $"冬至 {winHrs}h · 最佳晒被 {quiltStr}";

            string westTag = _buyerReport.westSunLoad == WestSunLoadLevel.High
                ? "西晒: 强"
                : (_buyerReport.westSunLoad == WestSunLoadLevel.Moderate ? "西晒: 中" : "西晒: 低");

            string adviceNote;
            if (_buyerReport.westSunLoad == WestSunLoadLevel.High)
                adviceNote = "夏午高热负荷，建议配遮光帘";
            else if (_buyerReport.winterSegmentCount >= 2)
                adviceNote = "低层正午遮断，冬季体感偏冷";
            else if (_buyerReport.winterDirectHours < 2.0f)
                adviceNote = "冬至不足2h，慎选低采光户型";
            else if (_buyerReport.grade == DaylightGrade.S)
                adviceNote = "冬暖夏凉，沙发全天暖阳首选";
            else if (_buyerReport.grade == DaylightGrade.A)
                adviceNote = "全季采光均衡，日常晒被充足";
            else
                adviceNote = "仅半日直射，注意楼距与时段";

            string adviceLine = $"{westTag} · {adviceNote}";

            SetNativeTextSafe(15, txtBoardTitle, titleStr, forceDirty);
            SetNativeTextSafe(16, txtBoardGrade, gradeStr, forceDirty);
            SetNativeTextSafe(17, txtBoardQuilt, quiltLine, forceDirty);
            SetNativeTextSafe(18, txtBoardAdvice, adviceLine, forceDirty);

            if (wallRatingAccentBarRenderer != null && accentMat != null)
                AssignSharedMaterialZeroGC(wallRatingAccentBarRenderer, accentMat);
        }

        private void SetNativeTextSafe(int slot, SpatialAdapterNativeText nt, string value, bool forceDirty, bool writeStatic = true)
        {
            string safe = string.IsNullOrEmpty(value) ? " " : value;
            bool changed = true;
            if (slot >= 0 && slot < _hudTextMirror.Length)
            {
                changed = !string.Equals(_hudTextMirror[slot], safe, StringComparison.Ordinal);
                _hudTextMirror[slot] = safe;
            }

            if (nt == null || !writeStatic) return;
            if (!forceDirty && !changed) return;
            if (forceDirty)
            {
                // Guarantees SpatialAdapterNativeText marks itself dirty & re-uploads bitmap without disabling component
                nt.Text = string.Empty;
            }
            nt.Text = safe;
        }

        public void AuditHudTexts(out int totalCount, out int nonEmptyCount, out int emptyCount, out string joinedLabels)
        {
            totalCount = 0;
            nonEmptyCount = 0;
            emptyCount = 0;
            if (allHudNativeTexts == null || allHudNativeTexts.Length == 0)
            {
                joinedLabels = string.Empty;
                return;
            }

            var sb = new System.Text.StringBuilder(256);
            int count = Mathf.Min(allHudNativeTexts.Length, _hudTextMirror.Length);
            for (int i = 0; i < count; ++i)
            {
                SpatialAdapterNativeText nt = allHudNativeTexts[i];
                if (nt == null) continue;
                totalCount++;
                string t = _hudTextMirror[i];
                if (string.IsNullOrWhiteSpace(t) || !nt.enabled || !nt.gameObject.activeInHierarchy)
                {
                    emptyCount++;
                }
                else
                {
                    nonEmptyCount++;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(t.Replace("\"", "'"));
                }
            }
            joinedLabels = sb.ToString();
        }

        private static string FormatHourMinute(float hour)
        {
            int totalMin = Mathf.Clamp(Mathf.RoundToInt(hour * 60f), 0, 1439);
            int hh = totalMin / 60;
            int mm = totalMin % 60;
            return $"{hh:D2}:{mm:D2}";
        }
    }
}
