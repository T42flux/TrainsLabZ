using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record StockBumpSurface98(Texture Normal, Texture? Gloss, StockBumpMaterials98 Owner,
    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive, float Reflection)
{
    internal Texture? PullmanParameters98 { get; init; }

    internal void Bind(Shader shader, Vector3 ambientLight, Vector3 diffuseLight)
    {
        shader.SetInt("uBumpMode98", Gloss is null ? 1 : 2);
        shader.SetVector3("uBumpAmbient98", ambientLight * Ambient + Emissive * .5f);
        shader.SetVector3("uBumpDiffuse98", diffuseLight * Diffuse);
        shader.SetVector3("uBumpSpecular98", Specular);
        shader.SetFloat("uBumpReflection98", Reflection);
        Normal.Bind(TextureUnit.Texture5);
        Gloss?.Bind(TextureUnit.Texture6);
        Owner.BindLookup();
    }
}

/// <summary>The source-authenticated tangent, normal-map and lookup inputs for stock parts.</summary>
internal sealed class StockBumpMaterials98 : IDisposable
{
    private sealed record Part(int TangentOffset, TextureImage Normal, TextureImage? Gloss,
        Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive, float Reflection)
    {
        internal ReadOnlyMemory<byte> PreparedTangents { get; init; }
        internal TextureImage? PullmanParameters98 { get; init; }
    }

    private readonly Dictionary<int, Part> _meshes = new();
    private readonly Dictionary<int, Part> _materials = new();
    private readonly byte[] _tangents;
    private readonly byte[] _lookup;
    private int _lookupTexture;

    private StockBumpMaterials98(byte[] tangents, byte[] lookup)
    {
        _tangents = tangents;
        _lookup = lookup;
    }

    private static bool HasDigest(ReadOnlySpan<byte> data, string? expected) =>
        Convert.ToHexString(SHA256.HashData(data)).Equals(expected, StringComparison.OrdinalIgnoreCase);

    internal static StockBumpMaterials98? Load(string assetsDir, IReadOnlyList<MeshData> meshes,
        IReadOnlyList<PreparedLocalVehicle98>? prepared = null) => LoadWorld98(assetsDir, meshes, prepared, []);

