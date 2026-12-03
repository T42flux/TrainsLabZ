using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawCrossingAnimation98
    {
        internal const string Field = "classicCrossingAnimation";
        internal sealed record Declaration(string Mesh, string Member, RawFixedTrack98.Track[]? LegacyTracks = null,
            RawLinkedCrossing98.Attachment? Attachment = null);

        internal static Declaration? Read(Dictionary<string, object> config)
        {
            if (!config.ContainsKey("mesh-table")) return ReadLegacy(config);
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> slots ||
                !slots.Values.OfType<Dictionary<string, object>>().Any(candidate => candidate.ContainsKey("anim")))
                return null;
            if (slots.Count != 1 || slots.GetValueOrDefault("default") is not Dictionary<string, object> slot ||
                slot.Keys.Any(field => field is not ("mesh" or "auto-create" or "anim" or "effects")) ||
                slot.GetValueOrDefault("auto-create", 1) is not (1 or "1") ||
                Text(slot, "mesh") is not { Length: > 0 } mesh || Text(slot, "anim") is not { Length: > 0 } animation)
                throw new InvalidDataException("Classic crossing needs one default mesh and its native mode-0 clip.");
            // ANG1 0x35f054 binds the native crossing mode to the owner's /anim.kin.
            string member = ResolveRelative(animation, "");
            if (!member.Equals("anim.kin", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic crossing requires its native mode-0 anim.kin.");
            return new(ResolveRelative(mesh, ""), member, Attachment: RawLinkedCrossing98.Read(slot));
        }

        internal static Declaration? ReadLegacy(Dictionary<string, object> config)
        {
            if (config.ContainsKey("mesh-table") || config.ContainsKey("attached-track") ||
                !config.ContainsKey("track") || !config.ContainsKey("road"))
                return null;
            if (Text(config, "mode0") is not { Length: > 0 } authored ||
                !string.Equals(authored, Text(config, "asset-filename"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic legacy crossing needs one mode-0 body and its matching model folder.");
            string mode = ResolveRelative(authored, "");
            if (mode.Contains('/'))
                throw new InvalidDataException("Classic legacy crossing needs a single mode-0 model folder.");

            // Original MOCompound binds road before rail, using numeric stock styles and adjoining span flags.
            return new(ResolveRelative(mode + "/" + mode + ".im", ""), ResolveRelative(mode + "/anim.kin", ""),
                [Slot("road"), Slot("track")]);

            RawFixedTrack98.Track Slot(string field)
            {
                if (!uint.TryParse(Convert.ToString(config[field], CultureInfo.InvariantCulture), NumberStyles.None,
                        CultureInfo.InvariantCulture, out uint content) || content == 0)
                    throw new InvalidDataException("Classic legacy crossing needs a numeric stock " + field + " style.");
                return new(new SurveyorNativeKuid(content, uint.MaxValue), ["a." + field + "0a", "a." + field + "0b"])
                {
                    Flags = RawFixedTrack98.AdjoiningCrossingFlags
                };
            }
        }

        internal static (string Sample, float Reference, float Maximum)? LegacyBell(RawScenerySound98.Declaration? sound)
        {
            if (sound is null) return null;
            if (sound.Groups is not [var group] || group.Name != "dayloop" ||
                group.Samples is not [var sample] || !sample.EndsWith(".wav", StringComparison.Ordinal) ||
                group.Parameters.Count != 3 || group.Parameters["sound"] is not JsonObject ||
                group.Parameters["repeat-delay"] is not JsonArray { Count: 1 } repeat || Number(repeat[0]) != 0 ||
                group.Parameters["distance"] is not JsonArray { Count: 2 } distance)
                throw new InvalidDataException("Classic legacy crossing needs one authored positional bell loop.");
            float reference = Number(distance[0]), maximum = Number(distance[1]);
            if (!float.IsFinite(reference) || !float.IsFinite(maximum) || reference <= 0 || maximum < reference)
                throw new InvalidDataException("Invalid Classic legacy crossing bell attenuation.");
            return (sample, reference, maximum);

            static float Number(JsonNode? node) => node is JsonValue value
                ? value.TryGetValue(out int whole) ? whole : value.TryGetValue(out float real) ? real : float.NaN
                : float.NaN;
        }

        internal static RawSceneryAnimation98.Binding Bind(Declaration definition, Dictionary<string, byte[]> files,
            IReadOnlyList<ClassicRigidImSkeleton98.Bone> bones, ClassicStaticIm98.Part[] geometry, int firstPart)
        {
            var binding = RawSceneryAnimation98.Bind(new(definition.Member, 1f), files, bones, geometry, firstPart,
                RequireSupportedRig);
            if (binding.Parts.Count != geometry.Length || binding.Parts.Values.Distinct().Count() != bones.Count)
                throw new InvalidDataException("Classic crossing geometry does not bind to its complete door rig.");
            return binding;
        }

        internal static void RequireSupportedRig(NativeKinAnimation clip)
        {
            RawSceneryAnimation98.RequireEventless(clip);
            if (clip.Bones.Count != 3 || clip.Bones[0].Parent != -1 || clip.Bones.Skip(1).Any(bone => bone.Parent != 0) ||
                clip.FrameCount is < 2 or > 4096 || !float.IsFinite(clip.Duration) || clip.Duration <= 0 ||
                Enumerable.Range(1, clip.FrameCount - 1).Any(frame => clip.Frame(frame, 0) != clip.Frame(0, 0)))
                throw new InvalidDataException("Classic crossing needs an eventless fixed base and its two attached door bones.");
        }
    }
}

#if TRAINZLAB_SURVEYOR_90S1
internal sealed record LegacyCrossingBell98(string Id, string Path, string Sha256, float Reference, float Maximum);

public static partial class AssetLoader
{
    private static LegacyCrossingBell98? ReadLegacyCrossingBell98(JsonElement asset, string root,
        SurveyorNativeKuid key, string config, byte[] bytes, Dictionary<string, object> fields)
    {
        var authored = ClassicSourceGroundTextures98.RawScenerySound98.Read(Path.GetFileName(config), bytes, fields);
        var bell = ClassicSourceGroundTextures98.RawCrossingAnimation98.LegacyBell(authored);
        var sound = ReadLocalScenerySound98(asset, root, key, ClassicSourceGroundTextures98.RawFixedTrack98.Crossing);
        if (bell is null && sound is null) return null;
        if (bell is not { } policy || sound is null || sound.Definition.GetProperty("missingSamples").GetArrayLength() != 0)
            throw new InvalidDataException("The local crossing bell differs from its original SoundScript.");

        var group = authored!.Groups.Single();
        var groups = sound.Definition.GetProperty("groups");
        var row = groups.GetProperty(group.Name);
        if (groups.EnumerateObject().Count() != 1 ||
            !row.GetProperty("samples").EnumerateArray().Select(sample => sample.GetString()).SequenceEqual(group.Samples) ||
            !JsonNode.DeepEquals(JsonNode.Parse(row.GetProperty("parameters").GetRawText()), group.Parameters))
            throw new InvalidDataException("The local crossing bell policy differs from its original SoundScript.");

        string expected = Path.GetFullPath(PortablePath98(root, PortableOriginalFolder98(key) + "/" + policy.Sample));
        var sources = sound.Samples.Where(item => item.Sample == policy.Sample).ToArray();
        if (sources.Length != 1 || !sources[0].Path.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The local crossing bell recording differs from its original member.");
        var source = sources[0];
        _ = PreparedLocalVehicleStore98.Read(source.Path, 16 * 1024 * 1024, source.Sha256);
        return new("local-crossing:" + key + ":" + source.Sha256, source.Path, source.Sha256,
            policy.Reference, policy.Maximum);
    }

    private static (DriverCompoundModels98.Part[] Parts, DriverCompoundModels98.CrossingAnimation Clip)
        ReadLocalCrossingAnimation98(JsonElement row, string root, SurveyorNativeKuid key,
            ClassicSourceGroundTextures98.RawCrossingAnimation98.Declaration definition, int firstMesh,
            IReadOnlyList<MeshData> meshes, LegacyCrossingBell98? bell)
    {
        string member = row.GetProperty("Member").GetString() ?? "";
        string digest = row.GetProperty("Sha256").GetString() ?? "";
        string expected = ClassicSourceGroundTextures98.SourcePath(definition.Member);
        if (!PortableMemberPath98(member) || !member.Equals(expected, StringComparison.OrdinalIgnoreCase) ||
            digest.Length != 64 || row.GetProperty("Rate").GetSingle() != 1f)
            throw new InvalidDataException("Invalid Classic crossing source clip declaration.");
        string path = PortablePath98(root, PortableOriginalFolder98(key) + "/" + member);
        UserSessionRegistry93.NoLinks(path);
        var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(path, ClassicStaticIm98.MaximumMemberBytes), digest);
        ClassicSourceGroundTextures98.RawCrossingAnimation98.RequireSupportedRig(clip);

        Matrix4 basePose = NativeVehicleAnimationModel.RenderActiveKinMatrix98(clip.Frame(0, 0));
        float[] baseMatrix = Matrix(basePose);
        var gates = Enumerable.Range(1, clip.Bones.Count - 1).ToDictionary(bone => clip.Bones[bone].Name,
            bone => Enumerable.Range(0, clip.FrameCount).Select(frame => Matrix(
                NativeVehicleAnimationModel.RenderActiveKinMatrix98(clip.Frame(frame, bone)) * basePose)).ToArray(),
            StringComparer.Ordinal);
        var parts = new DriverCompoundModels98.Part[meshes.Count];
        var usedBones = new HashSet<int>();
        foreach (var part in row.GetProperty("Parts").EnumerateObject())
        {
            if (!int.TryParse(part.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                (uint)index >= (uint)parts.Length || parts[index] is not null ||
                !part.Value.TryGetInt32(out int bone) || (uint)bone >= (uint)clip.Bones.Count)
                throw new InvalidDataException("Invalid imported crossing part binding.");
            usedBones.Add(bone);
            string name = clip.Bones[bone].Name;
            parts[index] = new(firstMesh + index, meshes[index].Name, name, false,
                bone == 0 ? baseMatrix : gates[name][0]);
        }
        if (parts.Any(part => part is null) || usedBones.Count != clip.Bones.Count)
            throw new InvalidDataException("Imported crossing does not own all parts of its authored door rig.");
        return (parts, new(clip.FramesPerSecond, baseMatrix, gates, clip.Duration)
        {
            LegacyAdjoining98 = definition.LegacyTracks is not null,
            LegacyBell98 = bell
        });

        static float[] Matrix(Matrix4 value) =>
            [value.M41, value.M42, value.M43, value.M11, value.M21, value.M31,
                value.M12, value.M22, value.M32, value.M13, value.M23, value.M33];
    }
}
#endif
