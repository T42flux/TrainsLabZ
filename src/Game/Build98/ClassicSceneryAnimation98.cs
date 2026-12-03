using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawSceneryAnimation98
    {
        internal sealed record Declaration(string Member, float Rate);
        internal sealed record Binding(string Member, string Sha256, float Rate, IReadOnlyDictionary<int, int> Parts);

        internal static Declaration? Legacy(Dictionary<string, object> config)
        {
            if (!config.TryGetValue("autoanimation", out var raw) || Number(raw) == 0) return null;
            // ANG1 0x5111b4 reads the legacy flag. A nonzero value takes anim.kin at rate 1.
            return new("anim.kin", 1);
        }

        internal static Declaration? Slot(Dictionary<string, object> mesh)
        {
            bool hasRate = mesh.TryGetValue("animation-loop-speed", out var raw);
            if (!hasRate && !mesh.ContainsKey("anim")) return null;
            // The mesh-table reader 0x17c418 stores the authored float in the slot.
            float rate = hasRate ? Number(raw!) : 0;
            if (rate == 0 || Text(mesh, "anim") is not { Length: > 0 } reference)
                throw new InvalidDataException("Classic scenery needs a KIN and a nonzero startup loop rate.");
            string member = ResolveRelative(reference, "");
            if (!member.EndsWith(".kin", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic scenery requires an authored KIN member.");
            return new(member, rate);
        }

        private static float Number(object raw)
        {
            float value = raw switch
            {
                int integer => integer,
                float number => number,
                string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) => number,
                _ => float.NaN
            };
            if (!float.IsFinite(value)) throw new InvalidDataException("Invalid Classic scenery animation number.");
            return value;
        }

        internal static Binding Bind(Declaration definition, Dictionary<string, byte[]> files,
            IReadOnlyList<ClassicRigidImSkeleton98.Bone> bones, ClassicStaticIm98.Part[] geometry, int firstPart,
            Action<NativeKinAnimation>? validate = null, bool allowIdentityAncestor = false)
        {
            string member = files.Keys.FirstOrDefault(path => path.Equals(definition.Member, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Missing Classic scenery animation member: " + definition.Member);
            var clip = NativeKinAnimation.Read(files[member]);
            RequireEventless(clip);
            validate?.Invoke(clip);
            bool sameHierarchy = bones.Count == clip.Bones.Count &&
                bones.Zip(clip.Bones).All(pair => pair.First.Name == pair.Second.Name && pair.First.Parent == pair.Second.Parent);
            if (!sameHierarchy && (!allowIdentityAncestor || !HasIdentityAncestor(bones, clip, geometry)))
                throw new InvalidDataException("Classic scenery IM and KIN skeletons do not match.");
            var parents = clip.Bones.Select((bone, ordinal) => (bone.Name, ordinal))
                .ToDictionary(bone => bone.Name, bone => bone.ordinal, StringComparer.Ordinal);
            var parts = new Dictionary<int, int>();
            for (int i = 0; i < geometry.Length; i++)
            {
                if (geometry[i].Parent is not { } parent) continue;
                if (!parents.TryGetValue(parent, out int bone))
                    throw new InvalidDataException("Classic scenery geometry parent is absent from its KIN: " + parent);
                parts.Add(firstPart + i, bone);
            }
            if (parts.Count == 0) throw new InvalidDataException("Classic scenery KIN has no bound rigid geometry.");
            return new(SourcePath(member), clip.Sha256, definition.Rate, parts);
        }

        internal static void RequireStaticRoot(IReadOnlyList<ClassicRigidImSkeleton98.Bone> bones,
            ClassicStaticIm98.Part[] geometry, IReadOnlyList<ClassicStaticIm98.Attachment> attachments, string member)
        {
            bool hasBinding = geometry.Any(part => part.Parent is not null);
            if (bones.Count == 0 && !hasBinding) return;
            // The native IM instance binds each named GEOM part to its skeleton (0x2c15e0).
            // An identity root leaves those parts in their authored mesh coordinates.
            if (bones.Count != 1 || bones[0].Rest != Matrix4.Identity || attachments.Count != 0 || !hasBinding ||
                geometry.Any(part => part.Parent is { } parent && parent != bones[0].Name))
                throw new InvalidDataException($"Classic IM {member}: Unsupported static GEOM skeleton binding.");
        }

        private static bool HasIdentityAncestor(IReadOnlyList<ClassicRigidImSkeleton98.Bone> bones,
            NativeKinAnimation clip, ClassicStaticIm98.Part[] geometry)
        {
            // The original skeleton modifier (0xa01824, 0xa0176c) binds an available bone by
            // its channel name even when other channels have no target in the scene group.
            if (bones.Count != 1 || clip.Bones.Count != 2 || clip.FrameCount < 2 ||
                clip.Bones[1].Parent != 0 || clip.Bones[1].Name != bones[0].Name ||
                !bones[0].Name.StartsWith("b.", StringComparison.Ordinal) ||
                geometry.Any(part => part.Parent is { } parent && parent != bones[0].Name))
                return false;
            var root = bones[0];
            var first = clip.Frame(0, 1);
            if (first.Translation != new Vector3(root.Translation[0], root.Translation[1], root.Translation[2]) ||
                !IsIdentity(first.Rotation) || !IsIdentity(Quaternion.Normalize(new Quaternion(
                    root.Quaternion[0], root.Quaternion[1], root.Quaternion[2], root.Quaternion[3]))))
                return false;
            for (int frame = 0; frame < clip.FrameCount; frame++)
            {
                var ancestor = clip.Frame(frame, 0);
                var active = clip.Frame(frame, 1);
                if (ancestor.Translation != Vector3.Zero || !IsIdentity(ancestor.Rotation) ||
                    !float.IsFinite(active.Translation.LengthSquared) || !float.IsFinite(active.Rotation.LengthSquared))
                    return false;
            }
            return true;
        }

        private static bool IsIdentity(Quaternion rotation) =>
            rotation.X == 0 && rotation.Y == 0 && rotation.Z == 0 && MathF.Abs(rotation.W) == 1;

        internal static void RequireEventless(NativeKinAnimation clip)
        {
            if (clip.Events.Count != 0)
                throw new InvalidDataException("Classic scenery KIN events require their own runtime receiver.");
        }
    }
}

internal sealed record ClassicSceneryBone98(ClassicSceneryRig98 Rig, int Bone)
{
    internal bool Moving => Rig.Moving;
    internal Matrix4 Pose(double elapsed) => Rig.Pose(Bone, elapsed);
}

internal sealed class ClassicSceneryRig98
{
    private readonly NativeKinAnimation clip;
    private readonly NativeAnimationState state;
    private readonly Matrix4[] poses;
    private float cachedPhase = -1;

    internal ClassicSceneryRig98(NativeKinAnimation clip, float rate)
    {
        this.clip = clip;
        poses = new Matrix4[clip.Bones.Count];
        state = new() { FrameCount = (uint)clip.FrameCount, Fps = clip.FramesPerSecond, Duration = clip.Duration };
        // ANG1 0x50b010 joins the loaded modifier, applies 0x500348, then starts the authored loop.
        state.SetFlag(1, true);
        state.SetFlag(2, rate < 0);
        state.SetRate(rate);
    }

    internal bool Moving => clip.FrameCount > 1 && state.Rate != 0;

    internal Matrix4 Pose(int bone, double elapsed)
    {
        double position = Moving ? elapsed * state.Rate / state.Duration : 0;
        float phase = (float)(position - Math.Floor(position));
        lock (poses)
        {
            if (cachedPhase != phase)
            {
                state.Phase = phase;
                if (clip.FrameCount > 1) state.Interpolate();
                for (int i = 0; i < poses.Length; i++)
                {
                    int parent = clip.Bones[i].Parent;
                    var local = NativeVehicleAnimationModel.RenderActiveKinMatrix98(clip.SampleUnbound(i, state));
                    poses[i] = parent < 0 ? local : local * poses[parent];
                }
                cachedPhase = phase;
            }
            return poses[bone];
        }
    }
}

public static partial class AssetLoader
{
#if TRAINZLAB_SURVEYOR_90S1
    private static Dictionary<int, ClassicSceneryBone98>? ReadLocalSceneryAnimation98(JsonElement row,
        string root, SurveyorNativeKuid key, int meshCount, HashSet<int>? night)
    {
        if (!row.TryGetProperty("classicSceneryAnimation", out var animations)) return null;
        if (animations.ValueKind != JsonValueKind.Array || animations.GetArrayLength() is < 1 ||
            animations.GetArrayLength() > meshCount)
            throw new InvalidDataException("Invalid imported scenery animation rows.");
        var result = new Dictionary<int, ClassicSceneryBone98>();
        foreach (var animation in animations.EnumerateArray())
        {
            string member = animation.GetProperty("Member").GetString() ?? "";
            string sha = animation.GetProperty("Sha256").GetString() ?? "";
            float rate = animation.GetProperty("Rate").GetSingle();
            var parts = animation.GetProperty("Parts");
            if (!PortableMemberPath98(member) || !member.EndsWith(".kin", StringComparison.OrdinalIgnoreCase) ||
                sha.Length != 64 || !float.IsFinite(rate) || rate == 0 || parts.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Invalid imported scenery animation member.");
            string path = PortablePath98(root, PortableOriginalFolder98(key) + "/" + member);
            UserSessionRegistry93.NoLinks(path);
            if (new FileInfo(path).Length > ClassicStaticIm98.MaximumMemberBytes)
                throw new InvalidDataException("Imported scenery animation member exceeds the portable size limit.");
            var clip = NativeKinAnimation.Read(File.ReadAllBytes(path), sha);
            ClassicSourceGroundTextures98.RawSceneryAnimation98.RequireEventless(clip);
            var rig = new ClassicSceneryRig98(clip, rate);
            bool bound = false;
            foreach (var part in parts.EnumerateObject())
            {
                if (!int.TryParse(part.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                    (uint)index >= (uint)meshCount || night?.Contains(index) == true ||
                    !part.Value.TryGetInt32(out int bone) || (uint)bone >= (uint)clip.Bones.Count ||
                    !result.TryAdd(index, new(rig, bone)))
                    throw new InvalidDataException("Invalid imported scenery animation part binding.");
                bound = true;
            }
            if (!bound) throw new InvalidDataException("Imported scenery animation has no parts.");
        }
        return result;
    }
#endif
}
