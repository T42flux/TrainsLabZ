using System.Diagnostics;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix13: first-use work moved off the player's first tap.
/// <list type="bullet">
/// <item>Terrain picker: started on a worker when a Driver scene is shown (<see cref="TerrainPicker97f13"/>).</item>
/// <item>Cab prewarm: the selected train's interior textures are decoded on worker threads, uploaded a few per frame
/// inside a 4 ms budget, then the interior is built, so entering the cab or tapping inside it does no decoding. The
/// interior is the same object the first cab view would have built (Scene.CabFor caches it per interior KUID).</item>
/// </list>
/// The world stays visible throughout (user, 24 Nov 2026: "i should be able to see the train ... instead of a loading
/// screen"). TRAINZLAB_CAB_PREWARM97F13=0 disables the cab prewarm.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly bool CabPrewarm97f13 = Environment.GetEnvironmentVariable("TRAINZLAB_CAB_PREWARM97F13") != "0";
    private const double CabUploadBudgetMs97f13 = 4.0;
    private TerrainPicker97f13? _terrainPicker97f13;
    private TrainzLab.Assets.TerrainData? _terrainPicker97f13Source;
    private int _driverFrames97f13;
    private Scene? _prewarmScene97f13;
    private string? _cabPrewarmKuid97f13;
    private readonly List<(Texture Texture, Task<byte[]> Pixels)> _cabPrewarmWork97f13 = new();
    private readonly HashSet<string> _cabPrewarmDone97f13 = new(StringComparer.Ordinal);
    internal int CabPrewarmsBuilt97f13 { get; private set; }
    internal string? CabPrewarmLast97f13 { get; private set; }

    /// <summary>The terrain picker for this terrain, started on a worker the first time it is asked for.</summary>
    private TerrainPicker97f13 TerrainPicker97f13For(TrainzLab.Assets.TerrainData terrain)
    {
        if (_terrainPicker97f13 is null || !ReferenceEquals(terrain, _terrainPicker97f13Source))
        {
            _terrainPicker97f13Source = terrain;
            _terrainPicker97f13 = TerrainPicker97f13.Start(terrain);
        }
        return _terrainPicker97f13;
    }

    private void ResetPrewarm97f13()
    {
        _terrainPicker97f13 = null; _terrainPicker97f13Source = null;
        _cabPrewarmWork97f13.Clear(); _cabPrewarmKuid97f13 = null; _cabPrewarmDone97f13.Clear();
        ClearFleetPrewarm98();
        _prewarmScene97f13 = null;
        _driverFrames97f13 = 0;
    }

    private void BindPrewarmScene98(Scene scene)
    {
        if (ReferenceEquals(scene, _prewarmScene97f13)) return;
        ResetPrewarm97f13();
        _prewarmScene97f13 = scene;
    }

    /// <summary>Once per update, after the shell tick and cold reclamation.</summary>
    private void Prewarm97f13()
    {
        if (_shellLoad is not null || _scene is null || _shellState is not (ShellStateKind.Driver or ShellStateKind.Paused))
        { _driverFrames97f13 = 0; return; }
        BindPrewarmScene98(_scene);
        _driverFrames97f13++;
        if (TerrainPicker97f13.Enabled) TerrainPicker97f13For(_scene.Assets.Terrain);
        if (_seedRosworthPending922) { StartFleetPrewarm97f13(); PumpTextures97f13(_fleetPrewarm97f13, CabUploadBudgetMs97f13); }
        // Let the first view's streaming settle before decoding cab art next to it.
        if (CabPrewarm97f13 && _driverFrames97f13 > 45 && !_seedRosworthPending922) PrewarmCab97f13();
    }

    // ---- Rosworth Free Drive fleet: its three locomotives' textures are decoded on workers before the seed places them.
    private static readonly bool FleetPrewarm97f13 = Environment.GetEnvironmentVariable("TRAINZLAB_FLEET_PREWARM97F13") != "0";
    private const double FleetHoldSeconds97f13 = 1.5;
    private readonly List<(Texture Texture, Task<byte[]> Pixels)> _fleetPrewarm97f13 = new();
    private long _fleetPrewarmStart97f13;
    private bool _fleetPrewarmQueued98;
    internal int FleetTexturesPrewarmed97f13 { get; private set; }
    internal int FleetTexturesLeft97f13 { get; private set; } = -1;
    internal double FleetHoldMilliseconds97f13 { get; private set; }

    private void ClearFleetPrewarm98()
    {
        _fleetPrewarm97f13.Clear();
        _fleetPrewarmQueued98 = false;
        _fleetPrewarmStart97f13 = 0;
        FleetTexturesPrewarmed97f13 = 0;
        FleetTexturesLeft97f13 = -1;
        FleetHoldMilliseconds97f13 = 0;
    }

    private void PrewarmLoadingRosworthFleet98(ShellLoad load, Scene scene, bool allowUpload = true)
    {
        if (!OperatingSystem.IsWindows() || !FleetPrewarm97f13 ||
            load.Session?.Id != RosworthFreeDrive922.SessionId || _browserPendingRestore is not null ||
            RosworthPlacementAssets97f11.TryGet(scene.Assets) is not { } placement)
            return;

        BindPrewarmScene98(scene);
        QueueFleetPrewarm98(scene, placement.Models);
        if (allowUpload) PumpTextures97f13(_fleetPrewarm97f13, CabUploadBudgetMs97f13);
    }

    private void StartFleetPrewarm97f13()
    {
        if (!FleetPrewarm97f13 || _fleetPrewarmStart97f13 != 0 || _scene is not { } scene) return;
        BindPrewarmScene98(scene);
        _fleetPrewarmStart97f13 = Stopwatch.GetTimestamp();
        if (_fleetPrewarmQueued98) return;
        try { EnsureQuickDriveSavedConsists(); }
        catch (Exception error) when (error is IOException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException)
        { return; } // the seed reports the same refusal itself
        if (_quickDriveVehicleTemplates is { } templates) QueueFleetPrewarm98(scene, templates);
    }

    private void QueueFleetPrewarm98(Scene scene, IReadOnlyDictionary<string,QuickDriveVehicleTemplate> templates)
    {
        if (_fleetPrewarmQueued98) return;
        _fleetPrewarmQueued98 = true;
        var seen = new HashSet<Texture>(ReferenceEqualityComparer.Instance);
        foreach (var entry in RosworthFreeDrive922.Fleet)
        {
            if (!templates.TryGetValue(entry.Model, out var template)) continue;
            foreach (var part in template.Parts)
            {
                if ((uint)part.MeshId >= (uint)scene.Assets.Meshes.Count) continue;
                int material = scene.Assets.Meshes[part.MeshId].MaterialId;
                if ((uint)material >= (uint)scene.Materials.Count) continue;
                var texture = scene.Materials[material].Texture;
                if (texture is null || !texture.UploadPending97f11 || !seen.Add(texture)) continue;
                try { _fleetPrewarm97f13.Add((texture, texture.PreparePixels97f11())); }
                catch (InvalidOperationException) { }
            }
        }
        FleetTexturesPrewarmed97f13 = _fleetPrewarm97f13.Count;
    }

    /// <summary>Uploads decoded textures inside <paramref name="budgetMs"/>; true when none is left.</summary>
    private static bool PumpTextures97f13(List<(Texture Texture, Task<byte[]> Pixels)> work, double budgetMs)
    {
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < work.Count; i++)
        {
            var (texture, pixels) = work[i];
            if (!pixels.IsCompleted) continue;
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= budgetMs) return false;
            if (pixels.IsCompletedSuccessfully && texture.UploadPending97f11) texture.EnsureGpuUpload97f11(pixels.Result);
            work.RemoveAt(i--);
        }
        return work.Count == 0;
    }

    /// <summary>Called by the seed once DriverSetup has ended: true holds the seed (the world keeps running and drawing)
    /// until the fleet textures are resident, at most <see cref="FleetHoldSeconds97f13"/>.</summary>
    private bool FleetPrewarmHolds97f13()
    {
        if (!FleetPrewarm97f13) return false;
        if (_fleetPrewarmStart97f13 == 0) { StartFleetPrewarm97f13(); return _fleetPrewarm97f13.Count > 0; }
        bool done = PumpTextures97f13(_fleetPrewarm97f13, CabUploadBudgetMs97f13);
        double held = Stopwatch.GetElapsedTime(_fleetPrewarmStart97f13).TotalMilliseconds;
        if (done || held >= FleetHoldSeconds97f13 * 1000)
        {
            FleetHoldMilliseconds97f13 = held;
            FleetTexturesLeft97f13 = _fleetPrewarm97f13.Count;
            _fleetPrewarm97f13.Clear(); // anything still decoding is uploaded by the placement itself, as before
            return false;
        }
        return true;
    }

    private void PrewarmCab97f13()
    {
        var scene = _scene!;
        if (_cabPrewarmKuid97f13 is null)
        {
            if (scene.Cabs is not { } cabs) return;
            Train? train = ActiveShellTrain();
            TrainVehicle? lead = SelectedNativeRouteCameraVehicle() ?? train?.Vehicles.FirstOrDefault(v => v.SourceKey == train.Driver?.VehicleKey)
                ?? (train is { Vehicles.Count: > 0 } ? train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0, train.Vehicles.Count - 1)] : null);
            if (lead is null) return;
            string? kuid = cabs.InteriorFor(lead.Name, lead.Spec.Traincar);
            if (kuid is null || _cabPrewarmDone97f13.Contains(kuid)) return;
            if (scene.CabBuilt97f13(kuid) || cabs.CatalogueFor(kuid) is not { } data) { _cabPrewarmDone97f13.Add(kuid); return; }
            _cabPrewarmKuid97f13 = kuid;
            var seen = new HashSet<Texture>(ReferenceEqualityComparer.Instance);
            foreach (var part in data.Parts)
            {
                if ((uint)part.MeshId >= (uint)scene.Assets.Meshes.Count) continue;
                int material = scene.Assets.Meshes[part.MeshId].MaterialId;
                if ((uint)material >= (uint)scene.Materials.Count) continue;
                var texture = scene.Materials[material].Texture;
                if (texture is null || !texture.UploadPending97f11 || !seen.Add(texture)) continue;
                try { _cabPrewarmWork97f13.Add((texture, texture.PreparePixels97f11())); }
                catch (InvalidOperationException) { } // no admitted pixel source: the cab build uploads it as before
            }
            return;
        }
        // Upload decoded textures inside a small per-frame budget, then build the interior.
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < _cabPrewarmWork97f13.Count; i++)
        {
            var (texture, pixels) = _cabPrewarmWork97f13[i];
            if (!pixels.IsCompleted) continue;
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= CabUploadBudgetMs97f13) return;
            if (pixels.IsCompletedSuccessfully && texture.UploadPending97f11) texture.EnsureGpuUpload97f11(pixels.Result);
            _cabPrewarmWork97f13.RemoveAt(i--);
        }
        // Build on a frame of its own once every texture is resident.
        if (_cabPrewarmWork97f13.Count > 0 || Stopwatch.GetElapsedTime(start).TotalMilliseconds >= CabUploadBudgetMs97f13) return;
        string done = _cabPrewarmKuid97f13;
        _cabPrewarmKuid97f13 = null;
        _cabPrewarmDone97f13.Add(done);
        try { if (scene.PrewarmCab97f13(done) is not null) { CabPrewarmsBuilt97f13++; CabPrewarmLast97f13 = done; } }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        { DebugLog.Add(DebugSeverity.Warning, "cab-prewarm", done + ": " + error.Message); }
    }
}
