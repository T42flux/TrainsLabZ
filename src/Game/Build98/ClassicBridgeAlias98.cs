using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    // A metadata-only alias has a TLCM header with zero mesh and name rows.
    // It retains the ordinary portable package member shape.
    internal static ReadOnlySpan<byte> EmptyBridgeAliasMeshBank98 =>
        [0x54, 0x4c, 0x43, 0x4d, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    private static bool TryLoadClassicBridgeAlias98(JsonElement row, string root, string folder,
        string? assets, SurveyorNativeKuid key, string name, string wire, List<MeshData> meshes,
        Dictionary<string, SplineAssetInfo> splines, bool packagePreview)
    {
        var spline = row.GetProperty("spline");
        if (!spline.TryGetProperty("bridge", out var bridge) || !bridge.TryGetProperty("alias", out _))
            return false;

        var owner = ReadLocalBridgeOwner98(spline, root, key, name);
        if (assets is null || owner.Alias is not { } alias)
            throw new InvalidDataException("Classic bridge aliases require the installed stock spline catalogue.");
        if (spline.GetProperty("class").GetString() != "bridge" ||
            spline.GetProperty("roles").EnumerateObject().Any() ||
            row.GetProperty("materials").GetArrayLength() != 0)
            throw new InvalidDataException("Prepared Classic bridge alias contains replacement converted geometry.");
        string emptyBank = Path.Combine(folder, "meshes.bin");
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(emptyBank);
        using (var input = File.OpenRead(emptyBank))
        {
            Span<byte> header = stackalloc byte[16];
            if (input.Length != header.Length)
                throw new InvalidDataException("Prepared Classic bridge alias has an invalid mesh header.");
            input.ReadExactly(header);
            if (!header.SequenceEqual(EmptyBridgeAliasMeshBank98))
                throw new InvalidDataException("Prepared Classic bridge alias has an invalid mesh header.");
        }

        string original = PortablePath98(root, PortableOriginalFolder98(key));
        ClassicSourceGroundTextures98.RawBridge.RequireAliasMembers(owner, OriginalMembers(original));
        string aliasWire = LocalBridgeDefinition98.Wire(alias);
        string catalog = Path.Combine(assets, "catalog", "spline_assets.json");
        using var providerStream = File.OpenRead(catalog);
        if (providerStream.Length > 16 * 1024 * 1024)
            throw new InvalidDataException("Stock spline catalogue exceeds its Classic alias limit.");
        using var providerDocument = JsonDocument.Parse(providerStream);
        if (!providerDocument.RootElement.TryGetProperty(aliasWire, out var provider) ||
            provider.GetProperty("class").GetString() != "bridge" ||
            provider.GetProperty("configSummary").GetProperty("kind").GetString() != "bridge")
            throw new InvalidDataException("Classic bridge alias has no exact installed stock bridge geometry: " + alias);
        var stockParts = provider.GetProperty("meshes").EnumerateArray().Select(mesh => new SplineAssetMeshInfo
        {
            MeshId = mesh.GetProperty("meshId").GetInt32(),
            File = mesh.GetProperty("file").GetString()!,
            LengthM = mesh.GetProperty("lengthM").GetSingle(),
        }).ToArray();
        if (stockParts.Any(part => part.MeshId < 0 || !float.IsFinite(part.LengthM) || part.LengthM < 0f) ||
            stockParts.Select(part => part.MeshId).Distinct().Count() != stockParts.Length)
            throw new InvalidDataException("Classic bridge alias points at invalid stock bridge geometry: " + alias);
        if (!packagePreview && (!splines.TryGetValue(aliasWire, out var live) || live.LocalBridge98 is not null ||
            stockParts.Any(part => (uint)part.MeshId >= (uint)meshes.Count ||
                !live.Meshes.Any(mesh => mesh.MeshId == part.MeshId && mesh.File == part.File))))
            throw new InvalidDataException("Classic bridge alias stock geometry disagrees with the scene: " + alias);

        var files = stockParts.Select(mesh => mesh.File).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(path => path, _ => Array.Empty<byte>(), StringComparer.OrdinalIgnoreCase);
        var roles = new Dictionary<string, List<SplineAssetMeshInfo>>(StringComparer.Ordinal);
        string body = owner.Body ?? provider.GetProperty("configSummary").GetProperty("asset-filename").GetString() ??
            throw new InvalidDataException("Classic bridge alias source has no authored default body.");
        Bind("body", body);
        Bind("initiator", owner.Initiator);
        Bind("terminator", owner.Terminator);

        splines.Add(wire, new()
        {
            Kuid = wire, Username = name, Class = "bridge", Spline = false, SegmentLengthM = owner.Length,
            Roles = roles, Meshes = roles.Values.SelectMany(role => role).DistinctBy(mesh => mesh.MeshId).ToList(),
            SourceType = owner.Type,
            Upright = owner.Upright, Silent = owner.Silent, GroundedOffsetM = owner.Grounded,
            IsTrack97f11 = owner.Bridge.IsTrack, IsRoadSnap98 = owner.Bridge.IsRoad, IsTunnelSnap98 = owner.Bridge.IsTunnel,
            LocalBridge98 = owner.Bridge, BridgeLaneDirections98 = ReadBridgeLaneDirections98(bridge),
        });
        return true;

        void Bind(string role, string? reference)
        {
            if (reference is null) return;
            string path = ClassicStaticIm98.ResolveMember(files,
                ClassicSourceGroundTextures98.ResolveRelative(reference, ""), "bridge alias " + role);
            var parts = stockParts.Where(part => part.File.Equals(path, StringComparison.OrdinalIgnoreCase)).ToList();
            roles.Add(role, parts);
        }
    }

    private static IEnumerable<string> OriginalMembers(string root)
    {
        var directories = new Stack<string>();
        directories.Push(root);
        while (directories.TryPop(out string? directory))
        {
            TrainzLab.Engine.UserSessionRegistry93.NoLinks(directory);
            foreach (string path in Directory.EnumerateFileSystemEntries(directory))
            {
                TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
                if (Directory.Exists(path)) directories.Push(path);
                else yield return Path.GetRelativePath(root, path).Replace('\\', '/');
            }
        }
    }
}
