#if TRAINZLAB_SURVEYOR_90S1
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class InstalledTrackObjects98
{
    internal const string DirectoryName = "track-objects98";
    internal const string SpeedboardDirectoryName = "track-speedboards98";
    internal const string SignalDirectoryName = "track-signals98";
    internal const string DecorationDirectoryName = "track-decorations98";

    internal static (string Catalogue, bool Alternate) CatalogueContext(string assets)
    {
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(assets));
        var parent = dir.Parent;
        bool alternate = parent?.Name == "surveyor-contexts" || dir.Name == "local" &&
            parent is not null && File.Exists(Path.Combine(parent.FullName, "catalog", DirectoryName, "main.json.gz"));
        string root = parent?.Name == "surveyor-contexts" ? parent.Parent!.FullName :
            alternate ? parent!.FullName : dir.FullName;
        return (Path.Combine(root, "catalog"), alternate);
    }

    internal static Dictionary<SurveyorNativeKuid, InstalledSignals98.Entry> Read(SceneAssets assets)
    {
        var entries = new Dictionary<SurveyorNativeKuid, InstalledSignals98.Entry>();
        var (catalogue, alternate) = CatalogueContext(assets.AssetsDir);
        string path = Path.Combine(catalogue, DirectoryName, alternate ? "alternate.json.gz" : "main.json.gz");
        ReadPack(assets, entries, path, alternate ? assets.LocalAddons98.TrackObjectMeshOffset98 : null);
        ReadPack(assets, entries, Path.Combine(catalogue, SignalDirectoryName, "entries.json.gz"),
            assets.LocalAddons98.FreshSignalMeshOffset98);
        ReadPack(assets, entries, Path.Combine(catalogue, SpeedboardDirectoryName, "entries.json.gz"),
            assets.LocalAddons98.FreshSpeedboardMeshOffset98);
        ReadPack(assets, entries, Path.Combine(catalogue, DecorationDirectoryName, "entries.json.gz"),
            assets.LocalAddons98.FreshDecorationMeshOffset98);
        foreach (var (key, entry) in assets.LocalAddons98.Trackside)
            entries.TryAdd(key, entry);
        return entries;
    }

    internal const string MarkersDirectoryName = "fixed-track-marks98";

    internal static Dictionary<SurveyorNativeKuid, InstalledSignals98.Entry> ReadMarkers(SceneAssets assets)
    {
        var rows = new Dictionary<SurveyorNativeKuid, InstalledSignals98.Entry>();
        var (catalogue, _) = CatalogueContext(assets.AssetsDir);
        ReadPack(assets, rows, Path.Combine(catalogue, MarkersDirectoryName, "entries.json.gz"),
            assets.LocalAddons98.FixedTrackMarkMeshOffset98, markers: true);
        if (rows.Count is not (0 or 4)) throw new InvalidDataException("The original Track Marks list is incomplete.");
        return rows;
    }

    private static void ReadPack(SceneAssets assets, Dictionary<SurveyorNativeKuid, InstalledSignals98.Entry> entries,
        string path, int? meshOffset, bool markers = false)
    {
        if (!File.Exists(path)) return;
        using var source = File.OpenRead(path);
        using var gzip = new GZipStream(source, CompressionMode.Decompress);
        var document = JsonNode.Parse(gzip)!.AsObject();
        if (document["schema"]!.GetValue<string>() != "trainzlab-shared-track-objects/1")
            throw new InvalidDataException("Invalid installed Track Objects catalogue.");
        var checkedMeshes = new Dictionary<int,string>();
        foreach (var x in document["entries"]!.AsArray())
        {
            var node = x!.AsObject();
            string wire = node["kuid"]!.GetValue<string>();
            string name = node["name"]!.GetValue<string>();
            byte[] record = Convert.FromBase64String(node["record"]!.GetValue<string>());
            var doc = SurveyorTrackside97.Wrap(record);
            var row = doc.Records.Single();
            var bytes = doc.Encode();
            if (SurveyorTrackside97.Wire(row.Asset) != wire ||
                SurveyorTrackside97.IsMark(row.Asset) != markers ||
                !SurveyorTrackside97.TryLayout(bytes, row, out var layout) ||
                !SurveyorTrackside97.TryPose(bytes, row, out _, out _, out uint r1, out uint r2, out _) ||
                r1 != 0 || r2 != 0)
                throw new InvalidDataException("Invalid installed Track Object record " + wire);
            float offset = node["offset"]!.GetValue<float>();
            if (!float.IsFinite(offset))
                throw new InvalidDataException("Invalid installed Track Object offset " + wire);
            int[] meshes = node["meshIds"]!.AsArray().Select(value =>
            {
                int index = value!.GetValue<int>();
                if (index >= 0) return index;
                if (meshOffset is not int start)
                    throw new InvalidDataException("No additional Track Object geometry for " + wire);
                return checked(start + ~index);
            }).ToArray();
            var hashes = node["meshGeometrySha256"]!.AsArray();
            if (meshes.Length == 0 || hashes.Count != meshes.Length)
                throw new InvalidDataException("Missing installed Track Object geometry " + wire);
            for (int part = 0; part < meshes.Length; part++)
            {
                int id = meshes[part];
                if ((uint)id >= (uint)assets.Meshes.Count)
                    throw new InvalidDataException("Invalid installed Track Object mesh " + wire);
                if (!checkedMeshes.TryGetValue(id, out string? digest))
                {
                    using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var mesh = assets.Meshes[id];
                    sha.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
                    sha.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
                    digest = Convert.ToHexString(sha.GetHashAndReset());
                    checkedMeshes.Add(id, digest);
                }
                if (!digest.Equals(hashes[part]!.GetValue<string>(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Track Object geometry differs for " + wire);
            }
            var template = new SurveyorTracksideTemplate97(row.Asset, row.Tag, name, markers,
                record, SurveyorTrackside97.Relative(layout, row))
            {
                InstalledOffset98 = offset, InstalledMeshes98 = meshes
            };
            var scripts = node["scripts"]!.AsArray().Select(script => script!.AsObject()).ToArray();
            var attachment = node["attachment"]!.AsObject();
            string[] files = node["meshFiles"]!.AsArray().Select(value => value!.GetValue<string>()).ToArray();
            if (files.Length != meshes.Length || files.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Invalid authored Track Object mesh names for " + wire);
            entries.Add(row.Asset, new(template, attachment, scripts)
            {
                Speedboard98 = node["speedboard"]?.AsObject(), MeshFiles98 = files
            });
        }
    }

    internal static IReadOnlyList<SurveyorTracksideTemplate97> Picker(SceneAssets assets, string package)
    {
        var shared = Read(assets);
        var result = new List<SurveyorTracksideTemplate97>();
        if (assets.MapId == NativeRouteContent111.NewRoute97f1)
            result.AddRange(InstalledSignals98.Read(package).Values.Where(row => !shared.ContainsKey(row.Template.Key))
                .Select(row => row.Template));
        result.AddRange(shared.Values.Select(row => row.Template));
        result.AddRange(ReadMarkers(assets).Values.Select(row => row.Template));
        return result;
    }
}
#endif
