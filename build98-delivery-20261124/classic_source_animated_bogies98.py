"""Prepare source-bound rigid Classic bogie animation using the existing vehicle receiver."""

add("ClassicRigidImSkeleton98.cs")

edit("ClassicStaticIm98.cs", """        internal float[]? Tangents { get; init; }""", """        internal float[]? Tangents { get; init; }
        internal string? Parent { get; init; }""")
edit("ClassicStaticIm98.cs", """        List<Attachment>? lampAttachments = null, bool allowTangents = false)""", """        List<Attachment>? lampAttachments = null, bool allowTangents = false, List<ClassicRigidImSkeleton98.Bone>? bones = null)""")
edit("ClassicStaticIm98.cs", """                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation, allowTangents));""", """                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation, allowTangents, bones is not null));""")
edit("ClassicStaticIm98.cs", """                case "SKEL": case "INFL": case "ATCH":""", """                case "SKEL" when bones is { Count: 0 }:
                    ClassicRigidImSkeleton98.Read(section.Body, memberName, bones);
                    break;
                case "SKEL": case "INFL": case "ATCH":""")
edit("ClassicStaticIm98.cs", """        CancellationToken cancellation, bool allowTangents)
    {
        var header = part.Span;""", """        CancellationToken cancellation, bool allowTangents, bool allowParent)
    {
        var header = part.Span;""")
edit("ClassicStaticIm98.cs", """        var (vertices, indices, tangents) = ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation, allowTangents);
        return new(id, material, vertices, indices) { Tangents = tangents };""", """        var (vertices, indices, tangents, parent) = ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation, allowTangents, allowParent);
        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent };""")
edit("ClassicStaticIm98.cs", """    private static (float[] Vertices, uint[] Indices, float[]? Tangents) ReadGeometry(ReadOnlySpan<byte> data, string name,
        ref long packedBytes, int meshBudget, CancellationToken cancellation, bool allowTangents)""", """    private static (float[] Vertices, uint[] Indices, float[]? Tangents, string? Parent) ReadGeometry(ReadOnlySpan<byte> data, string name,
        ref long packedBytes, int meshBudget, CancellationToken cancellation, bool allowTangents, bool allowParent)""")
edit("ClassicStaticIm98.cs", """        if (version >= 200 && reader.Word() != 0) throw Invalid(name, "GEOM parent requires its own rigid or skeletal hierarchy receiver");""", """        string? parent = null;
        uint parentBytes = version >= 200 ? reader.Word() : 0;
        if (parentBytes != 0)
        {
            if (!allowParent || parentBytes is < 2 or > 256)
                throw Invalid(name, "GEOM parent requires its own rigid or skeletal hierarchy receiver");
            parent = ClassicRigidImSkeleton98.Name(reader.Take((int)parentBytes), name);
        }""")
edit("ClassicStaticIm98.cs", """        return (vertices, indices, tangents);""", """        return (vertices, indices, tangents, parent);""")
edit("ClassicStaticIm98.cs", """        private ReadOnlySpan<byte> Take(int count)""", """        internal ReadOnlySpan<byte> Take(int count)""")

edit("ClassicSourcePassiveVehicles98.cs", """            Dictionary<string, ClassicStaticIm98.Attachment> Frames);""", """            Dictionary<string, ClassicStaticIm98.Attachment> Frames, IReadOnlyList<ClassicRigidImSkeleton98.Bone> Bones);""")
edit("ClassicSourcePassiveVehicles98.cs", """                        RawSpline.Integer(row, "reversed") != 0)
                        throw new InvalidDataException("Expected an ordinal, unreversed raw Classic bogey declaration: " + key);""", """                        RawSpline.Integer(row, "reversed") is not (0 or 1))
                        throw new InvalidDataException("Expected an ordinal raw Classic bogey declaration and optional binary reversed flag: " + key);""")
edit("ClassicSourcePassiveVehicles98.cs", """                var truckModel = ConvertModel(truck, MeshPath(truck), key + "/bogey/" + i);""", """                var truckModel = ConvertModel(truck, MeshPath(truck), key + "/bogey/" + i, allowSkeleton: true);
                var animation = ClassicRigidImSkeleton98.Animation(truck.Owner.Key.ToString(), truck.Owner.Config,
                    truck.Members, truckModel.Bones);
                int? reversed = null;
                if (owner.Config.GetValueOrDefault("bogeys") is Dictionary<string, object> declarations &&
                    declarations.GetValueOrDefault((declarations.Count == 1 ? 0 : i).ToString(CultureInfo.InvariantCulture)) is Dictionary<string, object> mount &&
                    mount.ContainsKey("reversed"))
                    reversed = RawSpline.Integer(mount, "reversed");""")
edit("ClassicSourcePassiveVehicles98.cs", """                if (ground.Count != truckModel.Frames.Count)
                    throw new InvalidDataException("Raw Classic static bogey has a noncontiguous or unsupported attachment: " + truck.Owner.Key);""", """                if (ground.Count != truckModel.Frames.Count)
                    throw new InvalidDataException("Raw Classic bogey has a noncontiguous or unsupported attachment: " + truck.Owner.Key);""")
