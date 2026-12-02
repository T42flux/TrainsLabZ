#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend22;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void StartRouteOnlyPlaytest98()
    {
        var source = _surveyorSceneSession90 ?? throw new InvalidOperationException("No map-only source is open in Surveyor.");
        if (_surveyorCurrentContent90?.ClassicSource98 is not { } classic || !classic.Matches(source))
            throw new InvalidDataException("Surveyor cannot identify the original map-only source.");
        string? envelope = SaveSurveyorCopy98();
        if (envelope is null) return;
        RouteOnlyPlaytestSave98 identity;
        if (_surveyorCurrentContent90.ClassicLocalSessionId98 is { } id)
            identity = ClassicLocalSession98.Read(_options.StateDir, classic, id).Save;
        else
        {
            var saved = NorthbayRouteEditorResume98.Read(_options.StateDir, map: classic.Map) ??
                throw new InvalidDataException("The map-only editor did not publish the requested save.");
            identity = new(Path.GetFileName(saved.Path), saved.ManifestSha256);
        }
        if (!StringComparer.Ordinal.Equals(identity.Folder, Path.GetFileName(envelope)))
            throw new InvalidDataException("The editor publication differs from the requested save.");
        var prepare = PrepareRouteOnlyLaunch98(source, identity);
        _surveyorDiscardAuthorized90 = true;
        BeginShellLoadWithReview98(source, null, null, null, prepare);
    }

    private Func<SceneAssets, SceneAssets> PrepareRouteOnlyLaunch98(ShellSession source, RouteOnlyPlaytestSave98 identity)
    {
        if (source.Kind != ClassicRouteEditorSource98.Kind)
            throw new InvalidDataException("An edited route checkpoint requires its matching map-only descriptor.");
        string envelope = NorthbayRouteEditorResume98.Resolve(_options.StateDir, identity);
        var original = ReadSurveyorContent90(source, true, out var originalBundle);
        if (original.ClassicSource98 is not { } classic || originalBundle is null)
            throw new InvalidDataException("The original map-only bundle is unavailable.");
        var (document, currentPath) = SurveyorAuthoringStore93.OpenEnvelope98(envelope, identity.ManifestSha256);
        if (!classic.Matches(document) || document.ClassicLocalSessionId98 != identity.LocalSessionId98)
            throw new InvalidDataException("The Driver save belongs to a different Classic editor document.");
        if (identity.LocalSessionId98 is { } id)
        {
            ClassicLocalSession98.RequireId(id);
            source.Name = document.SessionProperties.Name;
        }
        var current = SurveyorEditorContent.LoadBundle(currentPath, routeOnly98: true).Bundle.EncodeFiles();
        var baseline = originalBundle.EncodeFiles();
        var pins = new Dictionary<string, string>(original.Pins, StringComparer.OrdinalIgnoreCase);
        AddPlaytestSourcePins98(original.SceneAssetsRoot, source.RouteId, pins);
        var native = PrepareRouteOnlyPlaytest98(source.RouteId, original.SceneAssetsRoot, baseline, current, pins, document);
        return assets =>
        {
            RequireRouteOnlyBoardSource98(assets, native, baseline, current, document.SourceSha256);
            SceneAssets prepared;
            if (native.Remaining93 is { } remaining && remaining.Source.HasUnchangedRouteTrackBanks98 &&
                native.Snapshot.ChangedMembers.All(member => member is "route/mapfile.trc" or SurveyorNativeBookmarks98.File ||
                    native.Snapshot.LayerMetadata?.CurrentSha256.ContainsKey(member) == true))
            {
                remaining.Source.UseUnchangedRouteTrack98();
                var binding = NativeSourceSplineGeometry.RequireCurrentSourceBinding93(assets);
                string sound = Path.Combine(assets.AssetsDir, "sounds", "scenery", NativeRouteContent111.SceneryFile(assets.MapId));
                prepared = remaining.PrepareScene93(assets, assets, binding, sound);
            }
            else prepared = new NativeTopologySceneConsumer93(native).Prepare(assets);
            prepared.RoutePlaytest98 = identity;
            if (identity.LocalSessionId98 is not null) prepared.ClassicLocalAuthoring98 = document;
            return prepared;
        };
    }

    private bool TryBeginRouteOnlySavedResume98(BrowserSave save, SessionSnapshotDoc snapshot)
    {
        if (snapshot.RoutePlaytest98 is not { } identity) return false;
        try
        {
            if (snapshot.UserSession93 is not null || _shellMenu?.Routes.Any(route => route.Id == save.Map) != true ||
                TryClassicRouteEditor98(save.Map) is not { } classic)
                throw new InvalidDataException("The edited Driver save belongs to a different map or session source.");
            var source = classic.Create();
            var prepare = PrepareRouteOnlyLaunch98(source, identity);
            var origin = CaptureBrowserRestorePage98(save);
            _browserPendingRestore = save.Path;
            _browserSaved = false;
            _browserRouteSaves93 = false;
            BeginShellLoadWithReview98(source, null, origin, null, prepare);
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
        {
            _browserPendingRestore = null;
            _shellMessage = "Edited route save refused: " + error.Message;
        }
        return true;
    }

    // Route-owned catalogue inputs pin the effective Classic scene alongside the
    // original route editor descriptor, including after a scene-only rebuild.
    private static void AddPlaytestSourcePins98(string root, string map, IDictionary<string, string> pins)
    {
        string directory = Path.Combine(root, "maps", map);
        using var declaration = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, RouteCatalogues98.FileName)));
        var entry = declaration.RootElement;
        if (entry.GetProperty("schema").GetString() != RouteCatalogues98.Schema || entry.GetProperty("map").GetString() != map ||
            !entry.TryGetProperty("playtestSources", out var sources))
            throw new InvalidDataException("The Classic route has no declared map-only playtest source pins.");
        foreach (var member in sources.EnumerateObject())
        {
            if (!member.Name.StartsWith("maps/" + map + "/", StringComparison.Ordinal) &&
                member.Name != "catalog/source_bridge_specs.json")
                throw new InvalidDataException("A map-only playtest input is outside its route.");
            string path = SurveyorMember90(root, member.Name);
            string sha = member.Value.GetString() ?? "";
            if (sha.Length != 64 || sha.Any(value => !Uri.IsHexDigit(value)) ||
                pins.TryGetValue(path, out string? previous) && !StringComparer.OrdinalIgnoreCase.Equals(previous, sha))
                throw new InvalidDataException("A map-only playtest input changed its packaged source identity: " + member.Name);
            pins[path] = sha;
        }
    }

    private UserNativeTopologyInput93 PrepareRouteOnlyPlaytest98(string map, string assets,
        IReadOnlyDictionary<string, byte[]> baseline, IReadOnlyDictionary<string, byte[]> current,
        Dictionary<string, string> pins, SurveyorAuthoringDocument93 document)
    {
        var authority = document.TrainAuthoring93;
        var donorHashes = (authority?.Constructions ?? []).Where(row => row.Composition is not null)
            .SelectMany(row => row.Composition!.Members).Select(row => row.SourceSha256).ToHashSet(StringComparer.Ordinal);
        string state = UserSessionSourceCoordinator93.StateRoot(_options.StateDir);
        var donors = LocalClass47Stock98.Installed(assets, map, state, donorHashes);
        UserNativeEnvelopeAdmission93.VerifySharedTrainStockPins98(_options.AssetsDir, donors, pins);
        var remaining = new NativeRemainingSourceInput93(assets, map, baseline, current, pins, authority, donors,
            state, _options.AssetsDir, stockMoves: document.StockJunctionMoves98, routeOnly98: true,
            localSessionTrains98: document.ClassicLocalSessionId98 is not null);
        return new UserNativeTopologyInput93(assets, map, baseline, current, pins, remaining);
    }

    private static void RequireRouteOnlyBoardSource98(SceneAssets assets, UserNativeTopologyInput93 topology,
        IReadOnlyDictionary<string, byte[]> baseline, IReadOnlyDictionary<string, byte[]> current, string sourceSha)
    {
        var ground = new SurveyorNativeGround(baseline["route/mapfile.gnd"]);
        string context = assets.MapId + "@" + ClassicRouteEditorSource98.Context + "@" + sourceSha;
        byte[] companion = current[SurveyorBoardConstruction22.RelativeFile];
        var composition = SurveyorBoardConstruction22.Decode(companion, current);
        if (composition.CanonicalContext22.CanonicalContext != context)
            throw new InvalidDataException("The map-only board checkpoint belongs to another original route.");
        _ = new SurveyorBoardSource22(context, baseline["route/mapfile.trk"], ground, assets.Terrain,
            current, companion, null, out var edited);
        if (topology.Snapshot.ChangedMembers.Contains("route/mapfile.gnd"))
            topology.BindBoardSurface98(edited, baseline["route/mapfile.gnd"], assets.Terrain);
    }
}
#endif
