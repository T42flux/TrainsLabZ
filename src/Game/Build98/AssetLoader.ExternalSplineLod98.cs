using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Assets;

internal sealed record ExternalSplineLodNode98(string? Mesh, float? Distance, int? SeasonIndex,
    int? Subdivisions, ExternalSplineLodNode98? High, ExternalSplineLodNode98? Low);

internal sealed record ExternalSplineLodPart98(int MeshId, string SourceFile, float Length, string? RigidBone);

internal sealed record ExternalSplineLodMesh98(string RequestedLibrary, string ResolvedLibrary,
    string SourceSha256, JsonElement Config, ExternalSplineLodPart98[] Parts, uint[]? RigidPoseBits);

internal sealed record ExternalSplineLodTexture98(int Type, string Source, float Amount, string Path);

internal sealed record ExternalSplineLodBump98(int MeshId, int MaterialId, ExternalSplineLodTexture98[] Textures,
    JsonElement Terms, float[] Tangents);

internal sealed record ExternalSplineLodAsset98(string WireKuid, string BindingKuid, string Name,
    float ModuleLength, float? GroundOffset, ExternalSplineLodNode98 Tree,
    IReadOnlyDictionary<string, ExternalSplineLodMesh98> Leaves, IReadOnlyList<MeshData> Meshes,
    IReadOnlyList<MaterialData> Materials, IReadOnlyDictionary<int, ExternalSplineLodBump98> BumpMaterials,
    IReadOnlyDictionary<string, string> TextureFiles)
{
    internal bool IsLocalDistanceLod98 { get; init; }
    internal IReadOnlyDictionary<int, ClassicSceneryLighting98>? LocalLighting98 { get; init; }
    internal float? LegacyUnitDistance98 { get; init; }
    internal JsonElement SourceTrack { get; init; }
    internal JsonElement SeasonSelector { get; init; }
    internal JsonElement AttachedSplines { get; init; }
}

