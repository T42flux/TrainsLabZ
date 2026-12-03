using System.Collections.ObjectModel;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Source-derived registrations for the in-process gameplay host. This loads
/// declarative content only: it does not execute script instructions or load a captured world.
/// The physical grouping and registration order retain the route-host contract.</summary>
public sealed class InProcessRouteRegistry83
{
    public sealed record Signal(int Index, string Kuid, string Name, string SourceKey,
        IReadOnlyList<double> Position, int Edge, double T, int Facing,
        IReadOnlyList<string> RecordIds);
    public sealed record RouteObject(int Index, string Kind, string Kuid, string Name,
        string VmKey, IReadOnlyList<double> Position, int Edge, double T, int? Node, int? Entry)
    {
        internal bool SilentCrossing98 { get; init; }
    }

    public string MapId { get; }
    public string TrackSha256 { get; }
    public string BindingsSha256 { get; }
    public IReadOnlyDictionary<string, string> SourceHashes { get; }
    public IReadOnlyList<Signal> Signals { get; }
    public IReadOnlyList<RouteObject> Objects { get; }
    internal IReadOnlySet<string> SilentCrossings98 { get; }
#if TRAINZLAB_SURVEYOR_90S1
    internal IReadOnlyDictionary<string, TrainzLab.Assets.LegacyCrossingBell98> LegacyCrossingBells98 { get; }
#endif
    public IReadOnlyList<int> JunctionNodes { get; }
    public IReadOnlyList<string> PortalSourceKeys { get; }
    internal SourceGraph RegistrationGraph { get; }
    public UserTrackRegistrationInput53? EffectiveTrackInput53 {get;}