    internal static StockBumpMaterials98? LoadWorld98(string assetsDir, IReadOnlyList<MeshData> meshes,
        IReadOnlyList<PreparedLocalVehicle98>? prepared, IReadOnlyCollection<PreparedVehicleBumpPart98> placed)
    {
        string root = Path.Combine(assetsDir, "catalog");
        string dir = Path.Combine(root, "bump-materials98");
        string path = Path.Combine(dir, "manifest.json");
        bool sharedLookup = false;
        if (!File.Exists(path))
        {
            if (AssetLoader.BuiltInSurveyorInstallation98(assetsDir) is { } installation)
            {
                string shared = Path.Combine(installation, "catalog", "bump-materials98");
                string sharedManifest = Path.Combine(shared, "manifest.json");
                if (File.Exists(sharedManifest))
                {
                    UserSessionRegistry93.NoLinks(assetsDir);
                    dir = shared;
                    path = sharedManifest;
                    sharedLookup = true;
                }
            }
            if (!sharedLookup)
            {
                if (placed.Count != 0 || prepared?.Any(vehicle => vehicle.BumpParts98.Length > 0) == true)
                    throw new InvalidDataException("Prepared authored bump surfaces require the original specular lookup.");
                return null;
            }
        }
        using var document = JsonDocument.Parse(sharedLookup
            ? PreparedLocalVehicleStore98.Read(path, 1024 * 1024)
            : File.ReadAllBytes(path));
        var manifest = document.RootElement;
        if (manifest.GetProperty("schema").GetString() != "trainzlab-original-bump-materials/1" ||
            !BitConverter.IsLittleEndian)
            throw new InvalidDataException("Unsupported source bump catalogue.");
        const int lookupSize = 512;
        string lookupPath = Path.Combine(dir, "specpow16.bin");
        byte[] lookup = sharedLookup ? PreparedLocalVehicleStore98.Read(lookupPath, lookupSize) : File.ReadAllBytes(lookupPath);
        byte[] tangents = sharedLookup ? [] : File.ReadAllBytes(Path.Combine(dir, "tangents.bin"));
        if ((!sharedLookup && !HasDigest(tangents, manifest.GetProperty("tangentStreamSha256").GetString())) ||
            lookup.Length != lookupSize || !HasDigest(lookup, manifest.GetProperty("specPow16Sha256").GetString()))
            throw new InvalidDataException("Source bump stream or power lookup identity differs.");
        var result = new StockBumpMaterials98(tangents, lookup);
        var maps = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        // Stock mesh IDs and tangents are local to the catalogue that declared them.
        IEnumerable<JsonElement> stockParts = sharedLookup ? [] : manifest.GetProperty("parts").EnumerateArray();
        foreach (var row in stockParts)
        {
            int meshId = row.GetProperty("meshId").GetInt32();
            var mesh = meshes[meshId];
            if (mesh.Name != row.GetProperty("mesh").GetString())
                throw new InvalidDataException("Source bump mesh identity differs: " + meshId);
            using var geometry = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            geometry.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
            geometry.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
            if (!Convert.ToHexString(geometry.GetHashAndReset()).Equals(
                    row.GetProperty("meshGeometrySha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Source bump vertex/index stream differs: " + mesh.Name);
            int offset = row.GetProperty("tangentByteOffset").GetInt32();
            int count = row.GetProperty("tangentCount").GetInt32();
            if (mesh.Vertices.Length != checked(count * MeshData.VertexStrideFloats) ||
                !HasDigest(tangents.AsSpan(offset, checked(count * 12)), row.GetProperty("tangentsSha256").GetString()))
                throw new InvalidDataException("Source bump tangent identity differs: " + mesh.Name);
            TextureImage? normal = null;
            TextureImage? gloss = null;
            float amount = 0f;
            foreach (var binding in row.GetProperty("textures").EnumerateArray())
            {
                string relative = binding.GetProperty("runtimePath").GetString()!;
                if (!maps.TryGetValue(relative, out var image))
                {
                    image = new TextureImage
                    {
                        Path = relative, Width = binding.GetProperty("width").GetInt32(),
                        Height = binding.GetProperty("height").GetInt32(), Rgba = Array.Empty<byte>(),
                        SourcePngPath922 = Path.Combine(root, relative),
                        SourcePngSha256922 = binding.GetProperty("pngSha256").GetString(),
                    };
                    image.ReleaseReconstructiblePixels922();
                    maps.Add(relative, image);
                }
                if (binding.GetProperty("type").GetInt32() == 8)
                    normal = image;
                else
                {
                    gloss = image;
                    amount = binding.GetProperty("exactAmount").GetSingle();
                }
            }
            var terms = row.GetProperty("terms");
            var part = new Part(offset, normal ?? throw new InvalidDataException("Missing authored bump map."),
                gloss, Color(terms,"ambient"), Color(terms,"diffuse"), Color(terms,"specular"),
                Color(terms,"emissive"), amount);
            result._meshes.Add(meshId, part);
            if (!result._materials.TryAdd(mesh.MaterialId, part))
            {
                var shared = result._materials[mesh.MaterialId] with { TangentOffset = offset };
                if (shared != part)
                    throw new InvalidDataException("Ambiguous authored bump material identity: " + mesh.Name);
            }
        }
        foreach (var source in (prepared ?? []).SelectMany(vehicle => vehicle.BumpParts98).Concat(placed))
        {
            if ((uint)source.MeshId >= (uint)meshes.Count)
                throw new InvalidDataException("The prepared bump mesh is missing.");
            var mesh = meshes[source.MeshId];
            int count = mesh.Vertices.Length / MeshData.VertexStrideFloats;
            if (count == 0 || checked(count * 12) != source.Tangents.Length)
                throw new InvalidDataException("The prepared bump tangent stream differs from its mesh.");
            var part = new Part(0, source.Normal, null, source.Ambient, source.Diffuse, source.Specular, source.Emissive, 0)
                { PreparedTangents = source.Tangents, PullmanParameters98 = source.PullmanParameters98 };
            if (!result._meshes.TryAdd(source.MeshId, part))
                throw new InvalidDataException("Duplicate prepared bump mesh.");
            if (!result._materials.TryAdd(mesh.MaterialId, part))
            {
                var shared = result._materials[mesh.MaterialId] with { PreparedTangents = source.Tangents };
                if (shared != part)
                    throw new InvalidDataException("Conflicting parameters for a shared prepared bump material.");
            }
        }
        // Scene material uniforms are shared. Refuse an unverified use of an
        // admitted material rather than drawing it with a disabled tangent attribute.
        for (int meshId = 0; meshId < meshes.Count; meshId++)
            if (result._materials.ContainsKey(meshes[meshId].MaterialId) && !result._meshes.ContainsKey(meshId))
                throw new InvalidDataException("Unbound source bump mesh: " + meshes[meshId].Name);
        return result;
    }

    private static Vector3 Color(JsonElement terms, string key)
    {
        var c = terms.GetProperty(key);
        return new(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
    }

    internal StockBumpSurface98 ResolveExternalSpline98(Texture normal, JsonElement terms)
        => new(normal, null, this, Color(terms, "ambient"), Color(terms, "diffuse"),
            Color(terms, "specular"), Color(terms, "emissive"), 0f);

    internal StockBumpSurface98 ResolveGeneratedBallast98(Texture normal)
        => new(normal, null, this, Vector3.One, Vector3.One, Vector3.Zero, Vector3.Zero, 0);

    internal StockBumpSurface98? Resolve(int materialId, Func<TextureImage, Texture> upload)
    {
        if (!_materials.TryGetValue(materialId, out var part)) return null;
        // 0x2debb8 disables the environment pass at 1/255 or below. Authored
        // stock uses the default age zero, so reflectAge is the MATL amount.
        Texture? gloss = part.Gloss is { } map && part.Reflection > 1f / 255f ? upload(map) : null;
        return new StockBumpSurface98(upload(part.Normal), gloss, this, part.Ambient, part.Diffuse,
            part.Specular, part.Emissive, part.Reflection)
            { PullmanParameters98 = part.PullmanParameters98 is { } parameters ? upload(parameters) : null };
    }

    internal InstancedMesh? CreateInstancedScenery98(int meshId, MeshData mesh, int capacity, bool stream)
        => _meshes.TryGetValue(meshId, out var part)
            ? InstancedMesh.CreateBumpScenery98(Interleave(mesh, part), mesh.Indices, capacity, stream) : null;

    internal Mesh? CreateMesh(int meshId, MeshData mesh) => _meshes.TryGetValue(meshId, out var part)
        ? Mesh.CreateAttributed(Interleave(mesh, part), mesh.Indices, MeshData.VertexStrideFloats + 3, PrimitiveType.Triangles,
            new VertexAttribute(0,3,0), new VertexAttribute(1,3,3), new VertexAttribute(3,2,6),
            new VertexAttribute(9,3,MeshData.VertexStrideFloats)) : null;

    private float[] Interleave(MeshData mesh, Part part)
    {
        const int originalStride = MeshData.VertexStrideFloats;
        const int stride = originalStride + 3;
        int count = mesh.Vertices.Length / originalStride;
        float[] vertices = new float[checked(count * stride)];
        ReadOnlySpan<byte> source = part.PreparedTangents.IsEmpty
            ? _tangents.AsSpan(part.TangentOffset, checked(count * 12)) : part.PreparedTangents.Span;
        var tangents = MemoryMarshal.Cast<byte, float>(source);
        for (int i = 0; i < count; i++)
        {
            mesh.Vertices.AsSpan(i * originalStride, originalStride).CopyTo(vertices.AsSpan(i * stride));
            tangents.Slice(i * 3, 3).CopyTo(vertices.AsSpan(i * stride + originalStride));
        }
        return vertices;
    }

    internal void BindLookup()
    {
        GL.ActiveTexture(TextureUnit.Texture7);
        if (_lookupTexture == 0)
        {
            _lookupTexture = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, _lookupTexture);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R8, _lookup.Length, 1,
                0, PixelFormat.Red, PixelType.UnsignedByte, _lookup);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        }
        else GL.BindTexture(TextureTarget.Texture2D, _lookupTexture);
    }

    public void Dispose()
    {
        if (_lookupTexture != 0) GL.DeleteTexture(_lookupTexture);
        _lookupTexture = 0;
    }
}