edit("ClassicSourcePassiveVehicles98.cs", """                    bones = Array.Empty<object>(), groundTrainz = ground, parts = truckModel.Parts,
                    animation = (string?)null, directDrive = RawSpline.Integer(truck.Owner.Config, "direct-drive"),
                    animationDistanceM = 0, animationFrames = 0,
                    animationSha256 = (string?)null,""", """                    bones = truckModel.Bones.Select(bone => new { name = bone.Name, parent = bone.Parent,
                        translation = bone.Translation, quaternion = bone.Quaternion }), groundTrainz = ground, parts = truckModel.Parts,
                    animation = animation is null ? null : "anim.kin", directDrive = RawSpline.Integer(truck.Owner.Config, "direct-drive"),
                    animationDistanceM = animation?.Distance ?? 0, animationFrames = animation?.Frames ?? 0,
                    animationSha256 = animation?.Sha256, reversed,""")
edit("ClassicSourcePassiveVehicles98.cs", """            Model ConvertModel(Source original, string path, string prefix)""", """            Model ConvertModel(Source original, string path, string prefix, bool allowSkeleton = false)""")
edit("ClassicSourcePassiveVehicles98.cs", """                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames, allowTangents: true);""", """                List<ClassicRigidImSkeleton98.Bone>? bones = allowSkeleton ? [] : null;
                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames, allowTangents: true, bones: bones);
                var rest = (bones ?? []).ToDictionary(bone => bone.Name, StringComparer.Ordinal);""")
edit("ClassicSourcePassiveVehicles98.cs", """                        ["meshId"] = meshes.Count, ["mesh"] = name, ["parent"] = null, ["railyard"] = material.Terms,
                    };""", """                        ["meshId"] = meshes.Count, ["mesh"] = name, ["parent"] = part.Parent, ["railyard"] = material.Terms,
                    };
                    if (part.Parent is { } parent)
                    {
                        if (!rest.TryGetValue(parent, out var bone))
                            throw new InvalidDataException("Raw Classic bogey part names an absent original SKEL bone: " + parent);
                        partRow.Add("restTrainz", bone.RestRow());
                    }""")
edit("ClassicSourcePassiveVehicles98.cs", """                return new(path, Hash(sourceMesh), parts, indexed);""", """                if (rest.Count > 0 && !geometry.Any(part => part.Parent is not null))
                    throw new InvalidDataException("Raw Classic bogey SKEL has no rigid GEOM parent: " + path);
                return new(path, Hash(sourceMesh), parts, indexed, bones ?? []);""")
edit("ClassicSourcePassiveVehicles98.cs", """                    slot.Keys.Any(field => field is not ("mesh" or "auto-create")) ||""", """                    slot.Keys.Any(field => field is not ("mesh" or "auto-create") &&
                        !(source.Owner.Kind == "bogey" && field is "anim" or "animation")) ||""")
edit("ClassicSourcePassiveVehicles98.cs", """                    !name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) &&
                    Path.GetExtension(name)""", """                    !name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) &&
                    !(source.Owner.Kind == "bogey" && name == "anim.kin") &&
                    Path.GetExtension(name)""")

edit("PreparedLocalVehicles98.cs", """            float yaw = garratt || classicSteam ? bogey.GetProperty("reversed").GetByte() * 180f :
                MathHelper.RadiansToDegrees(MathF.Atan2(local.M31, local.M33));""", """            float yaw = garratt || classicSteam ? bogey.GetProperty("reversed").GetByte() * 180f :
                MathHelper.RadiansToDegrees(MathF.Atan2(local.M31, local.M33));
            if (!garratt && !classicSteam && bogey.TryGetProperty("reversed", out var declaredReversal) &&
                declaredReversal.ValueKind != JsonValueKind.Null)
            {
                var table = PartitionedFirstSaveWire98.Nested(config, "bogeys");
                var original = PartitionedFirstSaveWire98.Nested(table, FormattableString.Invariant($"{(table.Fields.Count == 1 ? 0 : i)}"));
                byte reversed = declaredReversal.GetByte();
                if (!fresh || reversed > 1 || PreparedElectricVehicle98.Number(original, "reversed", -1) != reversed)
                    throw new InvalidDataException("Prepared bogey reversal differs from its authored TrainCar declaration.");
                yaw = reversed * 180f;
            }""")

edit("NativeKinAnimation.cs", """    private static void ReadBone(ReadOnlySpan<byte> data,int start,int end,int parent,List<Bone> bones)
    {
        var body=data[start..end];int p=0;""", """    private static void ReadBone(ReadOnlySpan<byte> data,int start,int end,int parent,List<Bone> bones,int depth=0)
    {
        if(depth>=64||bones.Count>=4096)throw new InvalidDataException("KIN hierarchy exceeds source resource bounds.");
        var body=data[start..end];int p=0;""")
edit("NativeKinAnimation.cs", """            ReadBone(body,ch.Start,ch.End,index,bones);""", """            ReadBone(body,ch.Start,ch.End,index,bones,depth+1);""")