public static partial class AssetLoader
{
    // External route context must supply its pinned route and receipt. Stock styles keep their current loader.
    internal static IReadOnlyDictionary<string, ExternalSplineLodAsset98> LoadExternalSplineLod98(
        string directory, string route, string expectedTrackSha256, string receiptSha256)
    {
        using var receipt = JsonDocument.Parse(VerifiedBytes(Path.Combine(directory, "receipt.json"), receiptSha256));
        var index = receipt.RootElement;
        if (Text(index, "schema") != "trainzlab-external-spline-lod/1" || Text(index, "route") != route ||
            Text(index, "canonicalTrackSha256") != expectedTrackSha256)
            throw new InvalidDataException("External LOD catalogue belongs to a different route or source track.");

        var results = new Dictionary<string, ExternalSplineLodAsset98>(StringComparer.Ordinal);
        var textures = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in index.GetProperty("assets").EnumerateArray())
        {
            string wire = Text(entry, "wireKuid"), selected = Text(entry, "bindingKuid");
            string folder = selected.Replace(':', '-');
            if (folder.Length == 0 || folder.Any(ch => !char.IsAsciiDigit(ch) && ch != '-') ||
                Text(entry, "file") != folder + "/asset.json")
                throw new InvalidDataException("Unsafe external LOD asset locator.");
            string assetDirectory = Path.Combine(directory, folder);
            using var descriptor = JsonDocument.Parse(VerifiedBytes(Path.Combine(assetDirectory, "asset.json"),
                Text(entry, "descriptorSha256")));
            var data = descriptor.RootElement;
            if (Text(data, "schema") != "trainzlab-external-spline-lod-asset/1" || Text(data, "wireKuid") != wire ||
                Text(data, "bindingKuid") != selected)
                throw new InvalidDataException("External LOD binding differs from the route schema.");

            var (meshes, _) = LoadCatalogMeshes(assetDirectory, "meshes.bin", true);
            if (LoadedMeshDigest98(meshes, Path.Combine(assetDirectory, "meshes.bin")) != Text(data, "meshesSha256"))
                throw new InvalidDataException("External LOD mesh catalogue has changed.");
            var materials = ParseMaterials(data.GetProperty("materials"));
            foreach (var material in materials)
                if (material.Texture is not null)
                    VerifyTexture(material.Texture);
            if (meshes.Any(mesh => (uint)mesh.MaterialId >= (uint)materials.Count))
                throw new InvalidDataException("External LOD mesh has an unknown material.");

            var leaves = new Dictionary<string, ExternalSplineLodMesh98>(StringComparer.Ordinal);
            var authoredMeshes = data.GetProperty("sourceMeshes");
            foreach (var node in data.GetProperty("meshTable").EnumerateObject())
            {
                var mesh = node.Value;
                var config = mesh.GetProperty("config");
                string sourceFile = Text(config, "mesh");
                var source = authoredMeshes.GetProperty(sourceFile);
                uint[]? pose = null;
                string? rootName = null;
                if (source.TryGetProperty("rigidRoot", out var root))
                {
                    rootName = Text(root, "name");
                    pose = root.GetProperty("poseBits").EnumerateArray().Select(word => word.GetUInt32()).ToArray();
                    if (pose.Length != 7 || pose.Any(word => !float.IsFinite(BitConverter.UInt32BitsToSingle(word))))
                        throw new InvalidDataException("Invalid external LOD rigid pose.");
                }
                var parts = mesh.GetProperty("parts").EnumerateArray().Select(part =>
                {
                    int id = part.GetProperty("id").GetInt32();
                    string file = Text(part, "file");
                    string? bone = part.TryGetProperty("rigidBone", out var rigid) ? rigid.GetString() : null;
                    float length = part.GetProperty("length").GetSingle();
                    if ((uint)id >= (uint)meshes.Count || file != sourceFile || !float.IsFinite(length) ||
                        (bone is not null && bone != rootName))
                        throw new InvalidDataException("Invalid external LOD mesh part.");
                    return new ExternalSplineLodPart98(id, file, length, bone);
                }).ToArray();
                if (parts.Length == 0)
                    throw new InvalidDataException("External LOD leaf has no original mesh parts.");
                leaves.Add(node.Name, new(Text(mesh, "sourceKuid"), Text(mesh, "resolvedKuid"),
                    Text(source, "sha256"), config.Clone(), parts, pose));
            }

            byte[] tangentBytes = VerifiedBytes(Path.Combine(assetDirectory, "tangents.f32"), Text(data, "tangentsSha256"));
            int nextByte = 0;
            var bumps = new Dictionary<int, ExternalSplineLodBump98>();
            foreach (var bump in data.GetProperty("bumpMaterials").EnumerateArray())
            {
                int meshId = bump.GetProperty("meshId").GetInt32(), materialId = bump.GetProperty("materialId").GetInt32();
                int count = bump.GetProperty("tangentCount").GetInt32();
                if ((uint)meshId >= (uint)meshes.Count || materialId != meshes[meshId].MaterialId || count <= 0 ||
                    count != meshes[meshId].Vertices.Length / MeshData.VertexStrideFloats ||
                    bump.GetProperty("tangentByteOffset").GetInt32() != nextByte || 12L * count > tangentBytes.Length - nextByte)
                    throw new InvalidDataException("Invalid external LOD tangent extent.");
                var roles = bump.GetProperty("roles").EnumerateArray().Select(role => new ExternalSplineLodTexture98(
                    role.GetProperty("type").GetInt32(), Text(role, "source"), role.GetProperty("amount").GetSingle(),
                    VerifyTexture(Text(role, "texture")))).ToArray();
                if (roles.Length != 2 || !roles.Select(role => role.Type).OrderBy(type => type).SequenceEqual(new[] {1, 8}) ||
                    roles.Any(role => !float.IsFinite(role.Amount)))
                    throw new InvalidDataException("External LOD bump needs the authored diffuse and normal roles.");
                var tangents = new float[count * 3];
                for (int i = 0; i < tangents.Length; i++, nextByte += 4)
                {
                    tangents[i] = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(tangentBytes.AsSpan(nextByte, 4)));
                    if (!float.IsFinite(tangents[i]))
                        throw new InvalidDataException("Nonfinite external LOD vertex tangent.");
                }
                bumps.Add(meshId, new(meshId, materialId, roles, bump.GetProperty("terms").Clone(), tangents));
            }
            if (nextByte != tangentBytes.Length)
                throw new InvalidDataException("Unconsumed external LOD tangent bytes.");