    private InProcessRouteRegistry83(string mapId, Dictionary<string, string> hashes,
        List<Signal> signals, List<RouteObject> objects, List<int> junctions, List<string> portals, SourceGraph graph,UserTrackRegistrationInput53? current53=null)
    {
        MapId = mapId;
        SourceHashes = new ReadOnlyDictionary<string, string>(hashes);
        TrackSha256 = hashes["track.bin"];
        BindingsSha256 = hashes["trackside_scripts.json"];
        Signals = signals.AsReadOnly(); Objects = objects.AsReadOnly();
        SilentCrossings98 = objects.Where(obj => obj.SilentCrossing98).Select(obj => obj.VmKey).ToHashSet(StringComparer.Ordinal);
#if TRAINZLAB_SURVEYOR_90S1
        var bells = new Dictionary<string, TrainzLab.Assets.LegacyCrossingBell98>(StringComparer.Ordinal);
        if (current53?.Assets93.NativeRemainingPlan93?.Source.Obs.Actors is { } actors &&
            current53.Assets93.LocalAddons98.RigidCompounds98.Values.Any(entry => entry.Model.Animation?.LegacyBell98 is not null))
        {
            foreach (var (key, actor) in actors)
                if (actor.Tag == TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98.CrossingTag &&
                    current53.Assets93.LocalAddons98.RigidCompounds98.TryGetValue(actor.Resource, out var entry) &&
                    entry.Model.Animation?.LegacyBell98 is { } bell)
                    bells.Add("route:compound-crossing:" + key.Member + ":" + key.Id, bell);
        }
        LegacyCrossingBells98 = bells;
#endif
        JunctionNodes = junctions.AsReadOnly(); PortalSourceKeys = portals.AsReadOnly();
        RegistrationGraph = graph;EffectiveTrackInput53=current53;
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Text(JsonElement value, string key, string fallback = "") =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var child) && child.ValueKind == JsonValueKind.String
            ? child.GetString() ?? fallback : fallback;
    private static JsonElement Child(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var child) ? child : default;
    private static int? Integer(JsonElement value, string key) =>
        Child(value, key) is { ValueKind: JsonValueKind.Number } child ? child.GetInt32() : null;
    private static double Number(JsonElement value, string key, double fallback) =>
        Child(value, key) is { ValueKind: JsonValueKind.Number } child ? child.GetDouble() : fallback;
    private static double[] Position(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3
        ? value.EnumerateArray().Select(x => x.GetDouble()).ToArray() : throw new InvalidDataException("Route object has no three-axis source position.");
    private static bool IsRouteKind(string kind) => kind is "trackmark" or "crossing" or "trackside" or "junction_lever" or "turntable";

    // Preserve Python's round(binary64, digits) at the legacy registration wire
    // boundary. Math.Round(x, digits) can manufacture a tie after scaling:
    // round(0.99865, 4) is 0.9987 in the source host, but Math.Round gives 0.9986.
    private static double SourceRound(double value, int digits)
    {
        if (!double.IsFinite(value)) throw new InvalidDataException("Non-finite source registration number.");
        if (value == 0) return value;
        ulong bits = (ulong)BitConverter.DoubleToInt64Bits(Math.Abs(value));
        int exponentBits = (int)((bits >> 52) & 0x7ff);
        ulong mantissa = bits & 0x000fffffffffffffUL;
        int exponent = exponentBits == 0 ? -1074 : exponentBits - 1023 - 52;
        BigInteger numerator = exponentBits == 0 ? mantissa : mantissa | 0x0010000000000000UL;
        int scale = (int)Math.Pow(10, digits);
        numerator *= scale;
        BigInteger denominator = BigInteger.One;
        if (exponent >= 0) numerator <<= exponent; else denominator <<= -exponent;
        BigInteger quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        int compare = (remainder * 2).CompareTo(denominator);
        if (compare > 0 || compare == 0 && !quotient.IsEven) quotient++;
        double result = (double)quotient / scale;
        return value < 0 ? -result : result;
    }

    public static InProcessRouteRegistry83 Load(string mapDirectory) =>
        PreparedGeometry97f11.ReadRegistration(mapDirectory, static dir => LoadCore90(dir, false));
    public static InProcessRouteRegistry83 Load(string mapDirectory,UserTrackRegistrationInput53 current)=>LoadCore90(mapDirectory,false,current);
    internal static InProcessRouteRegistry83 LoadHistoricalRouteScope90(string mapDirectory,string original,string registration)
    {
        string map=Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(mapDirectory)));
        LegacyRouteRegistration90.ValidateAuthority(map,original,registration);
        var result=LoadCore90(mapDirectory,true);
        LegacyRouteRegistration90.Validate(result,NativeDefaultSignalBindings83.Load(mapDirectory),original,registration);
        return result;
    }
    internal sealed record SignalReceiptSource98(string Map, string TrackSha256,
        string BindingsSha256, NativeInProcessSignalQueryReceipt83.Signal[] Signals);

    internal static SignalReceiptSource98 ReadEditedSignalReceipt98(TrainzLab.Assets.SceneAssets assets)
    {
        var edited = assets.NativeRemainingPlan93?.Scenery ??
            throw new InvalidOperationException("An edited signal receipt requires the admitted OBS generation.");
        string map = assets.MapId;
        string directory = Path.Combine(assets.AssetsDir, "maps", map);
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        byte[] Read(string file)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(directory, file));
            hashes[file] = Sha(bytes);
            return bytes;
        }

        _ = Read("track.bin");
        using var original = JsonDocument.Parse(Read("trackside_scripts.json"));
        using var current = JsonDocument.Parse(edited.Document("trackside_scripts.json"));
        if (Text(current.RootElement, "track_sha256") is { Length: > 0 } expected && expected != hashes["track.bin"])
            throw new InvalidDataException("Edited signal receipt belongs to a different track export.");
        using var admission = ReadSignalAdmission98(directory, map, assets.AssetsDir, hashes, Read);
        var rows = current.RootElement.GetProperty("objects").EnumerateArray().ToArray();
        var originals = original.RootElement.GetProperty("objects").EnumerateArray()
            .ToDictionary(row => Text(row, "id"), StringComparer.Ordinal);
        var byId = rows.ToDictionary(row => Text(row, "id"), StringComparer.Ordinal);
        var (groups, _) = SignalGroups98(map, rows, byId, originals, admission,
            row => Child(row, "native_attachment_dormant").ValueKind == JsonValueKind.True,
            edited.WasTracksideAliasRetired98);
        return new(map, hashes["track.bin"], hashes["trackside_scripts.json"], groups.Select((group, index) =>
            new NativeInProcessSignalQueryReceipt83.Signal(index, Text(Child(group[0], "asset"), "kuid"),
                group.Select(row => Text(row, "id")).ToArray())).ToArray());
    }

    private static JsonDocument ReadSignalAdmission98(string mapDirectory, string mapId, string assetRoot,
        Dictionary<string, string> hashes, Func<string, byte[]> Read)
    {
        var signalSource = NativeRouteContent111.SignalSource(mapId,mapDirectory);
        byte[] admissionBytes = File.ReadAllBytes(Path.Combine(assetRoot, "backend", signalSource.File));
        string admissionSha = signalSource.Sha256;
        if (Sha(admissionBytes) != admissionSha) throw new InvalidDataException("Default signal source admission identity differs.");
        hashes["../../backend/" + signalSource.File] = admissionSha;
        var admission = JsonDocument.Parse(admissionBytes);
        try
        {
            var sourceInputs = admission.RootElement.GetProperty("sourceInputs");
            foreach (string file in new[] { "trackside_scripts.json", "source_scenery.json", "source_attachments.json" })
            {
                if (!hashes.ContainsKey(file)) Read(file);
                if (sourceInputs.GetProperty("assets/maps/" + mapId + "/" + file).GetString() != hashes[file])
                    throw new InvalidDataException("Default signal source input differs: " + file);
            }
            return admission;
        }
        catch
        {
            admission.Dispose();
            throw;
        }
    }

    private static (List<List<JsonElement>> Groups, HashSet<string> DefaultAliases) SignalGroups98(
        string mapId, JsonElement[] rows, Dictionary<string, JsonElement> byId,
        Dictionary<string, JsonElement> originalRows93, JsonDocument admission,
        Func<JsonElement, bool> DormantTrackside, Func<string, bool> retired)
    {
        var groups = new List<List<JsonElement>>();
#if TRAINZLAB_SURVEYOR_90S1
        var freshDwarfs = new List<List<JsonElement>>();
#endif
        var groupIndex = new Dictionary<(string Kuid, double X, double Z, string? Actor), List<JsonElement>>();
        foreach (var row in rows)
        {
            if (Text(row, "kind") != "signal" || DormantTrackside(row)) continue;
            var policyRow93=originalRows93.GetValueOrDefault(Text(row,"id"),row);
            double[] pos = Position(policyRow93.GetProperty("world_pos"));
            string? freshActor = row.TryGetProperty("fresh_mosignal98", out var fresh) &&
                fresh.ValueKind == JsonValueKind.True ? Text(row, "id") : null;
            string kuid = Text(Child(row, "asset"), "kuid");
#if TRAINZLAB_SURVEYOR_90S1
            if (freshActor is not null && FreshDwarfSignals98.Supports(kuid))
            {
                freshDwarfs.Add(new() { row });
                continue;
            }
#endif
            var key = (kuid, SourceRound(pos[0], 1), SourceRound(pos[2], 1), freshActor);
            if (!groupIndex.TryGetValue(key, out var group)) { group = new(); groupIndex.Add(key, group); groups.Add(group); }
            group.Add(row);
        }
        var defaultAliases = new HashSet<string>(StringComparer.Ordinal);
        foreach (var owner in admission.RootElement.GetProperty("instances").GetProperty(mapId).EnumerateObject())
        {
            var source = owner.Value;
            var group = new List<JsonElement>();
            var originals = new List<JsonElement>();
            foreach (var alias in source.GetProperty("scriptRecordIds").EnumerateArray())
            {
                string id = alias.GetString()!;
                if (!defaultAliases.Add(id) || !originalRows93.TryGetValue(id, out var original) || !IsDefaultSignal(original))
                    throw new InvalidDataException("Default signal has no unique original source alias: " + id);
                originals.Add(original);
                var coordinate = source.GetProperty("resolvedCoordinate");
                var host = original.GetProperty("host");
                if (host.GetProperty("source_handle").GetUInt32() != coordinate.GetProperty("handle").GetUInt32() ||
                    host.GetProperty("source_distance").GetDouble() != coordinate.GetProperty("distance").GetDouble())
                    throw new InvalidDataException("Default signal source coordinate differs: " + id);
                if (!byId.TryGetValue(id, out var row))
                {
                    if (!retired(id))
                        throw new InvalidDataException("Default signal alias is missing without a retired actor: " + id);
                    continue;
                }
                if (!IsDefaultSignal(row))
                    throw new InvalidDataException("Default signal alias changed its original class or resource: " + id);
                if (!DormantTrackside(row)) group.Add(row);
            }
            if (!ClassicSignalAliases98.Matches(mapId, source, originals))
                throw new InvalidDataException("Default signal physical alias population differs: " + owner.Name);
            if (group.Count > 0) groups.Add(group);

            bool IsDefaultSignal(JsonElement entry) => Text(entry, "kind") == "trackside" &&
                Text(Child(entry, "asset"), "kuid") == Text(source, "kuid") &&
                Text(Child(entry, "asset"), "asset_kind") == "mosignal" &&
                Text(Child(entry, "script"), "library") == "trackside.gsl";
        }
#if TRAINZLAB_SURVEYOR_90S1
        groups.AddRange(freshDwarfs);
#endif
        return (groups, defaultAliases);
    }

    private static InProcessRouteRegistry83 LoadCore90(string mapDirectory,bool historicalRouteViews90,UserTrackRegistrationInput53? current53=null)
    {
        mapDirectory = Path.GetFullPath(mapDirectory);
        string mapId = Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        string assetRoot = Path.GetFullPath(Path.Combine(mapDirectory, "..", ".."));
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        byte[] Read(string name) { byte[] bytes = File.ReadAllBytes(Path.Combine(mapDirectory, name)); hashes[name] = Sha(bytes); return bytes; }
        byte[] trackBytes = Read("track.bin");
        using var routeDocument = JsonDocument.Parse(Read("trackside_scripts.json"));
        using var currentDocument93=current53?.Assets93.NativeRemainingPlan93 is{}remaining93?JsonDocument.Parse(remaining93.Scenery.Document("trackside_scripts.json")):current53?.NativeCompletion93 is{}native93?JsonDocument.Parse(native93.Junctions.TracksideJson):null;
        var route = currentDocument93?.RootElement??routeDocument.RootElement;
        bool DormantTrackside(JsonElement row) => current53?.Assets93.NativeRemainingPlan93 is not null &&
            row.TryGetProperty("native_attachment_dormant", out var dormant) && dormant.ValueKind == JsonValueKind.True;
        if (Text(route, "track_sha256") is { Length: > 0 } expected && expected != hashes["track.bin"])
            throw new InvalidDataException("Route bindings belong to a different track export.");
        var graph = current53 is null?new SourceGraph(trackBytes):new SourceGraph(current53.RequireAtRegistry53(mapDirectory,trackBytes));
        var rows = route.GetProperty("objects").EnumerateArray().ToArray();
        var byId = rows.ToDictionary(row => row.GetProperty("id").GetString()!, StringComparer.Ordinal);
        var originalRows93=routeDocument.RootElement.GetProperty("objects").EnumerateArray().ToDictionary(row=>row.GetProperty("id").GetString()!,StringComparer.Ordinal);
        using var admission = ReadSignalAdmission98(mapDirectory, mapId, assetRoot, hashes, Read);
        var (groups, defaultAliases) = SignalGroups98(mapId, rows, byId, originalRows93, admission,
            DormantTrackside, id => current53?.Assets93.NativeRemainingPlan93?.Scenery.WasTracksideAliasRetired98(id) == true);


        ClassicScriptRegistration98? classicRegistration = null;
        (int Edge, double T, int Facing)? ClassicPose(JsonElement row, JsonElement host)
        {
            if (current53 is not null || RouteCatalogues98.DeclaredFormat(mapId, "trackDirection") != RouteCatalogues98.ClassicTrackside ||
                host.ValueKind != JsonValueKind.Object || Integer(host, "edge") is not null || !host.TryGetProperty("source_handle", out _)) return null;
            classicRegistration ??= new(mapDirectory, assetRoot, mapId);
            return classicRegistration.Resolve(host, Text(row, "id"));
        }

        var signals = new List<Signal>();
        foreach (var group in groups)
        {
            var row = group[0]; var host = row.GetProperty("host"); var asset = row.GetProperty("asset");
            var currentCoordinate93=current53?.NativeCompletion93 is not null?current53.RegistryCoordinate93(row,graph):((int Edge,double T,int? Facing,int? Node)?)null;
            (int Edge, double T)? highlandCoordinate = currentCoordinate93 is null && mapId == HighlandCompoundDriver98.Map
                ? HighlandSignalRegistry98.FittedCoordinate(admission.RootElement, Text(row, "id"), hashes["track.bin"]) : null;
            var classicCoordinate = ClassicPose(row, host);
            int edge = currentCoordinate93?.Edge ?? highlandCoordinate?.Edge ?? classicCoordinate?.Edge ?? Integer(host, "edge") ??
                throw new InvalidDataException("Signal lacks a source edge: " + Text(row, "id"));
            double t = currentCoordinate93?.T ?? highlandCoordinate?.T ?? classicCoordinate?.T ?? Number(host, "t", .5);
            graph.ValidateCoordinate(edge, t);
            int facing = currentCoordinate93?.Facing ?? classicCoordinate?.Facing ?? Integer(host, "facing") ?? graph.Facing(edge, t, Child(host, "junction_ahead"));
            if (facing is not (1 or -1)) throw new InvalidDataException("Signal source facing is invalid.");
            signals.Add(new(signals.Count, Text(asset, "kuid"), Text(asset, "username"), Text(row, "id"),
                Array.AsReadOnly(Position(row.GetProperty("world_pos"))), edge, t, facing,
                Array.AsReadOnly(group.Select(r => Text(r, "id")).ToArray())));
        }
        var junctions = rows.Where(row => Text(row, "kind") == "junction")
            .Select(row => Integer(Child(row, "host"), "junction_node")).Where(node => node.HasValue)
            .Select(node => node!.Value).ToList();
        if (junctions.Distinct().Count() != junctions.Count) throw new InvalidDataException("Duplicate junction registration.");
        var objects = new List<RouteObject>();
        var highlandTargets = current53 is null && HighlandTrackTargets98.IsMap(mapDirectory)
            ? HighlandTrackTargets98.Targets(mapDirectory).ToDictionary(target => target.Key, StringComparer.Ordinal) : null;
        if (highlandTargets is not null) HighlandTrackTargets98.CheckScenarioInputs(mapDirectory, hashes["track.bin"], hashes);
        var sharedNorthbayTargets = mapId == NorthbayFreeDrive98.MapId && current53 is null &&
            RouteCatalogues98.DeclaredFile(mapId, "trackTriggerRanges") is not null
            ? NorthbayTrackTargets98.Load(mapDirectory) : null;
        var sharedNorthbayAliases = sharedNorthbayTargets?.ToDictionary(source => source.Object.Id, StringComparer.Ordinal);
        foreach (var row in rows)
        {
            string kind = Text(row, "kind");
            var host = Child(row, "host"); var asset = Child(row, "asset"); var script = Child(row, "script");
            if (highlandTargets is not null && kind is ("trackmark" or "trigger"))
            {
                string key = Text(row, "id");
                if (!highlandTargets.Remove(key, out var target) || kind != target.Kind || Text(row, "class") != target.Class ||
                    Text(asset, "kuid") != target.Kuid || Text(asset, "username") != target.Username ||
                    Integer(host, "source_handle") != target.Coordinate.Edge || Integer(host, "facing") != target.Facing ||
                    host.GetProperty("source_distance").GetSingle() != target.Coordinate.Distance)
                    throw new InvalidDataException("Highland scenario target differs from its original Trackside record: " + key);
                graph.ValidateCoordinate(target.FittedEdge, target.FittedT);
                objects.Add(new(objects.Count, kind, target.Kuid, target.Username, "route:" + key, target.Position,
                    target.FittedEdge, SourceRound(target.FittedT, 4), null, null));
                continue;
            }
            if (sharedNorthbayAliases is not null && sharedNorthbayAliases.TryGetValue(Text(row, "id"), out var sharedTarget))
            {
                var original = sharedTarget.Object;
                if (kind != original.Kind || Text(asset, "kuid") != original.AssetKuid || Text(row, "class") != original.Class ||
                    Integer(host, "source_handle") != original.Coordinate.Edge || Integer(host, "facing") != original.Facing ||
                    BitConverter.SingleToUInt32Bits(host.GetProperty("source_distance").GetSingle()) !=
                        BitConverter.SingleToUInt32Bits(original.Coordinate.Distance))
                    throw new InvalidDataException("The shared target registry differs from its original source: " + original.Id);
                continue;
            }
            if (DormantTrackside(row) || !IsRouteKind(kind) || !historicalRouteViews90&&defaultAliases.Contains(Text(row, "id"))) continue;
            var currentCoordinate93=current53?.NativeCompletion93 is not null?current53.RegistryCoordinate93(row,graph):((int Edge,double T,int? Facing,int? Node)?)null;
            var classicCoordinate = ClassicPose(row, host);
            int edge = currentCoordinate93?.Edge ?? classicCoordinate?.Edge ?? Integer(host, "edge") ?? throw new InvalidDataException("Route object lacks a source edge: " + Text(row, "id"));
            double t = currentCoordinate93?.T ?? classicCoordinate?.T ?? Number(host, "t", .5); graph.ValidateCoordinate(edge, t);
            int? node = currentCoordinate93?.Node??(currentCoordinate93 is null?Integer(host, "junction_node"):null);
            if (kind == "junction_lever")
            {
                if (Text(row, "class") != "JunctionBase" || Text(asset, "asset_kind") != "mojunction" || Text(script, "libId") != "19944fe20ad62dae")
                    throw new InvalidDataException("Junction lever has no exact authored class/asset owner.");
                node ??= graph.NearestJunction(edge, t, 250);
            }
            objects.Add(new(objects.Count, kind, Text(asset, "kuid"), Text(asset, "username"), "route:" + Text(row, "id"),
                Array.AsReadOnly(Position(row.GetProperty("world_pos"))), edge, SourceRound(t, 4), node,
                Integer(Child(Child(script, "entry_points"), "PerformLogic"), "entry")));
        }
        if (current53?.Assets93.NativeRemainingPlan93 is { } compounds98 &&
            compounds98.Scenery.DocumentHashes.ContainsKey("crossing_data.json"))
        {
            using var crossingDoc98 = JsonDocument.Parse(compounds98.Scenery.Document("crossing_data.json"));
            foreach (var row in crossingDoc98.RootElement.GetProperty("instances").EnumerateArray())
            {
                if (!row.TryGetProperty("native_automatic_crossing98", out var automatic) || !automatic.GetBoolean())
                    continue;
                var rail = row.GetProperty("attached").EnumerateArray().First(a => a.GetProperty("rail").GetBoolean());
                var anchor = Position(rail.GetProperty("mid"));
                var (edge, t) = graph.Snap53(anchor, current53.CrossingEdges53(rail.GetProperty("handle").GetUInt32()));
                string key = "route:compound-crossing:" + Text(row, "native_source_member") + ":" +
                    row.GetProperty("native_source_id").GetUInt32();
                objects.Add(new(objects.Count, "crossing", Text(row, "kuid"), Text(row, "username"), key,
                    Array.AsReadOnly(Position(row.GetProperty("pos_gl"))), edge, SourceRound(t, 4), null, null)
                {
                    SilentCrossing98 = row.TryGetProperty("native_silent_crossing98", out var silent) && silent.GetBoolean()
                });
            }
        }
        if (highlandTargets is { Count: > 0 })
            throw new InvalidDataException("The Highland scenario registry omitted original target identities.");
        if (mapId == NorthbayFreeDrive98.MapId && current53 is null)
        {
            foreach (var source in sharedNorthbayTargets ?? NorthbayTrackTargets98.Load(mapDirectory))
            {
                var actor = source.Object;
                string key = "route:" + actor.Id;
                if (objects.Any(item => item.VmKey == key))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                objects.Add(new(objects.Count, actor.Kind, actor.AssetKuid, actor.AssetUsername, key,
                    source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null));
            }
            hashes["../../backend/" + NorthbayTrackTargets98.FileName] = NorthbayTrackTargets98.ManifestSha256;
        }
        using var special = JsonDocument.Parse(Read("special_records.json"));
        foreach (var row in special.RootElement.EnumerateArray())
        {
            if (Text(row, "classification") != "turntable") continue;
            double[] pos = Position(row.GetProperty("position")); var (edge, t) = graph.Snap(pos);
            string key = "route:turntable:" + row.GetProperty("offset").GetInt32();
            string caption = Text(row, "name"); if (caption.Length == 0) caption = "Turntable " + row.GetProperty("recordId").GetUInt32();
            objects.Add(new(objects.Count, "turntable", Text(row, "kuid"), caption, key, Array.AsReadOnly(pos), edge,
                SourceRound(t, 4), null, null));
        }
        var portals = rows.Where(row => Text(row, "kind") == "portal").Select(row => "portal:" + Text(row, "id")).ToList();
        return new(mapId, hashes, signals, objects, junctions, portals, graph,current53);
    }

    public string ToInitJson(Func<string, string?>? sourceName = null)=>ToInitJsonCore88(sourceName,Signals);
    internal string ToLegacyInitJson88(LegacyVmV2SeedRecipe83.State83 archive,NativeDefaultSignalBindings83 defaults,Func<string,string?>? sourceName=null)
    {
        LegacyVmV2SeedRecipe83.Validate(archive);
        return ToInitJsonCore88(sourceName,LegacySignalRegistration88.Select(MapId,Signals,defaults,archive.OriginalSnapshotJson,archive.RegistrationJson));
    }
    private string ToInitJsonCore88(Func<string,string?>? sourceName,IReadOnlyList<Signal> actualSignalScope)=>JsonSerializer.Serialize(new
    {
        ok = true, clock = 0d, libraries = 0,
        signals = actualSignalScope.Select(s => new { i = s.Index, kuid = s.Kuid, name = s.Name,
            map_name = sourceName?.Invoke("route:" + s.SourceKey), pos = s.Position.Select(v => SourceRound(v, 3)),
            edge = s.Edge, t = s.T, face = s.Facing, records = s.RecordIds }),
        junctions = JunctionNodes.Order().Select(node => new { node, vm_key = "junction:" + node }),
        route_objects = Objects.Select(o => new { i = o.Index, kind = o.Kind, kuid = o.Kuid, name = o.Name,
            vm_key = o.VmKey, map_name = sourceName?.Invoke(o.VmKey), pos = o.Position.Select(v => SourceRound(v, 3)),
            edge = o.Edge, t = o.T, node = o.Node, entry = o.Entry }),
    });

    // Original TLTR provenance for stock; explicit actual world graph for user TRK crossings.
    // Gameplay traversal continues to use the existing native authored rail owners.
    internal sealed class SourceGraph
    {
        private readonly (double X, double Y, double Z)[] vertices;
        private readonly (int A, int B)[] edges;
        private readonly double[] lengths;
        private readonly List<int>[] incident;
        private readonly HashSet<int> junctions;
        private readonly HashSet<int>? active53;
        internal SourceGraph(UserRegistrationGraphData53 current)
        {
            vertices=current.Vertices.Select(p=>((double)p.X,(double)p.Y,(double)p.Z)).ToArray();
            edges=new (int,int)[current.Edges.Count];lengths=new double[current.Edges.Count];incident=Enumerable.Range(0,vertices.Length).Select(_=>new List<int>()).ToArray();active53=new();
            if((vertices.Length==0)!=(edges.Length==0))
                throw new InvalidDataException("Current crossing graph has incomplete network geometry.");
            for(int i=0;i<edges.Length;i++)
            {
                var e=current.Edges[i];if((uint)e.A>=vertices.Length||(uint)e.B>=vertices.Length||!double.IsFinite(e.Length)||e.Length<0)throw new InvalidDataException("Current crossing graph has invalid actual network edge metric.");
                edges[i]=(e.A,e.B);lengths[i]=e.Length;
                if(e.Drivable){active53.Add(i);incident[e.A].Add(i);incident[e.B].Add(i);}
            }
            junctions=current.Junctions.ToHashSet();if(junctions.Any(j=>(uint)j>=vertices.Length))throw new InvalidDataException("Current crossing junction alias is outside actual network.");
        }
        internal void ValidateVehicleCoordinate53(int edge,double t)
        {ValidateCoordinate(edge,t);if(active53 is not null&&!active53.Contains(edge))throw new InvalidDataException("Current crossing vehicle feed names a non-drivable world edge.");}
        internal (int Edge,double T) Snap53(double[] pos,IReadOnlyList<int> sourceEdges)
        {
            int best=-1;double bestT=0,distance=double.PositiveInfinity;
            foreach(int e in sourceEdges)
            {
                if((uint)e>=edges.Length||active53 is not null&&!active53.Contains(e))throw new InvalidDataException("Current crossing anchor has a foreign/non-drivable native source path edge.");
                var a=vertices[edges[e].A];var b=vertices[edges[e].B];double x=b.X-a.X,z=b.Z-a.Z,len=x*x+z*z;if(len<=0)continue;
                double t=Math.Clamp(((pos[0]-a.X)*x+(pos[2]-a.Z)*z)/len,0,1),d=Math.Sqrt(Math.Pow(pos[0]-a.X-x*t,2)+Math.Pow(pos[2]-a.Z-z*t,2));
                if(d<distance){distance=d;best=e;bestT=t;}
            }
            if(best<0)throw new InvalidDataException("Current crossing anchor cannot bind its actual native handle path.");return(best,bestT);
        }
        public SourceGraph(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes, false); using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x52544c54 || reader.ReadUInt32() != 4) throw new InvalidDataException("Registration graph is not TLTR4.");
            int n = checked((int)reader.ReadUInt32()); if (n < 0 || n > bytes.Length / 12) throw new InvalidDataException("Invalid TLTR vertex count."); /* build97-fix1: 0 = no track yet */
            vertices = new (double, double, double)[n]; incident = new List<int>[n];
            var canonical = new int[n];
            var firstAtPosition = new Dictionary<(double, double, double), int>();
            for (int i = 0; i < n; i++)
            {
                vertices[i] = (reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()); incident[i] = new();
                if (!double.IsFinite(vertices[i].X) || !double.IsFinite(vertices[i].Y) || !double.IsFinite(vertices[i].Z))
                    throw new InvalidDataException("Non-finite TLTR registration vertex.");
                if (!firstAtPosition.TryGetValue(vertices[i], out canonical[i])) firstAtPosition.Add(vertices[i], canonical[i] = i);
            }
            n = checked((int)reader.ReadUInt32()); if (n < 0 || n > bytes.Length / 8 || n == 0 && vertices.Length != 0) throw new InvalidDataException("Invalid TLTR edge count.");
            edges = new (int, int)[n]; lengths = new double[n];
            for (int i = 0; i < n; i++)
            {
                int a = checked((int)reader.ReadUInt32()), b = checked((int)reader.ReadUInt32());
                if ((uint)a >= vertices.Length || (uint)b >= vertices.Length) throw new InvalidDataException("TLTR edge endpoint is invalid.");
                a = canonical[a]; b = canonical[b];
                edges[i] = (a, b); incident[a].Add(i); incident[b].Add(i);
                var p = vertices[a]; var q = vertices[b]; lengths[i] = Math.Sqrt(Math.Pow(q.X-p.X, 2)+Math.Pow(q.Y-p.Y, 2)+Math.Pow(q.Z-p.Z, 2));
            }
            n = checked((int)reader.ReadUInt32()); junctions = new();
            for (int i = 0; i < n; i++)
            {
                int node = checked((int)reader.ReadUInt32());
                if ((uint)node >= vertices.Length) throw new InvalidDataException("Invalid TLTR junction.");
                junctions.Add(canonical[node]);
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("TLTR registration graph has trailing data.");
        }
        public void ValidateCoordinate(int edge, double t)
        {
            if ((uint)edge >= edges.Length || !double.IsFinite(t) || t < 0 || t > 1) throw new InvalidDataException("Route registration coordinate is invalid.");
        }
        public (int Edge, double T) Snap(double[] pos)
        {
            int best = -1; double bestT = 0, distance = double.PositiveInfinity;
            for (int e = 0; e < edges.Length; e++)
            {
                if(active53 is not null&&!active53.Contains(e))continue;
                var a = vertices[edges[e].A]; var b = vertices[edges[e].B]; double x = b.X-a.X, z = b.Z-a.Z, len = x*x+z*z;
                if (len <= 0) continue;
                double t = Math.Clamp(((pos[0]-a.X)*x+(pos[2]-a.Z)*z)/len, 0, 1);
                double d = Math.Sqrt(Math.Pow(pos[0]-a.X-x*t, 2)+Math.Pow(pos[2]-a.Z-z*t, 2));
                if (d < distance) { best = e; bestT = t; distance = d; }
            }
            if (best < 0) throw new InvalidDataException("Turntable cannot snap to its source registration graph.");
            return (best, bestT);
        }
        private IEnumerable<(int Edge, double Enter, double Exit, double From, int Node, double Distance)> Walk(int edge, double t, int direction, double limit)
        {
            // build93-fix1: the visited set is only a distinct-edge guard; rent it
            // from a per-thread pool instead of allocating one per walk.
            var pool93 = visitedPool93 ??= new Stack<HashSet<int>>();
            var visited = pool93.Count > 0 ? pool93.Pop() : new HashSet<int>(); visited.Clear();
            try
            {
            double distance = 0; int guard = 0;
            while (visited.Count < 400 && distance < limit)
            {
                if (++guard > 100000) throw new InvalidDataException("Zero-length cycle in registration graph.");
                visited.Add(edge); var pair = edges[edge];
                double from = distance, exit = direction > 0 ? 1 : 0;
                distance += (direction > 0 ? 1-t : t)*lengths[edge]; int node = direction > 0 ? pair.B : pair.A;
                // Legacy registration observers select their endpoint from
                // exit_t >= enter_t, including the zero-length reverse leg at
                // t=0. Preserve that existing registration identity; the next
                // traversal leg still uses the actual direction/node above.
                yield return (edge, t, exit, from, direction > 0 || t == 0 ? pair.B : pair.A, distance);
                var p = vertices[pair.A]; var q = vertices[pair.B]; double dx = q.X-p.X, dz = q.Z-p.Z, norm = Math.Sqrt(dx*dx+dz*dz);
                if (norm == 0) norm = 1; dx = dx/norm*direction; dz = dz/norm*direction;
                int next = -1, nextDirection = 0; double best = double.NegativeInfinity;
                foreach (int candidate in incident[node])
                {
                    if (candidate == edge) continue;
                    var candidatePair = edges[candidate]; int other = candidatePair.A == node ? candidatePair.B : candidatePair.A;
                    var a = vertices[node]; var b = vertices[other]; double x = b.X-a.X, z = b.Z-a.Z, n = Math.Sqrt(x*x+z*z); if (n == 0) n = 1;
                    double dot = x/n*dx+z/n*dz;
                    if (next < 0 || dot > best) { next = candidate; best = dot; nextDirection = candidatePair.A == node ? 1 : -1; }
                }
                if (next < 0) yield break;
                edge = next; direction = nextDirection; t = direction > 0 ? 0 : 1;
            }
            }
            finally { visited.Clear(); pool93.Push(visited); }
        }
        [ThreadStatic] private static Stack<HashSet<int>>? visitedPool93;
        public int? NearestJunction(int edge, double t, double limit)
        {
            int? node = null; double best = double.PositiveInfinity;
            foreach (int direction in new[] { 1, -1 }) foreach (var step in Walk(edge, t, direction, limit+1))
            {
                if (!junctions.Contains(step.Node)) continue;
                if (step.Distance <= limit && step.Distance < best) { best = step.Distance; node = step.Node; }
                break;
            }
            return node;
        }
        public int Facing(int edge, double t, JsonElement ahead)
        {
            int? selected = Integer(ahead, "search_dir");
            if (selected is 1 or -1) return selected.Value;
            int result = -1; double best = double.PositiveInfinity;
            foreach (int direction in new[] { 1, -1 }) foreach (var step in Walk(edge, t, direction, 4000))
            {
                if (junctions.Contains(step.Node)) { if (step.Distance < best) { best = step.Distance; result = direction; } break; }
                if (step.Distance > 600) break;
            }
            return result;
        }

        internal readonly record struct Segment(int Edge, double Start, double End);
        public IReadOnlyList<Segment> SegmentsFrom(int edge, double t, int direction, double distance)
        {
            var result = new List<Segment>(); SegmentsInto93(edge, t, direction, distance, result); return result;
        }
        /// <summary>Exactly SegmentsFrom, appended to the caller's reused list.</summary>
        internal void SegmentsInto93(int edge, double t, int direction, double distance, List<Segment> result)
        {
            ValidateCoordinate(edge, t);
            double walked = 0;
            foreach (var leg in Walk(edge, t, direction, distance+1))
            {
                double length = lengths[leg.Edge], capacity = Math.Abs(leg.Exit-leg.Enter)*length;
                if (capacity <= 0) break;
                double take = Math.Min(capacity, distance-walked), fraction = take/length;
                double start = leg.Exit >= leg.Enter ? Math.Max(0, leg.Enter) : Math.Max(0, leg.Enter-fraction);
                double end = leg.Exit >= leg.Enter ? Math.Min(1, leg.Enter+fraction) : Math.Min(1, leg.Enter);
                if (end > start) result.Add(new(leg.Edge, start, end));
                walked += take; if (walked >= distance-1e-9) break;
            }
        }
        public (int Edge, double T)? PointAtDistance(int edge, double t, int direction, double distance)
        {
            ValidateCoordinate(edge, t);
            foreach (var leg in Walk(edge, t, direction, distance+1))
            {
                double capacity = Math.Abs(leg.Exit-leg.Enter)*lengths[leg.Edge];
                if (distance > leg.From+capacity+1e-9) continue;
                double offset = (distance-leg.From)/Math.Max(lengths[leg.Edge], 1e-9);
                return (leg.Edge, Math.Clamp(leg.Enter+(leg.Exit >= leg.Enter ? offset : -offset), 0, 1));
            }
            return null;
        }
    }
}
