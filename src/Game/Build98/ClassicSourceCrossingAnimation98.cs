using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawCrossingAnimation98
    {
        internal const string Field = "classicCrossingAnimation";
        internal sealed record Declaration(string Mesh, string Member);

        internal static Declaration? Read(Dictionary<string, object> config)
        {
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> slots ||
                !slots.Values.OfType<Dictionary<string, object>>().Any(candidate => candidate.ContainsKey("anim")))
                return null;
            if (slots.Count != 1 || slots.GetValueOrDefault("default") is not Dictionary<string, object> slot ||
                slot.Keys.Any(field => field is not ("mesh" or "auto-create" or "anim")) ||
                slot.GetValueOrDefault("auto-create", 1) is not (1 or "1") ||
                Text(slot, "mesh") is not { Length: > 0 } mesh || Text(slot, "anim") is not { Length: > 0 } animation)
                throw new InvalidDataException("Classic crossing needs one unlinked default mesh and its native mode-0 clip.");
            // ANG1 0x35f054 binds the native crossing mode to the owner's /anim.kin.
            string member = ResolveRelative(animation, "");
            if (!member.Equals("anim.kin", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic crossing requires its native mode-0 anim.kin.");
            return new(ResolveRelative(mesh, ""), member);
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
public static partial class AssetLoader
{
    private static (DriverCompoundModels98.Part[] Parts, DriverCompoundModels98.CrossingAnimation Clip)
        ReadLocalCrossingAnimation98(JsonElement row, string root, SurveyorNativeKuid key,
            ClassicSourceGroundTextures98.RawCrossingAnimation98.Declaration definition, int firstMesh,
            IReadOnlyList<MeshData> meshes)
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
        return (parts, new(clip.FramesPerSecond, baseMatrix, gates, clip.Duration));

        static float[] Matrix(Matrix4 value) =>
            [value.M41, value.M42, value.M43, value.M11, value.M21, value.M31,
                value.M12, value.M22, value.M32, value.M13, value.M23, value.M33];
    }
}
#endif
