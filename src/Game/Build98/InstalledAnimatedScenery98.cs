#if TRAINZLAB_SURVEYOR_90S1
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class InstalledAnimatedScenery98
{
    private sealed record Part(int Mesh, byte[] Geometry, SurveyorSceneryPart97f11 Animation);
    private sealed record Asset(SurveyorNativeKuid Key, string Name, uint Rotation, Part[] Parts);
    private static readonly ConcurrentDictionary<string, Lazy<Asset[]>> Catalogues = new(StringComparer.Ordinal);

    internal static Dictionary<SurveyorNativeKuid, SurveyorS1Resource> Resolve(SceneAssets assets)
    {
        const string file = "surveyor-animated98.bin.gz";
        string root = Path.GetFullPath(assets.AssetsDir);
        string path = Path.Combine(root, "catalog", file);
        if (!File.Exists(path) && Directory.GetParent(Path.TrimEndingDirectorySeparator(root)) is
            { Name: "surveyor-contexts", Parent: { } installation })
            path = Path.Combine(installation.FullName, "catalog", file);
        var result = new Dictionary<SurveyorNativeKuid, SurveyorS1Resource>(assets.LocalAddons98.NightScenery98);
        Append(assets, result, path, 0);
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(root));
        bool alternate = parent is { Name: "surveyor-contexts", Parent: not null };
        string packageRoot = alternate ? parent!.Parent!.FullName : root;
        string ros = Path.Combine(packageRoot, "catalog", "surveyor-rosworth-scenery98",
            alternate ? "british.bin.gz" : "main.bin.gz");
        Append(assets, result, ros, assets.LocalAddons98.RosworthMeshOffset98);
        string shared = Path.Combine(packageRoot, "catalog", "surveyor-context-scenery98",
            alternate ? "british.bin.gz" : "main.bin.gz");
        Append(assets, result, shared, assets.LocalAddons98.ContextSceneryMeshOffset98);
        return result;
    }

    private static void Append(SceneAssets assets, Dictionary<SurveyorNativeKuid, SurveyorS1Resource> result,
        string path, int meshOffset)
    {
        if (!File.Exists(path)) return;
        foreach (var asset in Catalogues.GetOrAdd(path, p => new(() => Read(p))).Value)
        {
            var models = new (int MeshId, MeshData Mesh, Matrix4 Local)[asset.Parts.Length];
            var animation = new SurveyorSceneryPart97f11[asset.Parts.Length];
            for (int index = 0; index < asset.Parts.Length; index++)
            {
                var part = asset.Parts[index];
                int meshId = checked(part.Mesh + meshOffset);
                if ((uint)meshId >= (uint)assets.Meshes.Count)
                    throw new InvalidDataException("Installed scenery mesh index differs.");
                var mesh = assets.Meshes[meshId];
                using var geometry = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                geometry.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
                geometry.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
                if (!geometry.GetHashAndReset().AsSpan().SequenceEqual(part.Geometry))
                    throw new InvalidDataException("Stock animated scenery mesh bytes differ.");
                models[index] = (meshId, mesh, Matrix4.Identity);
                animation[index] = part.Animation;
            }
            var resource = SurveyorS1Resource.FromScenePrototype97(asset.Key, asset.Name, asset.Rotation,
                models, animation);
            resource.BindAnimatedParts97f11(animation, previewBindPose98: true);
            result.Add(asset.Key, resource);
        }
    }

    private static Asset[] Read(string path)
    {
        using var input = File.OpenRead(path);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        // The catalogue contains many individual four-byte transform words.
        // Read them from a bounded buffer while retaining the exact wire reader.
        using var decoded = new BufferedStream(gzip, 64 * 1024);
        using var reader = new BinaryReader(decoded);
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("ASA1"u8))
            throw new InvalidDataException("Invalid installed animated scenery format.");
        int count = ReadCount(reader, 64);
        var rows = new Asset[count];
        int remainingFrames = 100_000;
        for (int index = 0; index < count; index++)
        {
            int user = reader.ReadInt32();
            uint content = reader.ReadUInt32(), revision = reader.ReadUInt32();
            float rotation = reader.ReadSingle();
            string name = Encoding.UTF8.GetString(reader.ReadBytes(ReadCount(reader, 1024)));
            if (user is < -16777216 or > 16777215 || revision > 127 || !float.IsFinite(rotation) || rotation < 0)
                throw new InvalidDataException("Invalid installed animated scenery identity.");
            var key = new SurveyorNativeKuid(content, (unchecked((uint)user) & 0x1ffffff) | revision << 25);
            int partCount = ReadCount(reader, 128);
            var parts = new Part[partCount];
            for (int item = 0; item < partCount; item++)
            {
                int mesh = reader.ReadInt32();
                bool night = reader.ReadBoolean(), loop = reader.ReadBoolean();
                float rate = reader.ReadSingle();
                int frameCount = ReadCount(reader, 2048, allowEmpty: true);
                remainingFrames -= frameCount;
                byte[] geometry = reader.ReadBytes(32);
                if (remainingFrames < 0 || !float.IsFinite(rate) ||
                    frameCount > 0 && rate <= 0 || geometry.Length != 32)
                    throw new InvalidDataException("Invalid installed animated scenery playback.");
                Matrix4[]? frames = frameCount == 0 ? null : new Matrix4[frameCount];
                if (frames is not null)
                {
                    var values = new float[12];
                    for (int frame = 0; frame < frames.Length; frame++)
                    {
                        for (int field = 0; field < values.Length; field++)
                        {
                            float value = reader.ReadSingle();
                            if (!float.IsFinite(value)) throw new InvalidDataException("Invalid installed scenery pose.");
                            values[field] = value;
                        }
                        frames[frame] = Scene.CrossingFrame(values);
                    }
                }
                parts[item] = new(mesh, geometry, new(night, Matrix4.Identity, frames, rate, loop));
            }
            rows[index] = new(key, name, BitConverter.SingleToUInt32Bits(rotation), parts);
        }
        if (decoded.ReadByte() >= 0) throw new InvalidDataException("Unexpected installed animated scenery trailer.");
        return rows;
    }

    private static int ReadCount(BinaryReader reader, int maximum, bool allowEmpty = false)
    {
        int value = reader.ReadInt32();
        if (value < (allowEmpty ? 0 : 1) || value > maximum)
            throw new InvalidDataException("Installed animated scenery table is outside its supported size.");
        return value;
    }
}
#endif
