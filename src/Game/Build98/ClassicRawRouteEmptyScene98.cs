using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    /// <summary>Project only actor banks that have complete source-backed runtime coverage.</summary>
    internal static IReadOnlyDictionary<string, byte[]> ProjectEmptyScene(NativePair pair, GeometryMetadata98 geometry,
        RailProjection rail, IReadOnlyDictionary<SurveyorNativeKuid, SplineRole98> roles, CancellationToken cancellation,
        IReadOnlyDictionary<SurveyorNativeKuid, ClassicSourceGroundTextures98.Package>? fixedTrackCompanions = null)
    {
        var fixedTrack = fixedTrackCompanions is { Count: > 0 }
            ? ProjectFixedTracks(pair, fixedTrackCompanions, cancellation) : null;
        if (pair.RouteObjects.Records.Count != (fixedTrack?.Names.Length ?? 0) ||
            pair.Profiles.Any(profile => profile.Objects.Records.Count != 0))
        {
            string coverage = fixedTrack is null ? "" :
                $" Fixed-track bindings verified for {fixedTrack.Names.Length} of {pair.RouteObjects.Records.Count} map actors.";
            throw new NotSupportedException("Classic scene projection requires original route and profile actor bindings." + coverage);
        }
        cancellation.ThrowIfCancellationRequested();
        string track = NativeBytes.Hash(pair.MapGraph.Data);
        string obs = NativeBytes.Hash(pair.Route.Files["mapfile.obs"]);
        string kuid = pair.Route.Key.ToString();
        string map = pair.Map;
        var empty = Array.Empty<object>();
        var none = new Dictionary<string, object>();
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["curve_geometry.json"] = geometry.Curves,
            ["link_handles.json"] = geometry.Handles,
            ["authored_route.json"] = geometry.NativeTrack,
            ["authored_terrain.json"] = geometry.NativeTerrain,
            ["authored_route.trk"] = pair.MapGraph.Data,
            ["authored_terrain.bin"] = pair.HeightStream,
            ["consists.bin"] = TrackWords(0x50434c54, 2, 0, 0, 0),
            ["scenery.bin"] = TrackWords(0x50534c54, 2, 0, 1, 0),
        };
        Emit("source_attachments.json", new
        {
            schema = "native-source-attachments/1", instances = empty, unresolved = empty, placedPieces = 0, nullRecords = 0
        });
        if (fixedTrack is null)
            Emit("source_scenery.json", new { schema = "source-scenery/1", extractionSkipped = empty, records = empty });
        else
        {
            foreach (var (path, bytes) in fixedTrack.Members)
                files.Add(path, bytes);
        }
        Emit("scenery_assembly.json", new { schema = "source-scenery-assembly/1", assets = none, instances = empty, unresolved = empty });
        Emit("source_bridge_specs.json", new { schema = "source-bridge-specs/1", routes = MapValue(track), specs = none });
        Emit("external-map-names.json", new
        {
            schema = "trainzlab-external-map-names/1", routeKuid = kuid, trackSha256 = track, sourceObsSha256 = obs,
            actors = (object[]?)fixedTrack?.Names ?? empty, cameras = empty
        });
        Emit("trackside_scripts.json", new
        {
            schema = "gsl-trackside-scripts/v1", track_sha256 = NativeBytes.Hash(rail.Render["track.bin"]), objects = empty
        });
        Emit("speedboards.json", new
        {
            schema = "authored-speedboards/1", routeKuid = kuid,
            source = new { attachments = Hash("source_attachments.json"), originalObsSha256 = obs, originalTrackSha256 = track }, objects = empty
        });
        Emit("crossing_data.json", new
        {
            schema = "trainzlab-crossing-data/1", routeKuid = kuid, sourceObsSha256 = obs,
            originalActorCount = 0, crossingSources = 0, assets = none, instances = empty
        });
        if (fixedTrack is null)
            Emit("special_records.json", empty);
        Emit("source_style_classes.json", roles.ToDictionary(row => FormattableString.Invariant($"{unchecked((int)row.Key.PackedUser)}:{row.Key.Content}"),
            row => new
            {
                kind = row.Value.Config.GetProperty("kind").GetString(), @class = row.Value.Class,
                roleEvidence = row.Value.Supplied ? "exact original rail in route companion" : "exact installed spline declaration",
                bindingKuid = row.Value.BindingKuid, source = row.Value.Source
            }, StringComparer.Ordinal));

        var declared = new Dictionary<string, object>(StringComparer.Ordinal);
        if (fixedTrack is not null)
            Declare("classicFixedTrackShapes", FixedTrackCatalogue);
        Catalogue("trackDirection", "track-direction.json", new
        {
            schema = "original-track-direction-assets/1",
            nativeContract = new
            {
                // Same evidence set as build_route_catalogues98.py and the Classic Trackside runtime reader.
                elfSha256 = NativeDefaultSignalBindings83.NativeSha256, loader = "0x4bcb64", decision = "0x4bcd24",
                mask = 0x08000000, missingValue = false, tagString = "0xc8e520", instructionWords = new Dictionary<string, uint>
                {
                    ["0x4bcd14"] = 3818921984, ["0x4bcd24"] = 3813670912, ["0x4bcd30"] = 329253634,
                    ["0x4bcd38"] = 65012482, ["0x4bcd40"] = 294133760, ["0x4bcd48"] = 532480
                }
            },
            maps = MapValue(new
            {
                routeKuid = kuid, originalObsSha256 = obs, originalTrackSha256 = track, attachmentSha256 = Hash("source_attachments.json"),
                ledger = Hashes("source_attachments.json", "source_scenery.json", "external-map-names.json", "trackside_scripts.json", "speedboards.json"),
                records = 0, concreteRecords = 0, searchLimitedRecords = 0, roles = none,
                colocatedCoordinates = empty, instances = empty
            }),
            assets = none, sourceProofs = new { configSources = none }
        }, RouteCatalogues98.ClassicTrackside);
        var triggers = MapValue(new
        {
            inputs = Hashes("source_attachments.json", "trackside_scripts.json", "authored_route.trk"), rows = empty, unadmitted = empty
        });
        Catalogue("trackTriggerRanges", "track-trigger-ranges.json", new { schema = "original-map-track-trigger-ranges/1", maps = triggers });
        Catalogue("junctionTriggerRanges", "junction-trigger-ranges.json", new { schema = "original-map-junction-trigger-ranges/1", maps = triggers });
        Catalogue("signalAdmission", "signal-admission.json", new
        {
            schema = "original-default-signal-admission83/1", originalNativeSha256 = NativeDefaultSignalBindings83.NativeSha256,
            originalSelector = new
            {
                address = "0x367d04", owner = "MOSignalSpec virtual18", library = "signal.gsl", className = "Signal",
                condition = "native authored script selector is empty", noLampOrModeInference = true
            },
            assets = none, instances = MapValue(none), sourceInputs = Hashes("trackside_scripts.json", "source_scenery.json", "source_attachments.json")
                .ToDictionary(row => "assets/maps/" + map + "/" + row.Key, row => row.Value, StringComparer.Ordinal),
            sourceProofs = new { obsSha256 = obs, trackSha256 = track },
            population = MapValue(new { placementAliases = 0, historicalOwners = 0, originalOwners = 0 }), lightingJoins = none
        });
        Catalogue("commodityProducts", "commodity-products.json", new
        {
            schema = "original-commodity-route-products/1",
            qualification = "Original placed compound properties and typed config/attachment data",
            routes = MapValue(new
            {
                sourceScenerySha256 = Hash("source_scenery.json"), specialRecordsSha256 = Hash("special_records.json"),
                recordCount = 0, sourceKuids = empty, industries = empty
            }),
            assets = none, products = empty, unresolvedProductReferences = none
        });
        Catalogue("industryAttachments", "industry-attachments.json", new { schema = "original-industry-attachments83/1", assets = empty });
        Catalogue("portalAttachments", "portal-attachments.json", new { schema = "original-portal-attachments83/1", attachments = empty });
        Catalogue("scenerySounds", "scenery-sounds.json", new
        {
            schema = "original-placed-sound-scripts/1", assets = none, placements = MapValue(empty),
            mapSources = MapValue(new
            {
                path = "native-source/route/mapfile.obs", sha256 = obs, scenerySha256 = Hash("source_scenery.json"), placed = 0
            }),
            missingAssets = empty
        });
        Catalogue("worldEnvironment", "world-environment.json", new
        {
            schema = "trainzlab-route-world-environment/1", map, latitude = pair.Latitude, lightingKeyWords = pair.LightingWords
        });
        foreach (var (name, data) in ProjectEmptyAuthoredProfiles(pair, cancellation)) files.Add(name, data);
        Declare("authoredSessions", "authored/inventory.json");
        Declare("authoredSessionPlacements", "authored/placements.json");
        Declare("authoredSessionPrograms", "authored/programs.json");
        string[] playtest = ["authored_route.trk", "source_scenery.json", "scenery_assembly.json", "source_attachments.json",
            "trackside_scripts.json", "speedboards.json", "crossing_data.json", "special_records.json", "curve_geometry.json", "link_handles.json"];
        Emit("route-catalogues.json", new
        {
            schema = RouteCatalogues98.Schema, map, catalogues = declared, pending = none,
            playtestSources = Hashes(playtest).ToDictionary(row => "maps/" + map + "/" + row.Key, row => row.Value, StringComparer.Ordinal)
        });
        return files;

        void Catalogue(string entry, string name, object data, string? format = null)
        {
            string file = "catalogues/" + name;
            Emit(file, data);
            Declare(entry, file, format);
        }

        void Declare(string entry, string file, string? format = null) =>
            declared.Add(entry, format is null ? new { file, sha256 = Hash(file) } :
                new { file, sha256 = Hash(file), format });

        Dictionary<string, T> MapValue<T>(T value) => new(StringComparer.Ordinal) { [map] = value };
        Dictionary<string, string> Hashes(params string[] names) => names.ToDictionary(name => name, Hash, StringComparer.Ordinal);
        string Hash(string file) => NativeBytes.Hash(files[file]);
        void Emit(string file, object data) => files.Add(file, [.. Compact(data), (byte)'\n']);
    }
}
