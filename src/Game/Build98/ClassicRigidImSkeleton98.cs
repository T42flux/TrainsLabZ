using System.Buffers.Binary;
using System.Text;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Classic SKEL100 and rigid GEOM parents for prepared truck mesh parts.</summary>
internal static class ClassicRigidImSkeleton98
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal sealed record Bone(string Name, int Parent, float[] Translation, float[] Quaternion, Matrix4 Rest)
    {
        internal object RestRow() => new
        {
            position = new[] { Rest.M41, Rest.M42, Rest.M43 },
            rotation = new[]
            {
                new[] { Rest.M11, Rest.M21, Rest.M31 },
                new[] { Rest.M12, Rest.M22, Rest.M32 },
                new[] { Rest.M13, Rest.M23, Rest.M33 },
            },
        };
    }

    internal sealed record Clip(float Distance, int Frames, string Sha256);

    internal static string Name(ReadOnlySpan<byte> bytes, string member)
    {
        if (bytes.Length is < 2 or > 256)
            throw Invalid(member, "Invalid rigid bogey bone name");
        // Classic IM and PM GEOM/SKEL use counted names. The authored extent
        // can be full or NUL-padded to its word boundary.
        int end = bytes.IndexOf((byte)0);
        if (end < 0) end = bytes.Length;
        if (end == 0 || bytes[end..].IndexOfAnyExcept((byte)0) >= 0)
            throw Invalid(member, "Invalid rigid bone name");
        return Utf8.GetString(bytes[..end]);
    }

    internal static void Read(ReadOnlyMemory<byte> body, string member, List<Bone> bones)
    {
        if (body.Length < 12 || Word(body.Span) != 100)
            throw Invalid(member, "Unsupported rigid SKEL version");
        var root = body[4..];
        ReadBone(TakeBone(ref root, member), member, -1, 0, bones, new(StringComparer.Ordinal));
        if (!root.IsEmpty) throw Invalid(member, "Unexpected trailing SKEL data");
    }

    private static void ReadBone(ReadOnlyMemory<byte> body, string member, int parent, int depth, List<Bone> bones,
        HashSet<string> names)
    {
        var data = body.Span;
        if (data.Length < 42 || Word(data) != 100 || depth >= 64 || bones.Count >= 4096)
            throw Invalid(member, "Invalid or oversized rigid SKEL bone");
        uint nameBytes = Word(data[4..]);
        if (nameBytes is < 2 or > 256 || nameBytes > data.Length - 40)
            throw Invalid(member, "Invalid rigid SKEL bone name extent");
        string name = Name(data.Slice(8, (int)nameBytes), member);
        if (!names.Add(name)) throw Invalid(member, "Repeated original SKEL bone " + name);
        int position = 8 + (int)nameBytes;
        var t = new float[3];
        var q = new float[4];
        for (int i = 0; i < t.Length; i++, position += 4) t[i] = Number(data[position..], member);
        for (int i = 0; i < q.Length; i++, position += 4) q[i] = Number(data[position..], member);
        var rotation = new Quaternion(q[0], q[1], q[2], q[3]);
        if (!float.IsFinite(rotation.LengthSquared) || rotation.LengthSquared <= 0)
            throw Invalid(member, "Invalid original SKEL quaternion");
        var matrix = Matrix4.CreateFromQuaternion(Quaternion.Normalize(rotation));
        matrix.Row3 = new(t[0], t[1], t[2], 1);
        if (parent >= 0) matrix *= bones[parent].Rest;
        int ordinal = bones.Count;
        bones.Add(new(name, parent, t, q, matrix));
        uint count = Word(data[position..]);
        var children = body[(position + 4)..];
        if (count > children.Length / 8) throw Invalid(member, "Invalid SKEL child count");
        for (uint i = 0; i < count; i++)
            ReadBone(TakeBone(ref children, member), member, ordinal, depth + 1, bones, names);
        if (!children.IsEmpty) throw Invalid(member, "Unexpected trailing SKEL bone data");
    }

    private static ReadOnlyMemory<byte> TakeBone(ref ReadOnlyMemory<byte> remaining, string member)
    {
        var header = remaining.Span;
        if (header.Length < 8 || !header[..4].SequenceEqual("BONE"u8) || Word(header[4..]) > header.Length - 8)
            throw Invalid(member, "Invalid SKEL bone chunk extent");
        int length = (int)Word(header[4..]);
        var result = remaining.Slice(8, length);
        remaining = remaining[(8 + length)..];
        return result;
    }

    internal static Clip? Animation(string truck, Dictionary<string, object> config,
        Dictionary<string, byte[]> members, IReadOnlyList<Bone> bones)
    {
        if (config.GetValueOrDefault("mesh-table") is Dictionary<string, object> table &&
            table.GetValueOrDefault("default") is Dictionary<string, object> slot &&
            (slot.ContainsKey("anim") || slot.ContainsKey("animation")))
        {
            if (slot.ContainsKey("anim") && slot.ContainsKey("animation") ||
                (slot.GetValueOrDefault("anim") ?? slot.GetValueOrDefault("animation")) is not string name ||
                name.Replace('\\', '/').ToLowerInvariant() != "anim.kin")
                throw Invalid(truck, "Unsupported authored bogey animation member");
            if (!members.ContainsKey("anim.kin")) throw Invalid(truck, "Missing original anim.kin for Classic bogey");
        }
        if (!members.TryGetValue("anim.kin", out var data))
        {
            if (bones.Count != 0) throw Invalid(truck, "Missing original anim.kin for Classic bogey SKEL");
            return null;
        }
        if (bones.Count == 0) throw new InvalidDataException("Unsupported raw Classic vehicle payload: anim.kin (no rigid bogey SKEL)");
        float distance = config.GetValueOrDefault("animdist") switch { int value => value, float value => value, _ => 0 };
        if (!float.IsFinite(distance) || distance <= 0 || data.Length > 16 * 1024 * 1024)
            throw Invalid(truck, "Bogey anim.kin requires a positive original travel period and bounded source bytes");
        var animation = NativeKinAnimation.Read(data);
        if (animation.FrameCount < 2 || !bones.Select(bone => (bone.Name, bone.Parent))
            .SequenceEqual(animation.Bones.Select(bone => (bone.Name, bone.Parent))))
            throw Invalid(truck, "Bogey anim.kin channels differ from the original SKEL hierarchy");
        for (int frame = 0; frame < animation.FrameCount; frame++)
        for (int bone = 0; bone < bones.Count; bone++)
        {
            var pose = animation.Frame(frame, bone);
            if (!float.IsFinite(pose.Translation.LengthSquared) || !float.IsFinite(pose.Rotation.LengthSquared) ||
                pose.Rotation.LengthSquared <= 0)
                throw Invalid(truck, "Bogey anim.kin contains an invalid original pose");
        }
        return new(distance, animation.FrameCount, animation.Sha256);
    }

    private static uint Word(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt32LittleEndian(data);

    private static float Number(ReadOnlySpan<byte> data, string member)
    {
        float result = BinaryPrimitives.ReadSingleLittleEndian(data);
        return float.IsFinite(result) ? result : throw Invalid(member, "Nonfinite SKEL pose");
    }

    private static InvalidDataException Invalid(string member, string reason) => new($"{reason}: {member}.");
}