            var track = data.GetProperty("track");
            float module = One(track, "mesh-length").GetSingle();
            float? offset = track.TryGetProperty("adjust-height-to-ground-offset", out _) ?
                One(track, "adjust-height-to-ground-offset").GetSingle() : null;
            if (!(module > 0) || !float.IsFinite(module) || (offset is float y && !float.IsFinite(y)))
                throw new InvalidDataException("Invalid external LOD track module.");
            results.Add(wire, new(wire, selected, Text(data, "name"), module, offset,
                ReadTree(track.GetProperty("track-lod-tree"), leaves), leaves, meshes, materials, bumps, textures)
            {
                SourceTrack = track.Clone(),
                SeasonSelector = data.TryGetProperty("seasonSelector", out var season) ? season.Clone() : default,
                AttachedSplines = data.TryGetProperty("attachedSplines", out var attached) ? attached.Clone() : default,
            });
        }
        return results;

        string VerifyTexture(string relative)
        {
            if (textures.TryGetValue(relative, out string? existing)) return existing;
            const string prefix = "addons/textures/";
            if (relative.Length != prefix.Length + 68 || !relative.StartsWith(prefix, StringComparison.Ordinal) ||
                !relative.EndsWith(".png", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid external LOD texture locator.");
            string digest = relative.Substring(prefix.Length, 64);
            if (!digest.All(Uri.IsHexDigit)) throw new InvalidDataException("Invalid external LOD texture digest.");
            string path = Path.Combine(directory, "textures", digest + ".png");
            _ = VerifiedBytes(path, digest);
            textures.Add(relative, path);
            return path;
        }
    }

    internal static TextureImage LoadExternalSplineLodTexture98(string path)
    {
        var source = AdmitTexture924(path, path);
        if (!source.Sha256.Equals(Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("External spline texture has changed after catalogue admission.");
        var image = new TextureImage { Path = path, Width = source.Width, Height = source.Height,
            HasAlpha = source.HasAlpha, Rgba = Array.Empty<byte>(), SourcePngPath922 = path,
            SourcePngSha256922 = source.Sha256 };
        image.ReleaseReconstructiblePixels922();
        return image;
    }

    private static ExternalSplineLodNode98 ReadTree(JsonElement node, IReadOnlyDictionary<string, ExternalSplineLodMesh98> leaves)
    {
        int fields = node.EnumerateObject().Count();
        if (fields == 0) return new(null, null, null, null, null, null);
        if (fields == 1 && node.TryGetProperty("mesh", out var leaf) && leaf.GetString() is string name && leaves.ContainsKey(name))
            return new(name, null, null, null, null, null);
        float? distance = node.TryGetProperty("lod-distance", out _) ? One(node, "lod-distance").GetSingle() : null;
        int? season = node.TryGetProperty("lod-season-index", out _) ? One(node, "lod-season-index").GetInt32() : null;
        int? subdivisions = node.TryGetProperty("subdivisions", out _) ? One(node, "subdivisions").GetInt32() : null;
        if (fields != 3 + (subdivisions.HasValue ? 1 : 0) || distance.HasValue == season.HasValue ||
            (distance is float d && (!float.IsFinite(d) || d < 0)) || season is < 0 || subdivisions is < 0)
            throw new InvalidDataException("Unsupported authored external track LOD branch.");
        return new(null, distance, season, subdivisions, ReadTree(node.GetProperty("high-detail"), leaves),
            ReadTree(node.GetProperty("low-detail"), leaves));
    }

    private static string Text(JsonElement data, string key) => data.GetProperty(key).GetString() ??
        throw new InvalidDataException("Missing external LOD text " + key);

    private static JsonElement One(JsonElement data, string key)
    {
        var list = data.GetProperty(key);
        return list.GetArrayLength() == 1 ? list[0] : throw new InvalidDataException("Invalid external LOD field " + key);
    }

    private static byte[] VerifiedBytes(string path, string digest)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("External spline LOD content has changed: " + Path.GetFileName(path));
        return bytes;
    }
}
