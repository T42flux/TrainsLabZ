#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Placed signal constructors and scripts from the installed route archives.</summary>
internal static class InstalledSignals98
{
    private static readonly string[] Maps = { "usa-city-and-country", "outback-australia", "black-forest" };
    internal sealed record Entry(SurveyorTracksideTemplate97 Template, JsonObject Attachment, JsonObject[] Scripts)
    {
        internal JsonObject? Speedboard98 { get; init; }
        internal float? BufferSpeed98 { get; init; }
        internal bool SurveyorOnly98 { get; init; }
        internal bool SignalTrigger98 { get; init; }
        internal IReadOnlyList<string>? MeshFiles98 { get; init; }
        internal TrainzLab.Assets.LocalTrackSignal98? LocalSignal98 { get; init; }
        internal TrainzLab.Assets.TracksideWorldName98? WorldName98 => LocalSignal98?.WorldName98 ?? Template.PassiveName98;
        internal int[][]? JunctionModeParts98 { get; init; }
    }

    internal static byte[] ReadBlankAssembly(string assets)
    {
        const string member = "maps/new-route/scenery_assembly.json";
        using var data = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets,"maps/new-route/surveyor-content.json")));
        var row = data.RootElement.GetProperty("files").EnumerateArray()
            .Single(file => file.GetProperty("path").GetString() == member);
        return ReadPinned(assets,member,row.GetProperty("sha256").GetString());
    }

    private static byte[] ReadPinned(string assets, string relative, string? expected)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(assets,relative));
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installed signal source bytes differ for " + relative);
        return bytes;
    }

    internal static Dictionary<SurveyorNativeKuid, Entry> Read(string assets)
    {
        var results = new Dictionary<SurveyorNativeKuid, Entry>();
        foreach (string map in Maps)
        {
            string directory = $"maps/{map}";
            string descriptorPath = Path.Combine(assets, directory, "surveyor-content.json");
            if (!File.Exists(descriptorPath)) continue;
            using var descriptor = JsonDocument.Parse(File.ReadAllBytes(descriptorPath));
            var source = descriptor.RootElement;
            string obs = directory + "/surveyor/scene/mapfile.obs";
            if (source.GetProperty("schema").GetString() != "trainslabz-surveyor-content/1" ||
                source.GetProperty("mapId").GetString() != map || source.GetProperty("sceneObs").GetString() != obs)
                throw new InvalidDataException("Installed signal descriptor does not match " + map);
            var pins = source.GetProperty("files").EnumerateArray()
                .ToDictionary(file => file.GetProperty("path").GetString()!, file => file.GetProperty("sha256").GetString()!);
            byte[] ReadMember(string relative) => ReadPinned(assets,relative,pins[relative]);
            byte[] records = ReadMember(obs);
            var document = new SurveyorNativeRecords(records,0,9);
            var attachments = JsonNode.Parse(ReadMember(directory + "/source_attachments.json"))!["instances"]!.AsArray()
                .Where(node => node?["trackside"] is not null && node["bank"]?.GetValue<string>() != "session")
                .ToLookup(node => node!["recordOffset"]!.GetValue<int>());
            var scripts = JsonNode.Parse(ReadMember(directory + "/trackside_scripts.json"))!["objects"]!.AsArray()
                .Where(node => node?["kind"]?.GetValue<string>() == "signal")
                .ToLookup(node => node!["asset"]!["kuid"]!.GetValue<string>());
            foreach (var row in document.Records)
            {
                if (row.Tag != SurveyorTrackside97.Signal || SurveyorTrackside97.IsNull(row.Asset) ||
                    results.ContainsKey(row.Asset) || !SurveyorTrackside97.TryLayout(records,row,out var layout) ||
                    !SurveyorTrackside97.TryPose(records,row,out _,out _,out uint r1,out uint r2,out _) || r1 != 0 || r2 != 0)
                    continue;
                string key = SurveyorTrackside97.Wire(row.Asset);
                var attached = attachments[row.Offset+4].FirstOrDefault(node => node!["kuid"]!.GetValue<string>() == key);
                if (attached is null || !float.IsFinite(attached["trackside"]!.GetValue<float>())) continue;
                var matchingScripts = scripts[key].Where(node => Matches(node!, attached,row.Id)).Cast<JsonObject>().ToArray();
                if (matchingScripts.Length == 0) continue;
                var template = new SurveyorTracksideTemplate97(row.Asset,row.Tag,
                    matchingScripts[0]["asset"]!["username"]!.GetValue<string>(),false,
                    SurveyorTrackside97.RecordBytes(records,row),SurveyorTrackside97.Relative(layout,row))
                {
                    InstalledOffset98 = attached["trackside"]!.GetValue<float>()
                };
                results.Add(row.Asset,new(template,attached.AsObject(),matchingScripts));
            }
        }
        return results;
    }

    private static bool Matches(JsonNode script, JsonNode attachment, uint sourceId)
    {
        if (script["host"]?["sourceRecordId"] is { } identity) return identity.GetValue<uint>() == sourceId;
        if (script["world_pos"] is not { } world) return false;
        bool Same(JsonNode? original) => original is not null &&
            Enumerable.Range(0,3).All(axis => Math.Round(original[axis]!.GetValue<double>(),3,MidpointRounding.ToEven)
                == world[axis]!.GetValue<double>());
        return Same(attachment["position"]) || Same(attachment["resolvedPosition"]);
    }
}
#endif
