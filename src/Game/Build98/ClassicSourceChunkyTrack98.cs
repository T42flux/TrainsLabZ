using System.Buffers.Binary;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal sealed record ChunkySource98(float[] Profile, string Atlas, string? NormalAtlas);

    internal static ChunkySource98? ReadChunkySource98(Dictionary<string, object> config,
        string configName, byte[] bytes, string splineClass, bool modern)
    {
        int bump = RawSpline.Integer(config, "bumpmap");
        if (bump is not (0 or 1))
            throw new InvalidDataException("Classic ChunkyTrack bumpmap must be 0 or 1.");
        if (!config.ContainsKey("chunky_mesh") && !config.ContainsKey("chunky_info"))
        {
            if (bump != 0) throw new InvalidDataException("Classic bumpmap requires a generated ChunkyTrack profile.");
            return null;
        }
        if (splineClass != "rail" || modern || !config.TryGetValue("chunky_info", out var raw))
            throw new InvalidDataException("Classic ChunkyTrack requires a legacy rail profile and its source atlas.");
        string leaf = RawSpline.Reference(config, "chunky_mesh") ??
            throw new InvalidDataException("Classic ChunkyTrack requires its authored atlas name.");
        string atlas = leaf + "/" + leaf[(leaf.LastIndexOf('/') + 1)..] + ".texture";
        float[] profile;
        if (configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
        {
            var field = new SurveyorNativeConfig(bytes).Fields.Single(row =>
                row.Name.Equals("chunky_info", StringComparison.OrdinalIgnoreCase));
            if (field.Kind != 2 || field.Value.Length != 7 * sizeof(float))
                throw new InvalidDataException("Classic ChunkyTrack needs seven authored binary32 profile words.");
            profile = new float[7];
            for (int index = 0; index < profile.Length; index++)
                profile[index] = BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(index * sizeof(float)));
        }
        else
        {
            if (raw is not string text)
                throw new InvalidDataException("Classic ChunkyTrack needs seven comma-separated profile numbers.");
            string[] words = text.Split(',', 8, StringSplitOptions.TrimEntries);
            if (words.Length != 7)
                throw new InvalidDataException("Classic ChunkyTrack needs seven comma-separated profile numbers.");
            profile = words.Select(word => RawSpline.Number(word, "chunky_info")).ToArray();
        }
        float width = profile[1] + profile[1];
        float rise = profile[3] - profile[0], run = profile[1] - profile[2];
        if (profile.Any(word => !float.IsFinite(word)) || width == 0 || !float.IsFinite(width) ||
            !float.IsFinite(rise * rise + run * run) || !float.IsFinite(profile[2] * profile[2]) ||
            !float.IsFinite(profile[2] / width))
            throw new InvalidDataException("Classic ChunkyTrack profile cannot produce finite authored section vertices.");
        string? normal = bump == 1 ? SourcePath(atlas[..^".texture".Length] + "_bump.texture") : null;
        return new(profile, SourcePath(atlas), normal);
    }

    internal static (string Member, string SourceMember, byte[] Bytes) PrepareChunkyAtlas98(string atlas,
        Dictionary<string, byte[]> members, CancellationToken cancellation, bool normalMap = false,
        bool requireBlendHint = false)
    {
        string path = members.ContainsKey(atlas) ? atlas : atlas + ".txt";
        string member = members.Keys.FirstOrDefault(name => name.Equals(path, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Missing authored Classic ChunkyTrack atlas: " + atlas);
        var image = ReadTexture(members, member, cancellation, normalMap: normalMap);
        if (requireBlendHint && !string.Equals(image.AuthoredAlphaHint, "semitransparent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Generated Classic bump rails require the authored semitransparent atlas mode.");
        byte[] png = EncodePng(image);
        return ("textures/" + Hash(png) + ".png", member, png);
    }

    internal static SourceChunkyTrackProfile ReadPackagedChunky98(string originalFolder, SurveyorNativeKuid key,
        JsonElement row, JsonElement materialRows, List<MaterialData> materials, int materialOffset)
    {
        if (row.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Invalid Classic ChunkyTrack material and source record.");
        string configName = row.GetProperty("config").GetString() ?? "";
        if (!IsConfig(configName)) throw new InvalidDataException("Invalid Classic ChunkyTrack config member.");
        string configPath = Path.Combine(originalFolder, configName);
        UserSessionRegistry93.NoLinks(configPath);
        byte[] bytes;
        using (var input = File.OpenRead(configPath))
            bytes = ReadBounded(input, MiB, CancellationToken.None);
        if (Hash(bytes) != row.GetProperty("configSha256").GetString())
            throw new InvalidDataException("Original Classic ChunkyTrack config differs from its prepared receipt.");
        var source = RawSpline.ReadOwner(configName, bytes, key);
        if (source.Chunky is not { } chunky)
            throw new InvalidDataException("Original Classic ChunkyTrack config has no generated profile.");
        bool bumped = chunky.NormalAtlas is not null;
        if (row.EnumerateObject().Count() != (bumped ? 7 : 5))
            throw new InvalidDataException("Classic ChunkyTrack must preserve its original diffuse and normal bindings.");
        VerifyAtlas("atlas", chunky.Atlas);
        if (chunky.NormalAtlas is { } normal) VerifyAtlas("normalAtlas", normal);

        void VerifyAtlas(string field, string expected)
        {
            string member = row.GetProperty(field).GetString() ?? "";
            if (!member.Equals(expected, StringComparison.OrdinalIgnoreCase) &&
                !member.Equals(expected + ".txt", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic ChunkyTrack atlas differs from its authored binding.");
            string atlas = Path.Combine(originalFolder, member.Replace('/', Path.DirectorySeparatorChar));
            UserSessionRegistry93.NoLinks(atlas);
            if (!File.Exists(atlas)) throw new InvalidDataException("Original Classic ChunkyTrack atlas is absent.");
        }
        int ballast = row.GetProperty("ballastMaterialId").GetInt32(), rail = row.GetProperty("railMaterialId").GetInt32();
        if ((uint)ballast >= (uint)materials.Count || (uint)rail >= (uint)materials.Count || ballast == rail ||
            materials[ballast].Texture != materials[rail].Texture ||
            !Neutral(ballast) || !Neutral(rail))
            throw new InvalidDataException("Classic ChunkyTrack needs distinct neutral ballast and rail materials from one authored atlas.");
        return new(source.Length, chunky.Profile, checked(materialOffset + ballast), checked(materialOffset + rail))
        {
            BallastNormal98 = bumped ? row.GetProperty("normalTexture").GetString()
                ?? throw new InvalidDataException("Classic ChunkyTrack is missing its normal map texture.") : null,
        };

        bool Neutral(int id)
        {
            var material = materials[id];
            return material.BaseColor == Vector4.One && !material.DoubleSided &&
                !materialRows[id].TryGetProperty("classicFinish", out _) &&
                !materialRows[id].TryGetProperty("classicLighting", out _) &&
                !materialRows[id].TryGetProperty("unlitAlphaSurface", out _);
        }
    }
}
