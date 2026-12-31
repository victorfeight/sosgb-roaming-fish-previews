using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using BokuMono;
using BokuMono.Data;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;

namespace RoamingFishPreviews;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("com.vic.sosgb.readablefishshadows", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.vic.sosgb.catchreveals", BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Plugin : BasePlugin
{
    public const string PluginGuid = "com.vic.sosgb.roamingfishpreviews";
    public const string PluginName = "Living Waters";
    public const string PluginVersion = "0.18.1";

    private sealed class ExtractedMeshData
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Vector2[] Uvs;
        public int[] Indices;
        public SwimWave[] Waves;
        public float AxisLength;
    }

    private sealed class BendMesh
    {
        public Mesh Mesh;
        public Vector3[] RestVertices;
        public Il2CppStructArray<Vector3> WorkingVertices;
        public Vector3[] RestNormals;
        public Il2CppStructArray<Vector3> WorkingNormals;
        public SwimWave[] Waves;
        public float AxisLength;
    }

    private sealed class Habitat
    {
        public uint GroupId;
        public readonly Dictionary<(int X, int Y), Vector3> Centers = new();
        public readonly Dictionary<(int X, int Y), Vector3> Water = new();
        public readonly List<Vector2Int> SpawnCells = new();
        public float NextSpawnAttempt;
        public float NearestDistanceSquared = float.MaxValue;
        public Vector3 LastScanPosition;
        public bool SchoolInitialized;
        public int SchoolCapacity;
        public float NextRespawnTime;
    }

    private sealed class Preview
    {
        public int Generation;
        public Habitat Habitat;
        public uint GroupId;
        public Vector2Int Grid;
        public Vector3 WaterPoint;
        public FishingMasterData Master;
        public GameObject Object;
        public readonly List<Material> OwnedMaterials = new();
        public readonly List<Mesh> OwnedNativeMeshes = new();
        public readonly List<BendMesh> BendMeshes = new();
        public Mesh OwnedMesh;
        public GameObject NativeObject;
        public float Phase;
        public float UpdateOffset;
        public float NextFlexTime;
        public float LastFlexTime;
        public float LastMotionTime;
        public float NextMotionTime;
        public Transform Root;
        public int VisualId;
        public float PriorityDistance;
        public bool KeepLoaded;
        public float Heading;
        public string PositionSource;
        public float TargetLength;
        public bool Pursuing;
        public Vector3 PursuitTarget;
        public BiteSequence Bites;
        public Vector3 NibbleRetreatPoint;
        public bool SwimmingAway;
        public Vector3 Velocity;
        public Vector3 SwimTarget;
        public float NextSwimDecision;
        public float CruiseFactor;
        public float LastFlexHeading;
        public float TurnBend;
        public bool HasFlexHeading;
        public bool Scattering;
        public Vector3 ScatterThreat;
        public float ScatterEndTime;
    }

    private static ConfigEntry<bool> _enabled;
    private static ConfigEntry<int> _populationSize;
    private static ConfigEntry<int> _minimumSchoolSize;
    private static ConfigEntry<int> _maximumSchoolSize;
    private static ConfigEntry<float> _poolLoadDistance;
    private static ConfigEntry<float> _poolUnloadDistance;
    private static ConfigEntry<float> _respawnSeconds;
    private static ConfigEntry<float> _roamRadius;
    private static ConfigEntry<float> _roamSpeed;
    private static ConfigEntry<float> _swimAcceleration;
    private static ConfigEntry<float> _swimTurnRate;
    private static ConfigEntry<float> _surfaceOffset;
    private static ConfigEntry<float> _nativeSurfaceOffset;
    private static ConfigEntry<float> _nativeShadowThickness;
    private static ConfigEntry<float> _shadowSize;
    private static ConfigEntry<float> _bodyFlex;
    private static ConfigEntry<float> _selectionRadius;
    private static ConfigEntry<float> _approachSpeed;
    private static ConfigEntry<float> _biteDistance;
    private static ConfigEntry<int> _minimumBites;
    private static ConfigEntry<int> _maximumBites;
    private static ConfigEntry<float> _nibbleCycleSeconds;
    private static ConfigEntry<float> _nibbleRetreatDistance;
    private static ConfigEntry<float> _escapeSeconds;
    private static ConfigEntry<float> _escapeSpeed;
    private static ConfigEntry<float> _scatterRadius;
    private static ConfigEntry<float> _scatterSeconds;
    private static ConfigEntry<float> _scatterSpeed;
    private static ConfigEntry<bool> _runScatterEnabled;
    private static ConfigEntry<float> _runScatterRadius;
    private static ConfigEntry<float> _runScatterCooldown;
    private static ConfigEntry<float> _runScatterMinimumSpeed;
    private static ConfigEntry<bool> _splashScatterEnabled;
    private static ConfigEntry<float> _splashScatterRadius;
    private static ConfigEntry<bool> _strictFiniteMode;
    private static ConfigEntry<bool> _verboseTrace;
    private static ConfigEntry<bool> _performanceLog;
    private static long _tickSum, _tickMax;
    private static int _tickCount, _flexCount, _scanCount;
    private static float _nextPerformanceLog;
    private static uint _fieldId;
    private static float _nextConditionCheck;
    private static bool _dryField;
    private static bool _dryCandidate;
    private static readonly List<Preview> Nearby = new();
    private static readonly Queue<Preview> PendingVisuals = new();
    private static readonly (int X, int Y)[] Directions = { (-1, 0), (1, 0), (0, 1), (0, -1) };
    private static BepInEx.Logging.ManualLogSource _log;

    private static readonly List<Preview> Previews = new();
    private static readonly List<Habitat> Habitats = new();
    private static readonly Dictionary<string, ExtractedMeshData> ExtractedMeshes = new();
    private static readonly HashSet<string> MissingExtractedMeshes = new();
    private static readonly System.Random PlacementRandom = new();
    private static string _conditionSignature = string.Empty;
    private static int _generation;
    private static float _nextRefreshTime;
    private static float _nextPoolScanTime;
    private static bool _buildingPopulation;
    private static Vector3 _populationOrigin;
    private static bool _fishingActive;
    private static bool _populationInitialized;
    private static bool _reservationInjected;
    private static bool _catchConfirmed;
    private static Preview _reservedPreview;
    private static FishingMasterData _reservedMaster;
    private static int _loggedReadyGeneration = -1;
    private static int _loggedNativeGeneration = -1;
    private static int _lastTickFrame = -1;
    private static string _diagnosticState = string.Empty;
    private static string _meshPayloadRoot = string.Empty;
    private static Vector3 _lastPlayerMotionPosition;
    private static float _lastPlayerMotionTime;
    private static float _nextRunScatterTime;
    private static bool _hasPlayerMotionSample;

    public override void Load()
    {
        _enabled = Config.Bind("General", "Enabled", true,
            "Show pre-cast roaming fish silhouettes in currently valid fishing habitats.");
        _populationSize = Config.Bind("Population", "VisibleFish", 6,
            "Maximum number of fish visuals kept loaded near the player (1-32).");
        _minimumSchoolSize = Config.Bind("Population", "MinimumFishPerPool", 2,
            "Minimum finite school created when a fishing pool is first approached (1-12).");
        _maximumSchoolSize = Config.Bind("Population", "MaximumFishPerPool", 4,
            "Maximum finite school for the largest fishing pools (1-24).");
        _poolLoadDistance = Config.Bind("Population", "PoolLoadDistance", 16f,
            "Distance in metres at which an unvisited pool creates and loads its finite school.");
        _poolUnloadDistance = Config.Bind("Population", "PoolUnloadDistance", 23f,
            "Distance in metres at which a visited pool unloads visuals but keeps its fish state.");
        _respawnSeconds = Config.Bind("Population", "RespawnSeconds", 120f,
            "Seconds after a catch before that pool recovers one fish; replacements are staggered.");
        _roamRadius = Config.Bind("Visual", "RoamRadius", 0.30f,
            "Movement radius inside a validated fishing grid cell.");
        _roamSpeed = Config.Bind("Visual", "RoamSpeed", 0.55f,
            "Maximum cruising speed of roaming silhouettes.");
        _swimAcceleration = Config.Bind("Visual", "SwimAcceleration", 0.75f,
            "Acceleration used by the burst-and-coast roaming model.");
        _swimTurnRate = Config.Bind("Visual", "SwimTurnRate", 105f,
            "Maximum roaming turn rate in degrees per second.");
        _surfaceOffset = Config.Bind("Visual", "SurfaceOffset", 0.025f,
            "Vertical offset from the water point returned by the game.");
        _nativeSurfaceOffset = Config.Bind("Visual", "NativeSurfaceOffset", 0.020f,
            "Height of the native fish silhouette's upper edge relative to the water surface.");
        _nativeShadowThickness = Config.Bind("Visual", "NativeShadowThickness", 0.045f,
            "Normalized vertical thickness of every rotated native fish shadow in metres.");
        _shadowSize = Config.Bind("Visual", "ShadowSize", 1.0f,
            "Global multiplier for readable shadow-size classes.");
        _bodyFlex = Config.Bind("Visual", "BodyFlex", 0.065f,
            "Base tail-wave amplitude as a fraction of fish length (0 disables it).");
        _selectionRadius = Config.Bind("Gameplay", "SelectionRadius", 3.0f,
            "How close the bobber must land for the nearest eligible fish to pursue it.");
        _approachSpeed = Config.Bind("Gameplay", "ApproachSpeed", 2.10f,
            "How quickly the nearest targeted silhouette swims to the bobber.");
        _biteDistance = Config.Bind("Gameplay", "BiteDistance", 0.20f,
            "Distance from the bobber at which the visible nibble sequence begins.");
        _minimumBites = Config.Bind("BiteBehavior", "MinimumBites", 1,
            "Minimum total splashes, including the reel cue (1-4).");
        _maximumBites = Config.Bind("BiteBehavior", "MaximumBites", 4,
            "Maximum total splashes, including the reel cue (1-4).");
        _nibbleCycleSeconds = Config.Bind("BiteBehavior", "NibbleCycleSeconds", 0.78f,
            "Shadow movement duration. The rod sets the time between splashes.");
        _nibbleRetreatDistance = Config.Bind("BiteBehavior", "NibbleRetreatDistance", 0.28f,
            "How far the fish backs away from the bobber between test bites.");
        _escapeSeconds = Config.Bind("BiteBehavior", "EscapeSeconds", 1.45f,
            "Seconds a missed or cancelled fish escapes before it can be targeted again.");
        _escapeSpeed = Config.Bind("BiteBehavior", "EscapeSpeed", 1.8f,
            "Swimming speed of a missed or cancelled fish as it leaves.");
        _scatterRadius = Config.Bind("SchoolReaction", "ScatterRadius", 3.25f,
            "Fish this close to the selected fish scatter away from the bobber.");
        _scatterSeconds = Config.Bind("SchoolReaction", "ScatterSeconds", 2.1f,
            "How long nearby fish keep making connected-cell escape moves.");
        _scatterSpeed = Config.Bind("SchoolReaction", "ScatterSpeed", 1.35f,
            "Maximum speed of startled nearby fish.");
        _runScatterEnabled = Config.Bind("SchoolReaction", "RunScatterEnabled", true,
            "Running near the shoreline startles nearby visible fish; walking remains quiet.");
        _runScatterRadius = Config.Bind("SchoolReaction", "RunScatterRadius", 4.25f,
            "Horizontal distance in metres at which running footsteps startle fish.");
        _runScatterCooldown = Config.Bind("SchoolReaction", "RunScatterCooldown", 0.75f,
            "Minimum seconds between running-footstep disturbance pulses.");
        _runScatterMinimumSpeed = Config.Bind("SchoolReaction", "RunScatterMinimumSpeed", 1.75f,
            "Measured movement speed required in addition to the game's native running state.");
        _splashScatterEnabled = Config.Bind("SchoolReaction", "SplashScatterEnabled", true,
            "Jumping or falling into water startles nearby fish at the splash position.");
        _splashScatterRadius = Config.Bind("SchoolReaction", "SplashScatterRadius", 6f,
            "Splash disturbance radius in metres; fish at other water elevations are excluded.");
        _strictFiniteMode = Config.Bind("Gameplay", "StrictFiniteMode", true,
            "Only a displayed fish reaching the bobber may release the native bite lottery.");
        _verboseTrace = Config.Bind("Diagnostics", "VerboseTrace", false,
            "Log population construction and preview-to-catch reservations.");
        _performanceLog = Config.Bind("Diagnostics", "PerformanceLog", false,
            "Report population timing and stage peaks once a minute, including separate prefab and cast timings.");
        _log = Log;
        _meshPayloadRoot = Path.Combine(
            Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? string.Empty,
            "meshes"
        );

        var harmony = new Harmony(PluginGuid);
        harmony.PatchAll(typeof(Patches));
        ConfigureCatches(harmony);
        _log.LogInfo(
            $"{PluginName} {PluginVersion} loaded; native fish shadows use head-anchored flex; " +
            "optional locally generated mesh payloads enable it for every shadow class."
        );
    }

    private static uint ActiveFieldId(FieldManager field)
    {
        if (field == null)
            return 0u;
        if (field.CurrentFieldId != 0u)
            return field.CurrentFieldId;
        return field.CurrentFieldRoot?.SeasonalFieldId ?? 0u;
    }

    private static string CurrentSignature(out string waitingFor)
    {
        waitingFor = string.Empty;
        try
        {
            FieldManager field = FieldManager.Instance;
            if (field == null)
            {
                waitingFor = "FieldManager";
                return string.Empty;
            }
            uint fieldId = ActiveFieldId(field);
            if (fieldId == 0u)
            {
                waitingFor = "active field id";
                return string.Empty;
            }
            DateManager date = DateManager.Instance;
            if (date == null)
            {
                waitingFor = "DateManager";
                return string.Empty;
            }
            WeatherManager weather = WeatherManager.Instance;
            if (weather == null)
            {
                waitingFor = "WeatherManager";
                return string.Empty;
            }
            ToolManager tool = ToolManager.Instance;
            if (tool == null)
            {
                waitingFor = "ToolManager";
                return string.Empty;
            }
            BokuMonoDateTime now = date.Now;
            // Population identity deliberately excludes hour, rod, and bait.
            // Once a fish has spawned it persists as a finite field actor until
            // leaving the field (or starting a new day), like Animal Crossing.
            return $"{fieldId}|{now.Year}|{now.Month}|{now.Day}|" +
                   $"{(int)weather.TodayWeather}|{weather.TodayWindLevel}";
        }
        catch (Exception exception)
        {
            waitingFor = $"condition read ({exception.GetType().Name}: {exception.Message})";
            return string.Empty;
        }
    }

    private static void ReportState(string state)
    {
        if (!_verboseTrace.Value || state == _diagnosticState)
            return;
        _diagnosticState = state;
        _log.LogInfo($"STATE {state}");
    }

    private static void TickPopulation()
    {
        int frame = Time.frameCount;
        if (_lastTickFrame == frame)
            return;
        _lastTickFrame = frame;

        if (!_enabled.Value)
        {
            if (_conditionSignature.Length != 0 || _fishingActive)
                ClearPopulation();
            return;
        }

        if (!_performanceLog.Value)
        {
            UpdatePopulation();
            return;
        }
        long start = Stopwatch.GetTimestamp();
        UpdatePopulation();
        long elapsed = Stopwatch.GetTimestamp() - start;
        _tickSum += elapsed;
        if (elapsed > Stopwatch.Frequency * 16 / 1000)
            _slowTicks++;
        _tickMax = Math.Max(_tickMax, elapsed);
        if (++_tickCount == 1)
            _nextPerformanceLog = Time.realtimeSinceStartup + 60f;
        else if (Time.realtimeSinceStartup >= _nextPerformanceLog)
        {
            double ms = 1000.0 / Stopwatch.Frequency;
            _log.LogInfo($"PERF population tick mean={ms * _tickSum / _tickCount:F3}ms " +
                $"max={ms * _tickMax:F3}ms ticks={_tickCount} scans={_scanCount} " +
                $"flexes={_flexCount} loaded={CountLoadedVisuals()} " + StageSummary(ms));
            Array.Clear(Peak);
            _slowTicks = 0;
            _tickSum = _tickMax = 0;
            _tickCount = _scanCount = _flexCount = 0;
        }
    }

    private static bool CheckConditions(float now, bool force)
    {
        uint id = ActiveFieldId(FieldManager.Instance);
        if (id == 0)
        {
            if (_fieldId != 0)
                ClearPopulation();
            return false;
        }
        if (!force && id == _fieldId && now < _nextConditionCheck)
            return _conditionSignature.Length != 0;

        string signature = CurrentSignature(out string waitingFor);
        if (string.IsNullOrEmpty(signature))
        {
            if (id != _fieldId)
                ClearPopulation();
            if (_verboseTrace.Value)
                ReportState($"waiting for {waitingFor}");
            return false;
        }
        if (signature != _conditionSignature)
        {
            ClearPopulation();
            _conditionSignature = signature;
            _fieldId = id;
            _nextRefreshTime = now + 0.05f;
        }
        _nextConditionCheck = now + 0.5f;
        return true;
    }

    private static void UpdatePopulation()
    {
        float now = Time.time;
        if (!_fishingActive)
        {
            using var conditions = new Timer(Stage.Conditions);
            if (!CheckConditions(now, false) || _dryField)
                return;
        }
        if (Previews.Count != 0)
        {
            using var motion = new Timer(Stage.Motion);
            UpdatePreviewMotion(now);
            if (!_fishingActive)
                UpdateRunningDisturbance(now);
        }
        if (_fishingActive)
            return;
        if (now < _nextRefreshTime || _buildingPopulation)
            return;

        // Separate cold topology, first lottery scan and prefab work. A cast
        // can still initialize its target immediately in FishingStartPrefix.
        if (!_populationInitialized)
        {
            using var topology = new Timer(Stage.Topology);
            InitializePoolTopology();
            return;
        }
        if (now >= _nextPoolScanTime)
        {
            using var scan = new Timer(Stage.Scan);
            _nextPoolScanTime = now + 0.5f;
            bool firstScan = Previews.Count == 0;
            RefreshNearbyPools();
            if (firstScan)
                return;
        }
        // Avoid allocating all prefabs, materials and meshes in the same frame.
        if (PendingVisuals.Count > 0)
        {
            using var visual = new Timer(Stage.Visual);
            CreateProceduralPreview(PendingVisuals.Dequeue());
        }
    }

    private static void InitializePoolTopology()
    {
        _buildingPopulation = true;
        try
        {
            FieldManager field = FieldManager.Instance;
            uint fieldId = ActiveFieldId(field);
            if (field == null || FishManager.Instance == null || fieldId == 0u ||
                field.ResidentData == null || !field.ResidentData.IsLoaded)
            {
                ReportState(
                    $"waiting for field data (field={fieldId}, fish={FishManager.Instance != null}, " +
                    $"resident={field?.ResidentData != null}, loaded={field?.ResidentData?.IsLoaded})"
                );
                _nextRefreshTime = Time.time + 2f;
                return;
            }

            if (!TryGetPlayerPosition(out _populationOrigin))
            {
                ReportState("waiting for player transform");
                _nextRefreshTime = Time.time + 0.75f;
                return;
            }
            bool complete = CollectHabitats(field);
            if (Habitats.Count == 0)
            {
                // Only cache a populated, loaded attribute table. Empty/late
                // data retries, and a cast always rechecks a negative result.
                _dryField = complete && _dryCandidate;
                _dryCandidate = complete;
                ReportState($"no FishingPossible habitats for field={fieldId}");
                _nextRefreshTime = Time.time + 3f;
                return;
            }
            _dryField = false;
            _populationInitialized = true;
            _nextPoolScanTime = 0f;
            ReportState($"pool topology ready ({Habitats.Count} pools, field={fieldId})");
            _nextRefreshTime = Time.time;
        }
        catch (Exception exception)
        {
            _log.LogWarning($"Population build deferred: {exception.Message}");
            _nextRefreshTime = Time.time + 3f;
        }
        finally
        {
            _buildingPopulation = false;
        }
    }

    private static void RefreshNearbyPools()
    {
        if (!TryGetPlayerPosition(out _populationOrigin))
            return;

        float loadDistance = Mathf.Clamp(_poolLoadDistance.Value, 5f, 50f);
        float unloadDistance = Math.Max(
            loadDistance + 3f,
            Mathf.Clamp(_poolUnloadDistance.Value, 8f, 80f)
        );
        int loadedLimit = Math.Max(1, Math.Min(32, _populationSize.Value));

        float now = Time.time;
        _scanCount++;
        foreach (Habitat habitat in Habitats)
        {
            float nearest = habitat.NearestDistanceSquared;
            if (nearest == float.MaxValue || habitat.LastScanPosition.x != _populationOrigin.x ||
                habitat.LastScanPosition.z != _populationOrigin.z)
            {
                nearest = float.MaxValue;
                foreach (Vector3 center in habitat.Centers.Values)
                    nearest = Math.Min(nearest, HorizontalSquared(center, _populationOrigin));
                habitat.NearestDistanceSquared = nearest;
                habitat.LastScanPosition = _populationOrigin;
            }
            if (nearest > loadDistance * loadDistance)
                continue;
            if (!habitat.SchoolInitialized)
            {
                if (now >= habitat.NextSpawnAttempt)
                    CreateSchool(habitat);
                continue;
            }
            if (now < habitat.NextRespawnTime)
                continue;
            if (CountSchoolFish(habitat) >= habitat.SchoolCapacity)
                habitat.NextRespawnTime = float.MaxValue;
            else if (TryCreateSchoolFish(habitat, FishManager.Instance))
            {
                habitat.NextRespawnTime = CountSchoolFish(habitat) >= habitat.SchoolCapacity
                    ? float.MaxValue : SchoolPolicy.Recovery(now, _respawnSeconds.Value);
                if (_verboseTrace.Value)
                    _log.LogInfo($"POOL recovered one fish group={habitat.GroupId}.");
            }
            else
                habitat.NextRespawnTime = now + 5f;
        }

        // A distant pool must not occupy every slot when the player reaches
        // another shore. Prefer already loaded fish within a 2 m margin.
        Nearby.Clear();
        PendingVisuals.Clear();
        foreach (Preview fish in Previews)
        {
            fish.KeepLoaded = false;
            bool loaded = fish.Object != null;
            float distance = fish.Habitat.NearestDistanceSquared;
            float range = loaded ? unloadDistance : loadDistance;
            if (!fish.SwimmingAway && distance > range * range)
                continue;
            fish.PriorityDistance = fish.SwimmingAway ? float.MinValue :
                MathF.Sqrt(HorizontalSquared(fish.WaterPoint, _populationOrigin)) - (loaded ? 2f : 0f);
            Nearby.Add(fish);
        }
        Nearby.Sort(static (a, b) => a.PriorityDistance.CompareTo(b.PriorityDistance));
        int wanted = Math.Min(loadedLimit, Nearby.Count);
        for (int i = 0; i < wanted; i++)
            Nearby[i].KeepLoaded = true;
        foreach (Preview fish in Previews)
            if (!fish.KeepLoaded && fish.Object != null)
                ReleasePreviewVisual(fish);
        for (int i = 0; i < wanted; i++)
            if (Nearby[i].Object == null)
                PendingVisuals.Enqueue(Nearby[i]);
    }

    private static void CreateSchool(Habitat habitat)
    {
        FishManager fish = FishManager.Instance;
        if (fish == null)
            return;

        habitat.NextSpawnAttempt = Time.time + 5f;
        if (habitat.SpawnCells.Count == 0)
        {
            var ranked = new List<(Vector2Int Grid, float Distance)>(habitat.Centers.Count);
            foreach (var cell in habitat.Centers)
                ranked.Add((new Vector2Int(cell.Key.X, cell.Key.Y),
                    HorizontalSquared(cell.Value, _populationOrigin)));
            ranked.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
            int localCells = Math.Min(128, ranked.Count);
            for (int i = 0; i < localCells; i++)
                habitat.SpawnCells.Add(ranked[i].Grid);
        }

        habitat.SchoolCapacity = SchoolPolicy.Capacity(habitat.Centers.Count,
            _minimumSchoolSize.Value, _maximumSchoolSize.Value);
        int created = 0;
        int waterRejected = 0;
        int spacingRejected = 0;
        int lotteryRejected = 0;
        int attempts = Math.Max(12, habitat.SchoolCapacity * 5);
        while (created < habitat.SchoolCapacity && attempts-- > 0)
        {
            if (!TryChooseWaterPoint(habitat, out Vector2Int grid, out Vector3 waterPoint))
            {
                waterRejected++;
                continue;
            }
            if (TooCloseToExisting(waterPoint, habitat))
            {
                spacingRejected++;
                continue;
            }
            if (!TryCreateSchoolFishAtPoint(habitat, fish, grid, waterPoint))
            {
                lotteryRejected++;
                continue;
            }
            created++;
        }
        habitat.SchoolInitialized = created > 0;
        habitat.NextRespawnTime = created < habitat.SchoolCapacity ? Time.time + 5f : float.MaxValue;
        if (_verboseTrace.Value)
            _log.LogInfo(
                $"POOL school initialized group={habitat.GroupId} cells={habitat.Centers.Count} " +
                $"capacity={habitat.SchoolCapacity} created={created} " +
                $"rejected(water={waterRejected},spacing={spacingRejected},lottery={lotteryRejected})."
            );
    }

    private static bool TryCreateSchoolFish(Habitat habitat, FishManager fish)
    {
        if (fish == null)
            return false;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (!TryChooseWaterPoint(habitat, out Vector2Int grid, out Vector3 waterPoint) ||
                TooCloseToExisting(waterPoint, habitat))
                continue;
            if (TryCreateSchoolFishAtPoint(habitat, fish, grid, waterPoint))
                return true;
        }
        return false;
    }

    private static bool TryCreateSchoolFishAtPoint(
        Habitat habitat,
        FishManager fish,
        Vector2Int grid,
        Vector3 waterPoint)
    {
        FishingMasterData master = RollPreview(fish, habitat.GroupId);
        if (master == null || !RevealPolicy.IsFish(master.ItemId) ||
            string.IsNullOrEmpty(master.ShadowModelId))
            return false;

        Previews.Add(new Preview
        {
            Generation = _generation,
            Habitat = habitat,
            GroupId = habitat.GroupId,
            Grid = grid,
            WaterPoint = waterPoint,
            Master = master,
            Phase = (float)(PlacementRandom.NextDouble() * Math.PI * 2.0),
            Heading = (float)(PlacementRandom.NextDouble() * 360.0),
            PositionSource = _lastPositionSource,
        });
        return true;
    }

    private static int CountSchoolFish(Habitat habitat)
    {
        int count = 0;
        for (int index = 0; index < Previews.Count; index++)
            if (Previews[index].Habitat == habitat)
                count++;
        return count;
    }

    private static int CountLoadedVisuals()
    {
        int loaded = 0;
        for (int index = 0; index < Previews.Count; index++)
            if (Previews[index].Object != null)
                loaded++;
        return loaded;
    }

    private static bool CollectHabitats(FieldManager field)
    {
        Habitats.Clear();
        uint fieldId = ActiveFieldId(field);
        int layerCount = 0;
        int attributeCount = 0;
        int fishingAttributeCount = 0;
        var layers = field.ResidentData.GetAttributeParamList(
            fieldId,
            LayerAttribute.FishingPossible
        );
        if (layers == null || layers.Count == 0)
            layers = field.ResidentData.GetAttributeParamList(fieldId);
        if (layers == null)
            return false;
        layerCount = layers.Count;

        for (int layerIndex = 0; layerIndex < layerCount; layerIndex++)
        {
            FieldAttributeParam layer = layers[layerIndex];
            var attributes = layer?.ParameterizedLayerAttributes;
            if (attributes == null || layer.FieldLayer?.Area == null)
                continue;
            for (int attributeIndex = 0, count = attributes.Count; attributeIndex < count; attributeIndex++)
            {
                ParameterizedLayerAttribute attribute = attributes[attributeIndex];
                attributeCount++;
                if (attribute == null || attribute.Attribute != LayerAttribute.FishingPossible)
                    continue;

                // IL2CPP proxy objects are not reliably downcast by C# `as`. The
                // game's own FieldAttributeManager.Fishing path calls this
                // conversion accessor instead, so mirror that native path exactly.
                ParameterizedLayerAttributeFishingPossible fishing =
                    attribute.ToFishingPossible;
                if (fishing != null && fishing.GroupId != 0u)
                {
                    fishingAttributeCount++;
                    AddConnectedPools(layer, fishing.GroupId);
                }
            }
        }

        if (_verboseTrace.Value)
        {
            _log.LogInfo(
                $"HABITATS field={fieldId} layers={layerCount} attributes={attributeCount} " +
                $"fishing={fishingAttributeCount} usable={Habitats.Count}."
            );
        }
        return attributeCount > 0 && fishingAttributeCount == 0;
    }

    private static void AddConnectedPools(FieldAttributeParam layer, uint groupId)
    {
        var bits = layer.FieldLayer.Area.Bits;
        if (bits == null || bits.Length == 0)
            return;
        var data = layer.FieldData;
        var grid = new PoolGrid(data.Width, data.GridSize, data.CenterX, data.CenterY);
        var remaining = grid.Cells(bits.AsSpan());
        GC.KeepAlive(bits);

        var queue = new Queue<(int X, int Y)>();
        var cells = new List<(int X, int Y)>(remaining);
        foreach (var start in cells)
        {
            if (!remaining.Remove(start))
                continue;
            var pool = new Habitat { GroupId = groupId };
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                var center = grid.Center(current.X, current.Y);
                pool.Centers[current] = new Vector3 { x = center.X, z = center.Z };
                foreach (var step in Directions)
                {
                    var neighbor = (current.X + step.X, current.Y + step.Y);
                    if (remaining.Remove(neighbor))
                        queue.Enqueue(neighbor);
                }
            }
            Habitats.Add(pool);
        }
    }

    private static bool TryChooseWaterPoint(Habitat habitat, out Vector2Int grid, out Vector3 waterPoint)
    {
        grid = habitat.SpawnCells[PlacementRandom.Next(habitat.SpawnCells.Count)];
        return TryResolveWaterPoint(habitat, grid, out waterPoint);
    }

    private static bool TryResolveWaterPoint(
        Habitat habitat,
        Vector2Int grid,
        out Vector3 waterPoint)
    {
        waterPoint = default;
        // GetFishingPoint returns a boxed IL2CPP ValueTuple. Its validity bit is
        // reliable in this game build, but Il2CppInterop currently reads Item1
        // (the Vector3) as zero. Resolve the same layer-4 water surface directly
        // from the field grid instead.
        var key = (grid.x, grid.y);
        if (habitat.Water.TryGetValue(key, out waterPoint))
        {
            _lastPositionSource = "cached";
            return true;
        }
        Vector3 gridWorld = habitat.Centers[key];
        Vector3 rayOrigin = new(
            gridWorld.x,
            Math.Max(gridWorld.y, _populationOrigin.y) + 48f,
            gridWorld.z
        );
        const int waterLayerMask = 1 << 4;
        if (Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            120f,
            waterLayerMask,
            QueryTriggerInteraction.Collide))
        {
            waterPoint = habitat.Water[key] = hit.m_Point;
            _lastPositionSource = "layer4-raycast";
            return true;
        }

        // Keep the native accessor as a fallback for a future interop build
        // where its boxed tuple vector is marshalled correctly.
        var result = FishManager.GetFishingPoint(grid, false);
        if (!result.Item2 || !UsableWaterPoint(result.Item1, gridWorld))
            return false;
        waterPoint = habitat.Water[key] = result.Item1;
        _lastPositionSource = "native-tuple";
        return true;
    }

    private static string _lastPositionSource = string.Empty;

    private static bool IsFinite(Vector3 value) =>
        !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
        !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
        !float.IsNaN(value.z) && !float.IsInfinity(value.z);

    private static bool UsableWaterPoint(Vector3 point, Vector3 expected)
    {
        if (!IsFinite(point))
            return false;
        float dx = point.x - expected.x;
        float dz = point.z - expected.z;
        return dx * dx + dz * dz < 2.25f;
    }

    private static bool TooCloseToExisting(Vector3 point, Habitat habitat)
    {
        for (int index = 0; index < Previews.Count; index++)
        {
            if (Previews[index].Habitat != habitat)
                continue;
            Vector3 other = Previews[index].WaterPoint;
            float dx = point.x - other.x;
            float dz = point.z - other.z;
            if (dx * dx + dz * dz < 1.15f * 1.15f)
                return true;
        }
        return false;
    }

    private static FishingMasterData RollPreview(FishManager fish, uint groupId)
    {
        DateManager date = DateManager.Instance;
        WeatherManager weather = WeatherManager.Instance;
        ToolManager tool = ToolManager.Instance;
        if (date == null || weather == null || tool == null)
            return null;

        UnityEngine.Random.State savedState = UnityEngine.Random.state;
        try
        {
            return fish.ExecuteLottery(
                groupId,
                tool.GetToolLevel(ToolType.FishingRod),
                date.Now,
                weather.TodayWeather,
                weather.TodayWindLevel,
                tool.CurrentFishingBaitId
            );
        }
        finally
        {
            UnityEngine.Random.state = savedState;
        }
    }

    private static void CreateProceduralPreview(Preview preview)
    {
        GameObject root = new($"RoamingFishPreview_{preview.Master.ItemId}");
        preview.Object = root;
        preview.Root = root.transform;
        preview.VisualId++;
        preview.HasFlexHeading = false;
        preview.LastMotionTime = preview.LastFlexTime = Time.time;
        preview.UpdateOffset = (float)PlacementRandom.NextDouble();
        preview.NextMotionTime = preview.LastMotionTime + preview.UpdateOffset / 30f;
        preview.NextFlexTime = preview.LastFlexTime + (1f - preview.UpdateOffset) / 15f;
        preview.Root.SetPositionAndRotation(preview.WaterPoint + new Vector3(0f, _surfaceOffset.Value, 0f),
            Quaternion.Euler(0f, preview.Heading, 0f));

        float averageCentimeters = Math.Max(1f, preview.Master.AverageSize);
        float targetLength = Mathf.Clamp(
            0.38f + 0.60f * Mathf.Sqrt(averageCentimeters / 100f),
            0.45f,
            1.35f
        ) * Mathf.Clamp(_shadowSize.Value, 0.5f, 1.75f);
        float widthRatio = ShadowWidthRatio(preview.Master.ShadowModelId);
        preview.TargetLength = targetLength;
        preview.Root.localScale = new Vector3(targetLength, targetLength, targetLength);

        Mesh mesh = CreateFishSilhouetteMesh(widthRatio, preview.Master.ShadowModelId);
        preview.OwnedMesh = mesh;
        // The short-lived fallback stays rigid. Only animate the visible prefab.
        MeshFilter filter = root.AddComponent<MeshFilter>();
        MeshRenderer renderer = root.AddComponent<MeshRenderer>();
        filter.sharedMesh = mesh;

        Camera camera = Camera.main;
        int previewLayer = ChooseVisibleWorldLayer(camera);
        root.layer = previewLayer;

        renderer.enabled = true;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            Material material = new(shader);
            Color shadow = new(0.018f, 0.065f, 0.080f, 0.82f);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", shadow);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", shadow);
            if (material.HasProperty("_Cull"))
                material.SetFloat("_Cull", 0f);
            if (material.HasProperty("_CullMode"))
                material.SetFloat("_CullMode", 0f);
            material.renderQueue = 3000;
            renderer.sharedMaterial = material;
            preview.OwnedMaterials.Add(material);
        }
        else
            _log.LogWarning("No compatible unlit silhouette shader was found.");

        root.SetActive(true);
        RequestNativePreview(preview, renderer);

        if (_verboseTrace.Value && _loggedReadyGeneration != _generation)
        {
            Vector3 viewport = camera != null
                ? camera.WorldToViewportPoint(root.transform.position)
                : new Vector3(-1f, -1f, -1f);
            bool layerVisible = camera != null &&
                (camera.cullingMask & (1 << previewLayer)) != 0;
            _log.LogInfo(
                $"PREVIEW ready procedural group={preview.GroupId} grid=({preview.Grid.x},{preview.Grid.y}) " +
                $"item={preview.Master.ItemId} model={preview.Master.ShadowModelId} " +
                $"water=({preview.WaterPoint.x:0.00},{preview.WaterPoint.y:0.00},{preview.WaterPoint.z:0.00}) " +
                $"source={preview.PositionSource} " +
                $"length={targetLength:0.00}m active={root.activeInHierarchy} renderer={renderer?.enabled} " +
                $"camera={(camera != null)} layer={previewLayer} visible={layerVisible} " +
                $"shader={shader?.name ?? "none"} " +
                $"viewport=({viewport.x:0.00},{viewport.y:0.00},{viewport.z:0.00})."
            );
            _loggedReadyGeneration = _generation;
        }
    }

    private static void RequestNativePreview(Preview preview, MeshRenderer fallbackRenderer)
    {
        ResourceManager resources = ResourceManager.Instance;
        if (resources == null || preview.Object == null ||
            string.IsNullOrEmpty(preview.Master?.ShadowModelId))
            return;

        int requestedGeneration = preview.Generation;
        int requestedVisual = preview.VisualId;
        string modelId = preview.Master.ShadowModelId;
        try
        {
            resources.InstantiatePrefab(modelId, preview.Root, new Action<GameObject>(native =>
            {
                using var callback = new Timer(Stage.Callback);
                if (native == null)
                    return;
                if (_generation != requestedGeneration || preview.VisualId != requestedVisual ||
                    preview.Generation != requestedGeneration || preview.Object == null)
                {
                    ResourceManager.Instance?.ReleasePrefab(native);
                    return;
                }

                preview.NativeObject = native;
                native.name = $"Native_{modelId}_{preview.Master.ItemId}";
                native.transform.localPosition = Vector3.zero;
                // Reel-up prefabs are authored with their long fish axis on Y.
                // Lay that exact mesh flat on XZ and normalize it to the same
                // readable world length used by the procedural fallback.
                native.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float nativeLength = NativeModelLength(modelId);
                float nativeScale = preview.TargetLength / Math.Max(0.05f, nativeLength);
                float nativeThickness = NativeModelThickness(modelId);
                float verticalScale = Mathf.Clamp(
                    _nativeShadowThickness.Value,
                    0.015f,
                    0.12f
                ) / Math.Max(0.02f, nativeThickness);
                // After the 90-degree X rotation, prefab-local Z is world Y.
                // Normalize that axis separately so large full-bodied catch
                // meshes read as surface shadows instead of deep refracted fish.
                native.transform.localScale = new Vector3(
                    nativeScale,
                    nativeScale,
                    verticalScale
                );

                int visibleLayer = ChooseVisibleWorldLayer(Camera.main);
                SetLayerRecursively(native.transform, visibleLayer);
                FishShadow[] fishShadows = native.GetComponentsInChildren<FishShadow>(true);
                for (int index = 0; index < fishShadows.Length; index++)
                    fishShadows[index].enabled = false;

                native.SetActive(true);
                int bendableMeshes = 0;
                int extractedMeshes = 0;
                MeshFilter[] filters = _bodyFlex.Value > 0.0001f
                    ? (MeshFilter[])native.GetComponentsInChildren<MeshFilter>(true)
                    : Array.Empty<MeshFilter>();
                for (int index = 0; index < filters.Length; index++)
                {
                    Mesh source = filters[index].sharedMesh;
                    if (source == null)
                        continue;
                    try
                    {
                        Mesh clone;
                        if (TryCreateExtractedMesh(modelId, out clone, out var data))
                            extractedMeshes++;
                        else if (source.isReadable)
                        {
                            clone = UnityEngine.Object.Instantiate(source);
                            clone.name = $"{source.name}_RoamingFlex";
                        }
                        else
                            continue;
                        clone.MarkDynamic();
                        filters[index].sharedMesh = clone;
                        preview.OwnedNativeMeshes.Add(clone);
                        if (RegisterBendMesh(preview, clone, data))
                            bendableMeshes++;
                    }
                    catch (Exception exception)
                    {
                        if (_verboseTrace.Value)
                            _log.LogWarning(
                                $"Native flex unavailable for {modelId}/{source.name}: {exception.Message}"
                            );
                    }
                }
                Renderer[] renderers = native.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                float highestPoint = float.MinValue;
                for (int index = 0; index < renderers.Length; index++)
                {
                    renderers[index].enabled = true;
                    renderers[index].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderers[index].receiveShadows = false;
                    highestPoint = Math.Max(highestPoint, renderers[index].bounds.max.y);
                    hasBounds = true;
                    Material[] materials = renderers[index].materials;
                    for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                    {
                        Material material = materials[materialIndex];
                        if (material == null)
                            continue;
                        Color shadow = new(0.018f, 0.065f, 0.080f, 0.88f);
                        if (material.HasProperty("_BaseColor"))
                            material.SetColor("_BaseColor", shadow);
                        if (material.HasProperty("_Color"))
                            material.SetColor("_Color", shadow);
                        preview.OwnedMaterials.Add(material);
                    }
                }
                if (hasBounds)
                {
                    Vector3 worldPosition = native.transform.position;
                    worldPosition.y += preview.WaterPoint.y +
                        Mathf.Clamp(_nativeSurfaceOffset.Value, -0.03f, 0.08f) -
                        highestPoint;
                    native.transform.position = worldPosition;
                }
                if (fallbackRenderer != null)
                    fallbackRenderer.enabled = false;

                if (_verboseTrace.Value && _loggedNativeGeneration != requestedGeneration)
                {
                    _log.LogInfo(
                        $"NATIVE preview ready item={preview.Master.ItemId} model={modelId} " +
                        $"renderers={renderers.Length} flexibleMeshes={bendableMeshes} " +
                        $"extractedMeshes={extractedMeshes} layer={visibleLayer}."
                    );
                    _loggedNativeGeneration = requestedGeneration;
                }
            }));
        }
        catch (Exception exception)
        {
            if (_verboseTrace.Value)
                _log.LogWarning(
                    $"Native preview load failed for {modelId}; procedural fallback retained: " +
                    exception.Message
                );
        }
    }

    private static bool TryCreateExtractedMesh(string modelId, out Mesh mesh, out ExtractedMeshData data)
    {
        mesh = null;
        if (!TryLoadExtractedMesh(modelId, out data))
            return false;
        mesh = new Mesh { name = $"{modelId}_ExtractedWritable" };
        mesh.vertices = data.Vertices;
        mesh.normals = data.Normals;
        mesh.uv = data.Uvs;
        mesh.triangles = data.Indices;
        mesh.RecalculateBounds();
        return true;
    }

    private static bool TryLoadExtractedMesh(string modelId, out ExtractedMeshData data)
    {
        if (ExtractedMeshes.TryGetValue(modelId, out data))
            return true;
        if (MissingExtractedMeshes.Contains(modelId) || string.IsNullOrEmpty(_meshPayloadRoot))
            return false;

        string path = Path.Combine(_meshPayloadRoot, modelId + ".rfmesh");
        if (!File.Exists(path))
        {
            MissingExtractedMeshes.Add(modelId);
            return false;
        }
        try
        {
            using FileStream stream = File.OpenRead(path);
            using BinaryReader reader = new(stream);
            byte[] magic = reader.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != (byte)'R' || magic[1] != (byte)'F' ||
                magic[2] != (byte)'M' || magic[3] != (byte)'1')
                throw new InvalidDataException("invalid RFM1 header");
            int vertexCount = reader.ReadInt32();
            int indexCount = reader.ReadInt32();
            if (vertexCount <= 0 || vertexCount > 100000 || indexCount <= 0 ||
                indexCount > 600000 || indexCount % 3 != 0)
                throw new InvalidDataException(
                    $"invalid geometry counts ({vertexCount} vertices, {indexCount} indices)"
                );

            Vector3[] vertices = new Vector3[vertexCount];
            Vector3[] normals = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];
            for (int index = 0; index < vertexCount; index++)
            {
                vertices[index] = new Vector3(
                    reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()
                );
                normals[index] = new Vector3(
                    reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()
                );
                uvs[index] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            int[] indices = new int[indexCount];
            for (int index = 0; index < indexCount; index++)
            {
                uint value = reader.ReadUInt32();
                if (value >= vertexCount)
                    throw new InvalidDataException($"index {value} exceeds vertex count");
                indices[index] = (int)value;
            }
            if (stream.Position != stream.Length)
                throw new InvalidDataException("unexpected trailing mesh data");

            data = new ExtractedMeshData
            {
                Vertices = vertices,
                Normals = normals,
                Uvs = uvs,
                Indices = indices,
            };
            ExtractedMeshes.Add(modelId, data);
            if (_verboseTrace.Value)
                _log.LogInfo(
                    $"MESH loaded writable {modelId}: {vertexCount} vertices, " +
                    $"{indexCount / 3} triangles."
                );
            return true;
        }
        catch (Exception exception)
        {
            MissingExtractedMeshes.Add(modelId);
            _log.LogWarning($"Writable mesh {modelId} rejected: {exception.Message}");
            data = null;
            return false;
        }
    }

    private static bool RegisterBendMesh(Preview preview, Mesh mesh, ExtractedMeshData source)
    {
        if (mesh == null || !mesh.isReadable)
            return false;
        // Writable payloads already contain the rest pose. Native readable
        // clones without a payload still need their own readback.
        source ??= new ExtractedMeshData { Vertices = mesh.vertices, Normals = mesh.normals };
        var vertices = source.Vertices;
        var normals = source.Normals;
        if (vertices == null || vertices.Length == 0)
            return false;

        if (source.Waves == null)
        {
            float minimum = float.MaxValue, maximum = float.MinValue;
            foreach (var vertex in vertices)
            {
                minimum = Math.Min(minimum, vertex.y);
                maximum = Math.Max(maximum, vertex.y);
            }
            float length = maximum - minimum;
            if (length < 0.001f)
                return false;
            source.AxisLength = length;
            source.Waves = new SwimWave[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                source.Waves[i] = new SwimWave(1f - Math.Clamp((vertices[i].y - minimum) / length, 0f, 1f));
        }
        // Only immutable data is shared. Every fish owns its own output buffers.
        preview.BendMeshes.Add(new BendMesh
        {
            Mesh = mesh,
            RestVertices = vertices,
            WorkingVertices = new Il2CppStructArray<Vector3>(vertices.Length),
            RestNormals = normals != null && normals.Length == vertices.Length
                ? normals
                : null,
            WorkingNormals = normals != null && normals.Length == vertices.Length
                ? new Il2CppStructArray<Vector3>(normals.Length)
                : null,
            Waves = source.Waves,
            AxisLength = source.AxisLength,
        });
        return true;
    }

    private static void SetLayerRecursively(Transform transform, int layer)
    {
        if (transform == null)
            return;
        transform.gameObject.layer = layer;
        for (int index = 0; index < transform.childCount; index++)
            SetLayerRecursively(transform.GetChild(index), layer);
    }

    private static float NativeModelLength(string modelId)
    {
        return modelId switch
        {
            "anml_wld_010_00" => 0.324945f,
            "anml_wld_010_01" => 0.815285f,
            "anml_wld_010_02" => 0.324945f,
            "anml_wld_020_00" => 1.112492f,
            "anml_wld_030_00" => 0.910737f,
            _ => 0.325f,
        };
    }

    private static float NativeModelThickness(string modelId)
    {
        return modelId switch
        {
            "anml_wld_010_00" => 0.063f,
            "anml_wld_010_01" => 0.476f,
            "anml_wld_010_02" => 0.063f,
            "anml_wld_020_00" => 0.552f,
            "anml_wld_030_00" => 0.405f,
            _ => 0.063f,
        };
    }

    private static Mesh CreateFishSilhouetteMesh(float widthRatio, string modelId)
    {
        float halfWidth = Mathf.Clamp(widthRatio * 0.5f, 0.10f, 0.32f);
        float nose = modelId == "anml_wld_030_00" ? 0.43f : 0.50f;
        float rear = modelId == "anml_wld_010_01" ? -0.39f : -0.34f;

        List<Vector3> vertices = new()
        {
            new Vector3(0f, 0f, 0.05f),
            new Vector3(0f, 0f, nose),
            new Vector3(halfWidth * 0.48f, 0f, 0.43f),
            new Vector3(halfWidth * 0.84f, 0f, 0.28f),
            new Vector3(halfWidth, 0f, 0.05f),
            new Vector3(halfWidth * 0.88f, 0f, -0.17f),
            new Vector3(halfWidth * 0.52f, 0f, -0.30f),
            new Vector3(halfWidth * 0.22f, 0f, rear),
            new Vector3(-halfWidth * 0.22f, 0f, rear),
            new Vector3(-halfWidth * 0.52f, 0f, -0.30f),
            new Vector3(-halfWidth * 0.88f, 0f, -0.17f),
            new Vector3(-halfWidth, 0f, 0.05f),
            new Vector3(-halfWidth * 0.84f, 0f, 0.28f),
            new Vector3(-halfWidth * 0.48f, 0f, 0.43f),
        };
        List<int> triangles = new();
        for (int edge = 1; edge <= 13; edge++)
        {
            triangles.Add(0);
            triangles.Add(edge);
            triangles.Add(edge == 13 ? 1 : edge + 1);
        }

        // Forked tail, plus two small side fins. These make the silhouette read
        // as a fish at gameplay-camera distance instead of an oval marker.
        int tail = vertices.Count;
        vertices.Add(new Vector3(-halfWidth * 0.18f, 0f, rear + 0.01f));
        vertices.Add(new Vector3(halfWidth * 0.18f, 0f, rear + 0.01f));
        vertices.Add(new Vector3(halfWidth * 0.92f, 0f, -0.52f));
        vertices.Add(new Vector3(0f, 0f, -0.44f));
        vertices.Add(new Vector3(-halfWidth * 0.92f, 0f, -0.52f));
        triangles.AddRange(new[]
        {
            tail, tail + 1, tail + 3,
            tail + 1, tail + 2, tail + 3,
            tail, tail + 3, tail + 4,
        });

        int fins = vertices.Count;
        vertices.Add(new Vector3(halfWidth * 0.55f, 0f, -0.02f));
        vertices.Add(new Vector3(halfWidth * 1.25f, 0f, -0.18f));
        vertices.Add(new Vector3(halfWidth * 0.42f, 0f, -0.20f));
        vertices.Add(new Vector3(-halfWidth * 0.55f, 0f, -0.02f));
        vertices.Add(new Vector3(-halfWidth * 1.25f, 0f, -0.18f));
        vertices.Add(new Vector3(-halfWidth * 0.42f, 0f, -0.20f));
        triangles.AddRange(new[]
        {
            fins, fins + 1, fins + 2,
            fins + 3, fins + 5, fins + 4,
        });

        Mesh mesh = new() { name = $"RoamingFish_{modelId}" };
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }

    private static int ChooseVisibleWorldLayer(Camera camera)
    {
        // The game's native fish visual is layer 16. Camera.main in field scenes
        // excludes layer 0, which made the earlier procedural object invisible.
        if (camera != null && (camera.cullingMask & (1 << 16)) != 0)
            return 16;

        try
        {
            Transform player = GameController.Instance?.GetPlayerTransform();
            int playerLayer = player?.gameObject?.layer ?? -1;
            if (playerLayer >= 0 && playerLayer < 32 &&
                (camera == null || (camera.cullingMask & (1 << playerLayer)) != 0))
                return playerLayer;
        }
        catch
        {
            // Fall through to the first camera-visible non-UI layer.
        }

        if (camera != null)
        {
            for (int layer = 0; layer < 32; layer++)
            {
                if (layer != 5 && (camera.cullingMask & (1 << layer)) != 0)
                    return layer;
            }
        }
        return 16;
    }

    private static float ShadowWidthRatio(string modelId)
    {
        if (modelId == "anml_wld_020_00")
            return 0.38f;
        if (modelId == "anml_wld_030_00")
            return 0.42f;
        if (modelId == "anml_wld_010_01")
            return 0.32f;
        if (modelId == "anml_wld_010_02")
            return 0.28f;
        return 0.24f;
    }

    private static void UpdatePreviewMotion(float now)
    {
        if (Time.deltaTime <= 0f)
            return;
        float radius = Mathf.Clamp(_roamRadius.Value, 0f, 0.42f);
        float speed = Mathf.Clamp(_roamSpeed.Value, 0f, 1.5f);
        for (int index = Previews.Count - 1; index >= 0; index--)
        {
            Preview preview = Previews[index];
            if (preview.Root is null)
                continue;
            bool flexDue = now >= preview.NextFlexTime && preview.BendMeshes.Count != 0;
            if (!preview.Pursuing && !preview.Scattering && !flexDue && now < preview.NextMotionTime)
                continue;
            if (preview.Root == null || (preview.Pursuing && !preview.Object.activeSelf))
                continue;
            if (flexDue)
                UpdateBodyFlex(preview, now);

            if (preview.Pursuing)
            {
                if (preview.Bites != null)
                    continue;

                Vector3 current = preview.Root.position;
                Vector3 target = preview.PursuitTarget +
                    new Vector3(0f, _surfaceOffset.Value, 0f);
                Vector3 delta = target - current;
                delta.y = 0f;
                float distance = delta.magnitude;
                float biteDistance = Mathf.Clamp(_biteDistance.Value, 0.08f, 0.5f);
                float retreatDistance = Mathf.Clamp(_nibbleRetreatDistance.Value, 0.10f, 0.55f);
                float approachDistance = Math.Max(biteDistance, retreatDistance);
                Vector3 direction = distance > 0.001f ? delta / distance : new Vector3(
                    Mathf.Sin(preview.Heading * Mathf.Deg2Rad),
                    0f,
                    Mathf.Cos(preview.Heading * Mathf.Deg2Rad)
                );
                float desiredHeading = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                preview.Heading = Mathf.MoveTowardsAngle(
                    preview.Heading,
                    desiredHeading,
                    Mathf.Clamp(_swimTurnRate.Value, 30f, 240f) * Time.deltaTime
                );
                preview.Root.rotation = Quaternion.Euler(0f, preview.Heading, 0f);
                float headingError = Math.Abs(Mathf.DeltaAngle(preview.Heading, desiredHeading));
                if (distance <= approachDistance + 0.015f && headingError <= 3f)
                {
                    preview.Velocity = Vector3.zero;
                    preview.NibbleRetreatPoint = current;
                    preview.Heading = desiredHeading;
                    preview.Root.rotation = Quaternion.Euler(0f, desiredHeading, 0f);
                    preview.Bites = new BiteSequence(PlacementRandom, _minimumBites.Value, _maximumBites.Value);
                    if (_verboseTrace.Value)
                        _log.LogInfo($"TARGET aligned item={preview.Master.ItemId} splashes={preview.Bites.Total}");
                    continue;
                }

                float approach = Mathf.Clamp(_approachSpeed.Value, 0.4f, 4f);
                // Face the bobber before advancing. Rebuild velocity along the
                // fish's current heading so old roaming momentum cannot strafe
                // it sideways, and ease to a stop at the nibble staging point.
                float alignment = 1f - Mathf.SmoothStep(0f, 1f, headingError / 60f);
                float remaining = Math.Max(0f, distance - approachDistance);
                float desiredSpeed = Math.Min(approach, remaining * 3f) * alignment;
                float nextSpeed = Mathf.MoveTowards(
                    preview.Velocity.magnitude,
                    desiredSpeed,
                    approach * 2.5f * Time.deltaTime
                );
                Vector3 forward = new(
                    Mathf.Sin(preview.Heading * Mathf.Deg2Rad),
                    0f,
                    Mathf.Cos(preview.Heading * Mathf.Deg2Rad)
                );
                // A fish facing away pivots first, including casts right beside it.
                if (headingError >= 60f || remaining <= 0f)
                    nextSpeed = 0f;
                nextSpeed = Math.Min(nextSpeed, remaining / Math.Max(Time.deltaTime, 0.001f));
                preview.Velocity = forward * nextSpeed;
                Vector3 movement = preview.Velocity * Time.deltaTime;
                preview.Root.position = current + movement;
                continue;
            }

            if (preview.Scattering)
            {
                preview.LastMotionTime = now;
                UpdateScatterSwim(preview);
                continue;
            }

            // Idle movement need not cross the Unity boundary on every
            // rendered frame. Pursuit, nibbles, scattering and escapes bypass this.
            if (now < preview.NextMotionTime)
                continue;
            float period = HorizontalSquared(preview.WaterPoint, _populationOrigin) > 100f
                ? 1f / 12f : 1f / 30f;
            preview.NextMotionTime = SwimMath.NextUpdate(preview.NextMotionTime, now, period, preview.UpdateOffset);
            float elapsed = Math.Clamp(now - preview.LastMotionTime, 0f, 0.12f);
            preview.LastMotionTime = now;
            UpdateRoamingSwim(preview, radius, speed, elapsed, now);
        }
    }

    private static void UpdateBodyFlex(Preview preview, float now)
    {
        // Target motion and hook timing still run every frame. Stagger just
        // the mesh work, independently of display refresh and time scale.
        float rate = preview.Pursuing || preview.SwimmingAway ? 24f :
            HorizontalSquared(preview.WaterPoint, _populationOrigin) > 100f ? 6f : 15f;
        float period = 1f / rate;
        preview.NextFlexTime = SwimMath.NextUpdate(preview.NextFlexTime, now, period, 1f - preview.UpdateOffset);
        float flex = Math.Clamp(_bodyFlex.Value, 0f, 0.12f);
        if (flex <= 0.0001f)
            return;
        _flexCount++;
        float stepSeconds = Math.Clamp(now - preview.LastFlexTime, 0.001f, 0.25f);
        preview.LastFlexTime = now;
        float movement = MathF.Sqrt(preview.Velocity.x * preview.Velocity.x +
            preview.Velocity.z * preview.Velocity.z);
        float referenceSpeed = Math.Max(0.20f, _roamSpeed.Value);
        float speedActivity = Math.Clamp(movement / referenceSpeed, 0f, 1f);
        float activity = 0.48f + 0.52f * speedActivity;
        float cyclesPerSecond = 0.62f + 1.13f * speedActivity;
        preview.Phase += stepSeconds * Mathf.PI * 2f * cyclesPerSecond;

        if (!preview.HasFlexHeading)
        {
            preview.LastFlexHeading = preview.Heading;
            preview.HasFlexHeading = true;
        }
        float signedTurnRate = SwimMath.DeltaHeading(preview.LastFlexHeading, preview.Heading) / stepSeconds;
        preview.LastFlexHeading = preview.Heading;
        float normalizedTurn = Math.Clamp(
            signedTurnRate / Math.Max(45f, _swimTurnRate.Value),
            -1f,
            1f
        );
        float turnBlend = 1f - MathF.Exp(-stepSeconds * 5.5f);
        preview.TurnBend += (normalizedTurn - preview.TurnBend) * turnBlend;

        var phase = SwimWave.Phase(preview.Phase);
        float scale = flex * activity;
        foreach (BendMesh bend in preview.BendMeshes)
        {
            float amplitude = bend.AxisLength * scale;
            // Reuse the actual IL2CPP buffers. Converting managed arrays on
            // each assignment allocates and copies a new native array.
            Span<Vector3> vertices = bend.WorkingVertices.AsSpan();
            Span<Vector3> normals = bend.WorkingNormals == null
                ? Span<Vector3>.Empty : bend.WorkingNormals.AsSpan();
            for (int vertexIndex = 0; vertexIndex < bend.RestVertices.Length; vertexIndex++)
            {
                Vector3 vertex = bend.RestVertices[vertexIndex];
                float axis = vertex.y;
                bend.Waves[vertexIndex].Evaluate(phase, preview.TurnBend, amplitude, scale,
                    out float centerline, out float sine, out float cosine);
                float lateral = vertex.x;
                vertex.x = centerline + lateral * cosine;
                vertex.y = axis - lateral * sine;
                vertices[vertexIndex] = vertex;

                if (bend.RestNormals != null)
                {
                    Vector3 normal = bend.RestNormals[vertexIndex];
                    float normalX = normal.x;
                    normal.x = normalX * cosine + normal.y * sine;
                    normal.y = -normalX * sine + normal.y * cosine;
                    normals[vertexIndex] = normal;
                }
            }
            bend.Mesh.vertices = bend.WorkingVertices;
            if (bend.WorkingNormals != null)
                bend.Mesh.normals = bend.WorkingNormals;
            // The vertices setter already updates the mesh bounds.
        }
    }

    private static void UpdateScatterSwim(Preview preview)
    {
        if (Time.time >= preview.ScatterEndTime)
        {
            preview.Scattering = false;
            preview.SwimmingAway = false;
            preview.NextSwimDecision = 0f;
            return;
        }

        Vector3 current = preview.Root.position;
        Vector3 toTarget = preview.SwimTarget - current;
        toTarget.y = 0f;
        if (preview.NextSwimDecision <= 0f ||
            Time.time >= preview.NextSwimDecision || toTarget.sqrMagnitude < 0.035f)
        {
            ChooseScatterTarget(preview);
            toTarget = preview.SwimTarget - current;
            toTarget.y = 0f;
        }

        float speed = preview.SwimmingAway
            ? Mathf.Clamp(_escapeSpeed.Value, 0.5f, 4f)
            : Mathf.Clamp(_scatterSpeed.Value, 0.65f, 3.0f);
        Vector3 desired = toTarget.sqrMagnitude > 0.0001f
            ? toTarget.normalized * speed
            : Vector3.zero;
        preview.Velocity = Vector3.MoveTowards(
            preview.Velocity,
            desired,
            speed * 2.8f * Time.deltaTime
        );
        current += preview.Velocity * Time.deltaTime;
        current.y = Mathf.Lerp(
            current.y,
            preview.SwimTarget.y + _surfaceOffset.Value,
            Math.Min(1f, Time.deltaTime * 7f)
        );
        ApplySwimPose(preview, current);
    }

    private static void ChooseScatterTarget(Preview preview)
    {
        Vector2Int selectedGrid = preview.Grid;
        var centers = preview.Habitat.Centers;
        float bestThreatDistance = HorizontalSquared(
            centers[(selectedGrid.x, selectedGrid.y)], preview.ScatterThreat);
        foreach (var step in Directions)
        {
            Vector2Int candidate = new(preview.Grid.x + step.X, preview.Grid.y + step.Y);
            if (!centers.TryGetValue((candidate.x, candidate.y), out Vector3 candidateWorld))
                continue;
            float threatDistance = HorizontalSquared(candidateWorld, preview.ScatterThreat);
            threatDistance += (float)PlacementRandom.NextDouble() * 0.18f;
            if (threatDistance > bestThreatDistance)
            {
                bestThreatDistance = threatDistance;
                selectedGrid = candidate;
            }
        }

        if (!TryResolveWaterPoint(preview.Habitat, selectedGrid, out Vector3 waterPoint))
        {
            selectedGrid = preview.Grid;
            waterPoint = preview.WaterPoint;
        }
        Vector3 center = preview.Habitat.Centers[(selectedGrid.x, selectedGrid.y)];
        Vector3 away = center - preview.ScatterThreat;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
        {
            float angle = (float)(PlacementRandom.NextDouble() * Math.PI * 2.0);
            away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
        away.Normalize();
        float offset = Mathf.Clamp(_roamRadius.Value, 0.12f, 0.42f) * 0.85f;
        preview.Grid = selectedGrid;
        preview.WaterPoint = waterPoint;
        preview.SwimTarget = new Vector3(
            center.x + away.x * offset,
            waterPoint.y,
            center.z + away.z * offset
        );
        preview.NextSwimDecision = Time.time + 0.45f +
            0.30f * (float)PlacementRandom.NextDouble();
    }

    private static float HorizontalSquared(Vector3 left, Vector3 right)
    {
        float x = left.x - right.x;
        float z = left.z - right.z;
        return x * x + z * z;
    }

    private static void UpdateRoamingSwim(Preview preview, float localRadius, float maximumSpeed, float elapsed, float now)
    {
        Vector3 current = preview.Root.position;
        if (preview.NextSwimDecision <= 0f)
        {
            preview.SwimTarget = current;
            preview.NextSwimDecision = now;
            preview.CruiseFactor = 0.65f;
        }

        Vector3 toTarget = preview.SwimTarget - current;
        toTarget.y = 0f;
        if (now >= preview.NextSwimDecision || toTarget.sqrMagnitude < 0.025f)
        {
            ChooseNextSwimTarget(preview, localRadius);
            toTarget = preview.SwimTarget - current;
            toTarget.y = 0f;
        }

        float acceleration = Mathf.Clamp(_swimAcceleration.Value, 0.15f, 2.5f);
        float turnRadians = Mathf.Clamp(_swimTurnRate.Value, 30f, 240f) *
            Mathf.Deg2Rad * elapsed;
        float desiredSpeed = Mathf.Clamp(maximumSpeed, 0.05f, 1.5f) *
            Mathf.Clamp(preview.CruiseFactor, 0.20f, 1.15f);
        Vector3 desiredVelocity = toTarget.sqrMagnitude > 0.0001f
            ? toTarget.normalized * desiredSpeed
            : Vector3.zero;

        if (preview.Velocity.sqrMagnitude < 0.0001f)
            preview.Velocity = desiredVelocity * 0.35f;
        else if (desiredVelocity.sqrMagnitude > 0.0001f)
        {
            Vector3 turned = Vector3.RotateTowards(
                preview.Velocity.normalized,
                desiredVelocity.normalized,
                turnRadians,
                0f
            );
            float nextSpeed = Mathf.MoveTowards(
                preview.Velocity.magnitude,
                desiredSpeed,
                acceleration * elapsed
            );
            preview.Velocity = turned * nextSpeed;
        }
        else
            preview.Velocity = Vector3.MoveTowards(
                preview.Velocity,
                Vector3.zero,
                acceleration * 0.45f * elapsed
            );

        current += preview.Velocity * elapsed;
        current.y = Mathf.Lerp(
            current.y,
            preview.SwimTarget.y + _surfaceOffset.Value,
            Math.Min(1f, elapsed * 4f)
        );
        ApplySwimPose(preview, current);
    }

    private static void ApplySwimPose(Preview preview, Vector3 position)
    {
        float x = preview.Velocity.x, z = preview.Velocity.z;
        if (x * x + z * z <= 0.0025f)
        {
            preview.Root.position = position;
            return;
        }
        float yaw = MathF.Atan2(x, z);
        preview.Heading = yaw * 57.29578f;
        var (sine, cosine) = MathF.SinCos(yaw * 0.5f);
        preview.Root.SetPositionAndRotation(position, new Quaternion(0f, sine, 0f, cosine));
    }

    private static void ChooseNextSwimTarget(Preview preview, float localRadius)
    {
        // Most decisions remain in the current fishing cell. Occasionally move
        // into a connected neighbor so the school travels without crossing banks.
        Vector2Int selectedGrid = preview.Grid;
        if (PlacementRandom.NextDouble() < 0.42 && preview.Habitat != null)
        {
            // Reservoir sampling chooses uniformly among valid neighbors.
            int count = 0;
            foreach (var step in Directions)
            {
                var key = (preview.Grid.x + step.X, preview.Grid.y + step.Y);
                if (preview.Habitat.Centers.ContainsKey(key) && PlacementRandom.Next(++count) == 0)
                    selectedGrid = new Vector2Int(key.Item1, key.Item2);
            }
        }

        if (!TryResolveWaterPoint(preview.Habitat, selectedGrid, out Vector3 waterPoint))
        {
            selectedGrid = preview.Grid;
            waterPoint = preview.WaterPoint;
        }
        Vector3 center = preview.Habitat.Centers[(selectedGrid.x, selectedGrid.y)];
        float angle = (float)(PlacementRandom.NextDouble() * Math.PI * 2.0);
        float distance = localRadius * (0.25f + 0.70f * (float)PlacementRandom.NextDouble());
        preview.Grid = selectedGrid;
        preview.WaterPoint = waterPoint;
        preview.SwimTarget = new Vector3(
            center.x + Mathf.Cos(angle) * distance,
            waterPoint.y,
            center.z + Mathf.Sin(angle) * distance
        );
        preview.CruiseFactor = 0.45f + 0.55f * (float)PlacementRandom.NextDouble();
        preview.NextSwimDecision = Time.time +
            1.2f + 2.8f * (float)PlacementRandom.NextDouble();
    }

    private static void MoveToBite(Preview fish, float contact, bool firstStrike = false)
    {
        if (fish.Root == null)
            return;
        Vector3 point = fish.PursuitTarget + new Vector3(0f, _surfaceOffset.Value, 0f);
        if (firstStrike)
        {
            // Even a cast landing directly on a fish gets a visible back-off.
            float angle = fish.Heading * Mathf.Deg2Rad;
            fish.NibbleRetreatPoint = point - new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle))
                * Mathf.Clamp(_nibbleRetreatDistance.Value, 0.10f, 0.55f);
        }
        fish.Root.position = Vector3.Lerp(fish.NibbleRetreatPoint, point, contact);
    }

    private static void SelectReservation(uint groupId, Vector3 bobber)
    {
        _reservedPreview = null;
        _reservedMaster = null;
        _reservationInjected = false;
        _catchConfirmed = false;
        float limit = Mathf.Clamp(_selectionRadius.Value, 0.5f, 4.5f);
        float bestSquared = limit * limit;
        for (int index = 0; index < Previews.Count; index++)
        {
            Preview preview = Previews[index];
            if (preview.GroupId != groupId || preview.Master == null || preview.SwimmingAway ||
                preview.Scattering ||
                preview.Object == null || !preview.Object.activeInHierarchy)
                continue;
            Vector3 position = preview.Root.position;
            float dx = position.x - bobber.x;
            float dz = position.z - bobber.z;
            float squared = dx * dx + dz * dz;
            if (squared <= bestSquared)
            {
                bestSquared = squared;
                _reservedPreview = preview;
                _reservedMaster = preview.Master;
            }
        }

        if (_reservedPreview != null)
        {
            _reservedPreview.Pursuing = true;
            _reservedPreview.PursuitTarget = bobber;
            ScatterNearbyFish(_reservedPreview, bobber);
            if (_verboseTrace.Value)
                _log.LogInfo(
                    $"TARGET acquired group={groupId} item={_reservedMaster.ItemId} " +
                    $"distance={Mathf.Sqrt(bestSquared):0.00}; nearest eligible fish is pursuing."
                );
        }
        else if (_verboseTrace.Value)
            _log.LogInfo(
                _strictFiniteMode.Value
                    ? $"TARGET none within {limit:0.00}m for group={groupId}; " +
                      "strict bobber waits with no bite (cancel/reel-in remains native)."
                    : $"TARGET none within {limit:0.00}m for group={groupId}; vanilla catch remains."
            );
    }

    private static void ScatterNearbyFish(Preview focal, Vector3 threat)
    {
        if (focal?.Habitat == null)
            return;
        float radius = Mathf.Clamp(_scatterRadius.Value, 0f, 6f);
        if (radius < 0.1f)
            return;
        float radiusSquared = radius * radius;
        int scattered = 0;
        Vector3 focalPosition = focal.Object != null
            ? focal.Root.position
            : focal.WaterPoint;
        for (int index = 0; index < Previews.Count; index++)
        {
            Preview preview = Previews[index];
            if (preview == focal || preview.Habitat != focal.Habitat ||
                preview.Object == null || preview.Pursuing || preview.SwimmingAway)
                continue;
            if (HorizontalSquared(preview.Root.position, focalPosition) > radiusSquared)
                continue;
            preview.Scattering = true;
            preview.ScatterThreat = threat;
            preview.ScatterEndTime = Time.time +
                Mathf.Clamp(_scatterSeconds.Value, 0.5f, 5f) *
                (0.82f + 0.35f * (float)PlacementRandom.NextDouble());
            preview.NextSwimDecision = 0f;
            ChooseScatterTarget(preview);
            scattered++;
        }
        if (scattered > 0 && _verboseTrace.Value)
            _log.LogInfo(
                $"SCHOOL startled {scattered} nearby fish; they remain in the finite pool."
            );
    }

    private static void UpdateRunningDisturbance(float now)
    {
        if (!_runScatterEnabled.Value || !_populationInitialized || Previews.Count == 0)
            return;
        if (_hasPlayerMotionSample && now - _lastPlayerMotionTime < 0.10f)
            return;
        if (!TryGetPlayerPosition(out Vector3 playerPosition))
        {
            _hasPlayerMotionSample = false;
            return;
        }

        if (!_hasPlayerMotionSample)
        {
            _lastPlayerMotionPosition = playerPosition;
            _lastPlayerMotionTime = now;
            _hasPlayerMotionSample = true;
            return;
        }

        float elapsed = now - _lastPlayerMotionTime;
        if (elapsed < 0.10f)
            return;
        float distanceSquared = HorizontalSquared(playerPosition, _lastPlayerMotionPosition);
        _lastPlayerMotionPosition = playerPosition;
        _lastPlayerMotionTime = now;

        // Field transitions and scripted warps are not footsteps.
        if (distanceSquared > 64f || elapsed > 0.75f)
            return;
        float speed = Mathf.Sqrt(distanceSquared) / Math.Max(0.001f, elapsed);
        if (speed < Mathf.Clamp(_runScatterMinimumSpeed.Value, 0.5f, 8f) ||
            now < _nextRunScatterTime)
            return;

        bool isRunning;
        try
        {
            isRunning = GameController.Instance?.GetPlayer()?.IsRun() ?? false;
        }
        catch
        {
            isRunning = false;
        }
        if (!isRunning)
            return;

        float radius = Mathf.Clamp(_runScatterRadius.Value, 1f, 8f);
        float radiusSquared = radius * radius;
        int scattered = 0;
        for (int index = 0; index < Previews.Count; index++)
        {
            Preview preview = Previews[index];
            if (preview.Object == null || preview.Pursuing || preview.SwimmingAway ||
                HorizontalSquared(preview.Root.position, playerPosition) > radiusSquared)
                continue;
            preview.Scattering = true;
            preview.ScatterThreat = playerPosition;
            preview.ScatterEndTime = now +
                Mathf.Clamp(_scatterSeconds.Value, 0.5f, 5f) *
                (0.82f + 0.35f * (float)PlacementRandom.NextDouble());
            preview.NextSwimDecision = 0f;
            ChooseScatterTarget(preview);
            scattered++;
        }

        if (scattered <= 0)
            return;
        _nextRunScatterTime = now + Mathf.Clamp(_runScatterCooldown.Value, 0.3f, 3f);
        if (_verboseTrace.Value)
            _log.LogInfo(
                $"SCHOOL running footsteps startled {scattered} fish within {radius:0.0}m."
            );
    }

    private static void ScatterFromWaterLanding(Vector3 waterPosition)
    {
        if (!_enabled.Value || !_splashScatterEnabled.Value || !_populationInitialized)
            return;

        float radius = Mathf.Clamp(_splashScatterRadius.Value, 0f, 10f);
        if (radius <= 0f)
            return;
        int scattered = 0;
        for (int index = 0; index < Previews.Count; index++)
        {
            Preview preview = Previews[index];
            if (preview.Object == null || !preview.Object.activeInHierarchy ||
                preview.Pursuing || preview.SwimmingAway ||
                Math.Abs(preview.WaterPoint.y - waterPosition.y) > 1f ||
                HorizontalSquared(preview.Root.position, waterPosition) > radius * radius)
                continue;

            preview.Scattering = true;
            preview.ScatterThreat = waterPosition;
            preview.ScatterEndTime = Time.time +
                Mathf.Clamp(_scatterSeconds.Value, 0.5f, 5f) *
                (1.2f + 0.3f * (float)PlacementRandom.NextDouble());
            preview.NextSwimDecision = 0f;
            ChooseScatterTarget(preview);
            scattered++;
        }
        if (scattered > 0 && _verboseTrace.Value)
            _log.LogInfo(
                $"SCHOOL water landing startled {scattered} fish within {radius:0.0}m."
            );
    }

    private static bool ReservationIsValid(
        uint groupId,
        int toolLevel,
        BokuMonoDateTime dateTime,
        BokuMonoWeather weather,
        int windLevel,
        uint baitId)
    {
        FishingMasterData master = _reservedMaster;
        if (master == null || _reservedPreview == null || _reservedPreview.GroupId != groupId)
            return false;
        // Eligibility was fixed when this finite actor spawned. Hourly condition
        // changes must not silently turn an already-visible fish into a different
        // invisible lottery result.
        return true;
    }

    private static void ReleasePreviewVisual(Preview preview)
    {
        preview.VisualId++;
        preview.Root = null;
        if (preview.NativeObject != null)
        {
            try
            {
                ResourceManager.Instance?.ReleasePrefab(preview.NativeObject);
            }
            catch
            {
                UnityEngine.Object.Destroy(preview.NativeObject);
            }
            preview.NativeObject = null;
        }

        for (int index = 0; index < preview.OwnedMaterials.Count; index++)
        {
            if (preview.OwnedMaterials[index] != null)
                UnityEngine.Object.Destroy(preview.OwnedMaterials[index]);
        }
        preview.OwnedMaterials.Clear();

        for (int index = 0; index < preview.OwnedNativeMeshes.Count; index++)
        {
            if (preview.OwnedNativeMeshes[index] != null)
                UnityEngine.Object.Destroy(preview.OwnedNativeMeshes[index]);
        }
        preview.OwnedNativeMeshes.Clear();
        preview.BendMeshes.Clear();

        if (preview.OwnedMesh != null)
        {
            UnityEngine.Object.Destroy(preview.OwnedMesh);
            preview.OwnedMesh = null;
        }

        if (preview.Object != null)
        {
            UnityEngine.Object.Destroy(preview.Object);
            preview.Object = null;
        }
    }

    private static void ClearPopulation()
    {
        _generation++;
        _fieldId = 0;
        _conditionSignature = string.Empty;
        _dryField = _dryCandidate = false;
        _fishingActive = false;
        Nearby.Clear();
        PendingVisuals.Clear();
        for (int index = 0; index < Previews.Count; index++)
            ReleasePreviewVisual(Previews[index]);
        Previews.Clear();
        Habitats.Clear();
        _reservedPreview = null;
        _reservedMaster = null;
        _reservationInjected = false;
        _catchConfirmed = false;
        _populationInitialized = false;
        _hasPlayerMotionSample = false;
        _nextRunScatterTime = 0f;
    }

    private static bool TryGetPlayerPosition(out Vector3 position)
    {
        position = default;
        try
        {
            GameController game = GameController.Instance;
            Transform transform = game?.GetPlayerTransform();
            if (transform == null)
                transform = game?.GetPlayerModelTransform();
            if (transform == null)
                return false;
            position = transform.position;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void SchedulePoolRecovery(Habitat habitat)
    {
        if (habitat == null)
            return;
        habitat.NextRespawnTime = SchoolPolicy.Schedule(habitat.NextRespawnTime, Time.time, _respawnSeconds.Value);
    }

    private static void StartEscape(Preview preview)
    {
        preview.Pursuing = false;
        preview.Bites = null;
        if (preview.Object == null || preview.Root == null)
            return;

        preview.Object.SetActive(true);
        // Pursuit may have crossed several cells. Resume the same school's
        // normal connected-water navigation from the fish's current position.
        Vector3 current = preview.Root.position;
        Vector2Int grid = preview.Grid;
        float best = float.MaxValue;
        foreach (var cell in preview.Habitat.Centers)
        {
            float distance = HorizontalSquared(cell.Value, current);
            if (distance >= best)
                continue;
            grid = new Vector2Int(cell.Key.X, cell.Key.Y);
            best = distance;
        }
        if (TryResolveWaterPoint(preview.Habitat, grid, out Vector3 water))
        {
            preview.Grid = grid;
            preview.WaterPoint = water;
        }
        preview.Velocity = Vector3.zero;
        preview.SwimmingAway = preview.Scattering = true;
        preview.ScatterThreat = preview.PursuitTarget;
        preview.ScatterEndTime = Time.time + Mathf.Clamp(_escapeSeconds.Value, 0.6f, 3.0f);
        ChooseScatterTarget(preview);
        if (_verboseTrace.Value)
            _log.LogInfo($"TARGET missed item={preview.Master.ItemId}, returning to school.");
    }

    private static void CompleteFishing()
    {
        if (!_fishingActive)
            return;
        _fishingActive = false;

        if (_reservedPreview != null)
        {
            bool nativeWin = false;
            try
            {
                nativeWin = FishManager.Instance?.isMiniGameFishingWin ?? false;
            }
            catch
            {
            }
            if (_catchConfirmed || (nativeWin && _reservedPreview.Bites?.Hooked == true))
            {
                Habitat consumedHabitat = _reservedPreview.Habitat;
                Previews.Remove(_reservedPreview);
                ReleasePreviewVisual(_reservedPreview);
                SchedulePoolRecovery(consumedHabitat);
                ReportState(
                    $"finite population now {Previews.Count}; confirmed catch " +
                    $"(callback={_catchConfirmed}, nativeWin={nativeWin}) begins staggered respawn timer"
                );
            }
            else
                StartEscape(_reservedPreview);
        }
        _reservedPreview = null;
        _reservedMaster = null;
        _reservationInjected = false;
        _catchConfirmed = false;
        _nextRefreshTime = Time.time + 1.25f;
    }

    private static class Patches
    {
        [HarmonyPatch(typeof(PlayerCharacter), "DiveIntoWater")]
        [HarmonyPrefix]
        private static void PlayerDiveIntoWaterPrefix(RaycastHit waterHit) =>
            ScatterFromWaterLanding(waterHit.point);

        [HarmonyPatch(typeof(FieldManager), "Update")]
        [HarmonyPostfix]
        private static void FieldManagerUpdatePostfix() => TickPopulation();

        [HarmonyPatch(typeof(GameController), "Update")]
        [HarmonyPostfix]
        private static void GameControllerUpdatePostfix() => TickPopulation();

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FishingStart))]
        [HarmonyPrefix]
        private static void FishingStartPrefix(uint groupId, Vector3 buoyPosition)
        {
            using var cast = new Timer(Stage.Cast);
            CatchFlight.ScaledShadow = IntPtr.Zero;
            if (!_enabled.Value || _buildingPopulation || !CheckConditions(Time.time, true))
                return;
            if (!_populationInitialized)
                InitializePoolTopology();
            if (!_populationInitialized)
                return;
            // Keep a player's visible target stable. A cast immediately after
            // entering the field can precede the first scheduled visual.
            if (CountLoadedVisuals() == 0)
            {
                RefreshNearbyPools();
                while (PendingVisuals.Count > 0)
                    CreateProceduralPreview(PendingVisuals.Dequeue());
            }
            _fishingActive = true;
            SelectReservation(groupId, buoyPosition);
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.ExecuteLottery))]
        [HarmonyPrefix]
        private static bool ExecuteLotteryPrefix(
            uint groupId,
            int toolLevel,
            BokuMonoDateTime dateTime,
            BokuMonoWeather weather,
            int windLevel,
            uint baitId,
            ref FishingMasterData __result)
        {
            if (!_fishingActive || !ReservationIsValid(
                    groupId, toolLevel, dateTime, weather, windLevel, baitId))
                return true;

            __result = _reservedMaster;
            if (!_reservationInjected)
            {
                _reservationInjected = true;
                if (_verboseTrace.Value)
                    _log.LogInfo(
                        $"TARGET reserved group={groupId} item={__result.ItemId}; " +
                        "native lottery row is valid while the fish approaches."
                    );
            }
            return false;
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.DecideFish))]
        [HarmonyPrefix]
        private static bool DecideFishPrefix()
        {
            if (!_fishingActive)
                return true;
            Preview fish = _reservedPreview;
            if (fish == null)
                return !_strictFiniteMode.Value;
            if (fish.Bites?.Waiting != true)
                return false;

            fish.Bites.Commit();
            MoveToBite(fish, 1f);
            ScatterNearbyFish(fish, fish.PursuitTarget);
            if (_verboseTrace.Value)
                _log.LogInfo($"TARGET reel cue item={fish.Master.ItemId} splash={fish.Bites.Taps + 1}");
            return true;
        }

        [HarmonyPatch(typeof(PlayerActionFishingRod), nameof(PlayerActionFishingRod.UpdateAction))]
        [HarmonyPrefix]
        private static void PlayerUpdateActionPrefix(PlayerActionFishingRod __instance)
        {
            if (!_fishingActive)
                return;

            // Block idle rolls before alignment and after commitment. Rejecting
            // DecideFish alone would leave the game's hit animation running.
            BiteSequence bites = _reservedPreview?.Bites;
            if (bites == null || !bites.Waiting)
            {
                if (bites?.Hooked != true && (_reservedPreview != null || _strictFiniteMode.Value))
                    __instance.fishingHitTimer = -Time.deltaTime;
                return;
            }
            __instance.fishingStrikeCount = bites.StrikeCount;
        }

        [HarmonyPatch(typeof(PlayerActionFishingRod), nameof(PlayerActionFishingRod.UpdateAction))]
        [HarmonyPostfix]
        private static void PlayerUpdateActionPostfix(PlayerActionFishingRod __instance)
        {
            Preview fish = _reservedPreview;
            BiteSequence bites = fish?.Bites;
            if (!_fishingActive || bites == null)
                return;
            if (bites.Waiting)
            {
                // The rod increments 0 -> 1 only when it actually triggers
                // FishingStrike. Its new interval already belongs to the next bite.
                bool strike = __instance.fishingStrikeCount == 1;
                if (strike)
                {
                    bites.ObserveStrike();
                    if (_verboseTrace.Value)
                        _log.LogInfo($"TARGET strike {bites.Taps}/{bites.Total} item={fish.Master.ItemId}");
                }
                MoveToBite(fish, bites.Contact(__instance.fishingHitTimer,
                    __instance.fishingHitTime, Time.time, _nibbleCycleSeconds.Value), strike && bites.Taps == 1);
            }
            else if (bites.InReelWindow && bites.Missed(__instance.fishingInHitTimer, Time.deltaTime))
            {
                // Release once, before the native cancel callbacks can fire.
                // Keep the empty-cast gate in place until the rod ends the cast.
                _reservedPreview = null;
                _reservedMaster = null;
                StartEscape(fish);
                __instance.CancelFishing(false);
            }
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.SetBuoyEffect))]
        [HarmonyPrefix]
        private static void SetBuoyEffectPrefix(string animationName)
        {
            if (animationName == "FishingRod_Strike")
                _reservedPreview?.Bites?.Splash(Time.time);
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FishBattleStart))]
        [HarmonyPrefix]
        private static void FishBattleStartPrefix()
        {
            // This runs every frame of the hit window. Hide the preview as the
            // native fishing shadow takes over, once per cast.
            Preview fish = _reservedPreview;
            if (fish?.Bites?.OpenWindow() == true && fish.Object != null)
                fish.Object.SetActive(false);
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.StartBattle))]
        [HarmonyPrefix]
        private static void StartBattlePrefix() => _reservedPreview?.Bites?.StartBattle();

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.ForceFishingEnd))]
        [HarmonyPostfix]
        private static void ForceFishingEndPostfix() => CompleteFishing();

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.OnCancelFishing))]
        [HarmonyPostfix]
        private static void OnCancelFishingPostfix() => CompleteFishing();

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FinishFishing))]
        [HarmonyPrefix]
        private static void FinishFishingPrefix()
        {
            if (_fishingActive && _reservedPreview != null)
                _catchConfirmed = true;
        }

        [HarmonyPatch(typeof(FishManager), nameof(FishManager.FinishFishing))]
        [HarmonyPostfix]
        private static void FinishFishingPostfix() => CompleteFishing();

        [HarmonyPatch(typeof(PlayerActionFishingRod), "HandleFishResult")]
        [HarmonyPrefix]
        private static void HandleFishResultPrefix(FishData data)
        {
            if (_fishingActive && _reservedPreview != null && data != null)
            {
                _catchConfirmed = true;
                if (_verboseTrace.Value)
                    _log.LogInfo(
                        $"TARGET catch confirmed by rod result item={_reservedMaster.ItemId}."
                    );
            }
        }

        [HarmonyPatch(typeof(PlayerActionFishingRod), "EndAction")]
        [HarmonyPostfix]
        private static void PlayerEndActionPostfix() => CompleteFishing();

    }
}
