using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed partial class NativeIndustrySource83
{
    internal const string NorthbayIndustryFile98 = "northbay-industry-source.json";
    internal const string NorthbayWaterAnimationFile98 = "northbay-water-runtime/anim.kin";
    internal const string NorthbayWaterAnimationSha98 = "8acb327ae3ad6437d6ac1e6cd457b15c01610a1a55548697aa975ed42c139556";
    private static readonly HashSet<int> NorthbayWaterIds98 = [5392,5434,5456,5460,5461,5462,5464,5483,5485,5497];
    internal const string NorthbayIndustrySha98 = "6a4d85151c4a96aa029f3ea82aa3c04951b217faaac7b9e6317ee3c4457ecb24";

    private static NativeIndustrySource83 LoadNorthbay98(string mapDirectory, bool portals)
    {
        string filename = Path.Combine(mapDirectory, NorthbayIndustryFile98);
        if (!File.Exists(filename))
            throw new InvalidDataException("Northbay needs its original 38-actor industry namespace.");
        byte[] raw = PreparedLocalVehicleStore98.Read(filename, 1024 * 1024, NorthbayIndustrySha98);
        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "northbay-ts10-industry-source/1" ||
            root.GetProperty("routeKuid").GetString() != NorthbayFreeDrive98.MapKuid ||
            root.GetProperty("map").GetString() != NorthbayFreeDrive98.MapId ||
            root.GetProperty("publicRegistration").GetBoolean())
            throw new InvalidDataException("Northbay industry source belongs to another route.");
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "manifest.json"), 1024 * 1024));
        if (!manifest.RootElement.GetProperty("routePreparationOnly98").GetBoolean() ||
            manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() != NorthbayFreeDrive98.MapKuid)
            throw new InvalidDataException("Northbay industry source requires the exact private TS10 route.");
        foreach (var member in root.GetProperty("inputs").EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, member.Name), 64 * 1024 * 1024, member.Value.GetString());

        string waterFile = Path.Combine(mapDirectory, NorthbayWaterAnimationFile98);
        bool waterProcess = !portals && File.Exists(waterFile);
        if (waterProcess)
            _ = PreparedLocalVehicleStore98.Read(waterFile, 1024 * 1024, NorthbayWaterAnimationSha98);
        using var waterFilling = waterProcess ? NorthbayWaterFilling98.Open(mapDirectory) : null;
        var records = root.GetProperty("records").EnumerateArray().ToArray();
        var original = AuthoredRouteData.LoadOptional(mapDirectory)
            ?? throw new InvalidDataException("Northbay industries require the original track source.");
        var handles = new HashSet<uint>();
        var ids = new HashSet<int>();
        var offsets = new HashSet<int>();
        var rows = new List<Industry>();
        var assets = root.GetProperty("assets");
        foreach (var row in records)
        {
            int id = row.GetProperty("recordId").GetInt32();
            int offset = row.GetProperty("recordOffset").GetInt32();
            if (!ids.Add(id) || !offsets.Add(offset) || row.GetProperty("tag").GetString() != "DNIm")
                throw new InvalidDataException("Northbay industry namespace contains a foreign or duplicate actor.");
            var spans = row.GetProperty("ownedSpans").EnumerateArray().ToDictionary(
                span => span.GetProperty("handle").GetUInt32(),
                span => (Start: span.GetProperty("start").GetUInt32(), End: span.GetProperty("end").GetUInt32()));
            foreach (var span in spans)
                if (!handles.Add(span.Key) || !original.Links.TryGetValue(span.Key, out var link) ||
                    link.Start != span.Value.Start || link.End != span.Value.End)
                    throw new InvalidDataException("Northbay industry span no longer joins its original graph: " + span.Key);
            string? runtime = row.GetProperty("runtime").GetString();
            if (runtime is not ("portal-tunnel" or "untranslated-industry-script"))
                throw new InvalidDataException("Northbay industry requires a verified config and fixed-track owner: " + id);
            if ((runtime == "portal-tunnel") == portals)
            {
                var asset = assets.GetProperty(row.GetProperty("sourceKuid").GetString()!);
                rows.Add(ReadNorthbayIndustry98(row, asset, spans, id, offset, portals, waterProcess, waterFilling));
            }
        }
        if (records.Length != 38 || handles.Count != 142 || rows.Count != (portals ? 1 : 37) ||
            root.GetProperty("nullBuildable").GetProperty("recordId").GetInt32() != 620)
            throw new InvalidDataException("Northbay original industry owner population changed.");
        if (waterProcess && rows.Count(row => row.NorthbayWaterProcess98) != NorthbayWaterIds98.Count)
            throw new InvalidDataException("Northbay water tank runtime has a different source actor population.");
        return new(NorthbayIndustrySha98, rows);
    }

    private static Industry ReadNorthbayIndustry98(JsonElement row, JsonElement asset,
        IReadOnlyDictionary<uint,(uint Start,uint End)> spans, int id, int offset, bool portal, bool waterProcess, JsonDocument? waterFilling)
    {
        const string PortalKuid = "30501:22006:0";
        string wireKuid = row.GetProperty("wireKuid").GetString()!;
        string candidate = asset.GetProperty("sourceKuid").GetString()!;
        var config = asset.GetProperty("config");
        string className = config.GetProperty("class").GetString()!;
        string script = config.GetProperty("script").GetString()!;
        if ((wireKuid != candidate && candidate != row.GetProperty("officialBindingKuid").GetString()) ||
            config.GetProperty("kind").GetString() != "industry" ||
            (portal && (id != 491 || wireKuid != PortalKuid || candidate != PortalKuid ||
                className != "PortalTunnel" || script != "PortalTunnel")) || (!portal && className == "PortalTunnel"))
            throw new InvalidDataException("Northbay compound has a different authored resource or class: " + id);
        bool water = waterProcess && candidate == "86661:144043:4" &&
            wireKuid == "86661:144013:0" && className == "watertank" && script == "watertank" &&
            NorthbayWaterIds98.Contains(id);
        var byName = asset.GetProperty("attachments").EnumerateArray().ToDictionary(
            item => item.GetProperty("name").GetString()!, item => new Attachment(item.GetProperty("name").GetString()!,
                item.GetProperty("position").EnumerateArray().Select(value => value.GetSingle()).ToArray(),
                item.GetProperty("orientation").EnumerateArray().Select(value => value.GetSingle()).ToArray()),
            StringComparer.Ordinal);
        bool filling = water && waterFilling is not null;
        if (filling)
        {
            var sound = NorthbayWaterFilling98.SoundAttachment(waterFilling!.RootElement);
            byName.Add(sound.Name, sound);
        }
        var expected = config.GetProperty("attached-trigger").EnumerateObject().Select(item => new Trigger(item.Name,
            item.Value.GetProperty("att").GetString()!, Number(item.Value.GetProperty("radius")))).ToArray();
        var windows = expected.Where(window => byName.ContainsKey(window.Attachment)).ToArray();
        if (byName.Values.Any(value => value.Position.Length != 3 || value.Orientation.Length != 9 ||
                value.Position.Concat(value.Orientation).Any(word => !float.IsFinite(word))) ||
            expected.Any(window => !float.IsFinite(window.Radius) || window.Radius < 0) ||
            expected.Length != windows.Length ||
            (portal && (byName.Count != 7 || windows.Length != 2)))
            throw new InvalidDataException("Northbay original mesh attachments or trigger source changed: " + id);

        var declared = config.GetProperty("attached-track").EnumerateObject().ToArray();
        var chains = row.GetProperty("trackChains").EnumerateArray().ToArray();
        if (chains.Length == 0 || chains.Length != declared.Length)
            throw new InvalidDataException("Northbay compound original track specs differ: " + id);
        var tracks = new List<Track922>(chains.Length);
        var used = new HashSet<uint>();
        for (int index = 0; index < chains.Length; index++)
        {
            var chain = chains[index];
            var track = new Track922(chain.GetProperty("index").GetInt32(), chain.GetProperty("name").GetString()!,
                chain.GetProperty("handles").EnumerateArray().Select(value => value.GetUInt32()).ToArray(),
                chain.GetProperty("knots").EnumerateArray().Select(value => value.GetUInt32()).ToArray());
            var attachments = declared[index].Value.GetProperty("vertices").EnumerateObject()
                .Select(vertex => vertex.Value.GetString()!).ToArray();
            if (track.Index != index || track.Name != declared[index].Name ||
                track.Handles.Length == 0 || track.Knots.Length != track.Handles.Length + 1 ||
                attachments.Length != track.Knots.Length ||
                !attachments.SequenceEqual(chain.GetProperty("attachments").EnumerateArray().Select(value => value.GetString())))
                throw new InvalidDataException("Northbay original fixed-track specification changed: " + id);
            for (int i = 0; i < track.Handles.Length; i++)
            {
                uint handle = track.Handles[i];
                uint a = track.Knots[i];
                uint b = track.Knots[i + 1];
                if (!used.Add(handle) || !spans.TryGetValue(handle, out var span) || (span != (a, b) && span != (b, a)))
                    throw new InvalidDataException("Northbay fixed track has a foreign or repeated span: " + handle);
            }
            tracks.Add(track);
        }
        if (used.Count != spans.Count || (portal && (tracks.Count != 1 || used.Count != 6)))
            throw new InvalidDataException("Northbay compound track omits an original span: " + id);

        var position = row.GetProperty("nativePosition");
        var orientation = row.GetProperty("rotation");
        if (orientation[1].GetDouble() != 0)
            throw new InvalidDataException("Northbay industry trigger needs its authored pitch transform: " + id);
        var pose = new NativeSpatialPosition(0, 0, position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle());
        // No authored profile properties are present in the private route-only
        // input. Native constructors own initial queue and Portal settings.
        var emptyPlacedProperties = JsonSerializer.SerializeToElement(new Dictionary<string, int>());
        var primary = tracks[0];
        string? unavailable = portal || filling ? null : $"Original Northbay {className} script {script} needs its compatible runtime";
        return new Industry(id, offset, wireKuid[..wireKuid.LastIndexOf(':')], className,
            row.GetProperty("name").GetString()!, pose, orientation[0].GetDouble(), primary.Name, primary.Handles, primary.Knots,
            byName, windows, emptyPlacedProperties, config.Clone())
        {
            Tracks922 = tracks.AsReadOnly(), NorthbayScriptUnavailable98 = unavailable, NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling
        };
    }
}
