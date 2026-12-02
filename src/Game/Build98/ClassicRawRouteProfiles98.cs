using System.Text.Encodings.Web;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    private static readonly JsonSerializerOptions CompactSceneJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Produce the ordinary authored catalogues for exact empty-population DAT and OBS banks.</summary>
    internal static IReadOnlyDictionary<string, byte[]> ProjectEmptyAuthoredProfiles(NativePair pair, CancellationToken cancellation)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var inventory = new List<object>();
        var placements = new List<object>();
        var sessions = new List<object>();
        var empty = Array.Empty<object>();
        string routeKey = pair.Route.Key.ToString();
        bool separate = pair.Profiles.Count > 1;
        uint ceiling = pair.MapGraph.Track.RawLinks.Select(row => row.Id).Concat(pair.MapGraph.Track.RawKnots.Select(row => row.Id))
            .Concat(pair.RouteObjects.Records.Select(row => row.Id)).DefaultIfEmpty().Max();
        if (ceiling >= 0xffff_fffe)
            throw new InvalidDataException("Classic authored source identities leave no room for allocation.");

        byte[] routeTrains = pair.Route.Files.TryGetValue("mapfile.trc", out var loaded) ? loaded : VersionedEmpty(0, 9, 1)[4..];
        var emptyRuleRows = VersionedEmpty(0, 0, 1)[4..];
        var emptyRailroad = VersionedEmpty(14, 14, 1);
        RequireEmptyRailroad(pair.Route, "mapfile.rlr");
        foreach (var profile in pair.Profiles)
        {
            cancellation.ThrowIfCancellationRequested();
            string id = profile.Session;
            string key = profile.Source.Key.ToString();
            byte[] dat = profile.Source.Files["profile.dat"];
            RequireEmptyRailroad(profile.Source, "profile.rlr");
            if (profile.Objects.ContainerMember != 9 || profile.Objects.Records.Count != 0 ||
                profile.Track.RawLinks.Count != 0 || profile.Track.RawKnots.Count != 0)
                throw new NotSupportedException("Profile-local objects and track require their original projection owners: " + key);
            var (offset, length) = NativeProfileDat98.EditablePrefix(dat, 1)[0];
            if (!dat.AsSpan(offset, length).SequenceEqual(emptyRuleRows))
                throw new NotSupportedException("Authored rules require their original executable programs: " + key);
            var population = new NativeVehiclePopulation93(new Dictionary<string, byte[]>
                { ["route/mapfile.trc"] = routeTrains, ["session/profile.dat"] = dat });
            if (population.Trains.Count != 0)
                throw new NotSupportedException("The route/profile train population requires its exact vehicle and contact providers: " + key);

            string source = NativeBytes.Hash(dat);
            string obs = NativeBytes.Hash(profile.Objects.Encode());
            string folder = "authored/" + (separate ? id + "/" : "");
            string input = Emit("placement.json", new
            {
                schema = "native-session/1", source = "original-profile:" + key, sourceSha256 = source,
                trains = empty, vehicles = 0,
                semantics = new { rules = empty, rulesExecuted = false, roots = empty, scenarioTreeVersion = 3,
                    scenarioTreeSupported = true, objects = empty, profileObsSha256 = obs }
            });
            string inputHash = NativeBytes.Hash(result[folder + "placement.json"]);
            var payload = new
            {
                evidenceKind = "source-extraction", mapId = pair.Map, sessionSha256 = inputHash, profileSha256 = source,
                contactCatalogSha256 = NativeBytes.Hash("{}"u8.ToArray()), trains = empty, vehicles = empty,
                meshes = new Dictionary<string, object>()
            };
            string initial = Emit("vehicle-inputs.json", new
            {
                schema = "native-vehicle-initial-inputs/1", payloadSha256 = NativeBytes.Hash(Compact(payload)), payload
            });
            string dataPath = Emit("session.json", Ordered(("schema", "original-authored-session/1"), ("id", id),
                ("kuid", key), ("name", profile.Source.Title), ("routeKuid", routeKey), ("sourceSha256", source),
                ("config", new Dictionary<string, object>()), ("semantics", Ordered(("objects", empty), ("profileObsSha256", obs),
                    ("roots", empty), ("rules", empty), ("rulesExecuted", false), ("scenarioTreeSupported", true), ("scenarioTreeVersion", 3)))));
            inventory.Add(Ordered(("id", id), ("kuid", key), ("name", profile.Source.Title), ("description", profile.Source.Description),
                ("trainCount", 0), ("vehicleCount", 0), ("ruleCount", 0), ("unresolvedRules", 0), ("tutorial", false)));
            placements.Add(Ordered(("mapId", pair.Map), ("id", id), ("kuid", key), ("sourceSha256", source),
                ("identityCeiling", ceiling), ("placementPath", input), ("placementSha256", inputHash), ("inputsPath", initial),
                ("inputsSha256", NativeBytes.Hash(result[folder + "vehicle-inputs.json"])), ("trains", 0), ("vehicles", 0)));
            var programRow = Ordered(("sessionId", id), ("route", pair.Map), ("routeKuid", routeKey), ("kuid", key),
                ("name", profile.Source.Title), ("sourceSha256", source), ("dataPath", dataPath),
                ("dataSha256", NativeBytes.Hash(result[folder + "session.json"])), ("ruleCount", 0), ("compiledRules", 0),
                ("blockedRules", 0), ("roots", empty), ("containerRules", empty), ("objectiveRoots", empty),
                ("terminalRules", empty), ("waitRules", empty), ("rules", empty));
            programRow.Add("contentSha256", NativeBytes.Hash(Compact(programRow)));
            sessions.Add(programRow);

            string Emit(string name, object value)
            {
                result.Add(folder + name, Compact(value));
                return "maps/" + pair.Map + "/" + folder + name;
            }
        }
        const string inventorySchema = "original-authored-sessions/1";
        result.Add("authored/inventory.json", Compact(Ordered(("schema", inventorySchema), ("routes", Ordered((pair.Map,
            Ordered(("defaultSession", pair.Profiles[0].Session), ("sessions", inventory))))))));
        result.Add("authored/placements.json", Compact(Ordered(("schema", "original-authored-session-placements/1"),
            ("profiles", placements))));
        var programs = Ordered(("schema", "avd-m5-compiled-sessions/1"), ("sessions", sessions), ("programs", empty),
            ("blockedPrograms", empty), ("coverage", Ordered(("catalogSchema", inventorySchema), ("ok", true),
                ("sessionCount", sessions.Count), ("ruleCount", 0), ("compiledRules", 0), ("blockedRules", 0))));
        programs.Add("contentSha256", NativeBytes.Hash(Compact(programs)));
        result.Add("authored/programs.json", Compact(programs));
        return result;

        void RequireEmptyRailroad(Owner owner, string name)
        {
            if (owner.Files.TryGetValue(name, out var railroad) && !railroad.AsSpan().SequenceEqual(emptyRailroad))
                throw new NotSupportedException("This Classic railroad rule bank needs its original runtime owner: " + name);
        }
    }

    private static SortedDictionary<string, object> Ordered(params (string Key, object Value)[] fields)
    {
        var result = new SortedDictionary<string, object>(StringComparer.Ordinal);
        foreach (var (key, value) in fields) result.Add(key, value);
        return result;
    }

    private static byte[] Compact(object value)
    {
        // json.dumps(... ensure_ascii=True, separators=(',', ':')) uses
        // lowercase UTF-16 code-unit escapes for non-ASCII source titles.
        string json = JsonSerializer.Serialize(value, CompactSceneJson);
        if (json.All(character => character < 127)) return System.Text.Encoding.ASCII.GetBytes(json);
        var ascii = new System.Text.StringBuilder(json.Length);
        foreach (char character in json)
            if (character < 127) ascii.Append(character); else ascii.Append($"\\u{(int)character:x4}");
        return System.Text.Encoding.ASCII.GetBytes(ascii.ToString());
    }
}
