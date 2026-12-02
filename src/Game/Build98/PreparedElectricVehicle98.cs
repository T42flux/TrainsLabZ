using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedElectricVehicle98
{
    internal const string Schema = "trainzlab-local-vehicle-preparation/3";

    internal static SurveyorNativeConfig ReadConfig(string directory, JsonElement row, string source)
    {
        var pin = row.GetProperty("sources").GetProperty(source).GetProperty("members").GetProperty("config.chump");
        return new(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "original", source, "config.chump"),
            1024 * 1024, PreparedLocalVehicleStore98.Text(pin, "sha256")));
    }

    internal static byte[] ReadMember(string directory, JsonElement row, string root, string member, int maximum)
    {
        var folder = Path.GetFullPath(Path.Combine(directory, "original", root)) + Path.DirectorySeparatorChar;
        // Prepared CDP extraction stores archive member names in canonical lowercase.
        string key = member.Replace('\\', '/').ToLowerInvariant();
        var path = Path.GetFullPath(Path.Combine(folder, key));
        if (!path.StartsWith(folder, StringComparison.Ordinal))
            throw new InvalidDataException("Original vehicle member leaves its source folder.");
        var digest = row.GetProperty("sources").GetProperty(root).GetProperty("members").GetProperty(key);
        return PreparedLocalVehicleStore98.Read(path, maximum, PreparedLocalVehicleStore98.Text(digest, "sha256"));
    }

    internal static void ValidateBogieProvider(string directory, JsonElement row, JsonElement bogey,
        SurveyorNativeConfig traincar, int ordinal, string sourceDirectory, string mesh, string sha)
    {
        var requested = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("requested"));
        var physical = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("source"));
        var provider = ReadConfig(directory, row, sourceDirectory);
        if (provider.ReadText("kind") != "bogey" || provider.ReadKuid("kuid") != physical ||
            (requested != physical && (requested.Version != 0 || requested.User != physical.User ||
                requested.Content != physical.Content)) ||
            PreparedLocalVehicleStore98.Hash(ReadMember(directory, row, sourceDirectory, mesh, 64 * 1024 * 1024)) != sha)
            throw new InvalidDataException("Prepared electric truck differs from its original bogey provider.");

        if (!traincar.Fields.Any(field => field.Name == "bogeys"))
        {
            if (traincar.ReadKuid(ordinal == 0 ? "bogey" : "bogey-1") != requested)
                throw new InvalidDataException("Prepared electric truck differs from its original bogey request.");
            return;
        }
        var table = PartitionedFirstSaveWire98.Nested(traincar, "bogeys");
        var mount = PartitionedFirstSaveWire98.Nested(table,
            (table.Fields.Count == 1 ? 0 : ordinal).ToString(CultureInfo.InvariantCulture));
        string reference = mount.Fields.Any(field => field.Name == "bogey-kuid") ? "bogey-kuid" : "bogey";
        float reversal = Number(mount, "reversed", -1);
        bool carried = bogey.TryGetProperty("reversed", out var flag) && flag.ValueKind != JsonValueKind.Null;
        if (mount.ReadKuid(reference) != requested || (carried ? flag.GetByte() != reversal : reversal >= 0))
            throw new InvalidDataException("Prepared electric truck differs from its original bogey request or reversal.");
    }

    internal static EngineData Engine(string directory, JsonElement row, SurveyorNativeKuid resource)
    {
        var config = ReadConfig(directory, row, "engine");
        if (config.ReadKuid("kuid") != resource || config.ReadText("kind") != "engine")
            throw new InvalidDataException("Prepared electric engine has a different source identity or kind.");
        var motor = Section(config, "motor");
        var mass = Section(config, "mass");
        float? build = config.Fields.Any(field => field.Name == "trainz-build") ? Number(config, "trainz-build") : null;
        float maxAccel = Number(motor, "max-accel");
        float maxDecel = Number(motor, "max-decel");
        float speed = Number(motor, "maxspeed");
        float resistance = Number(motor, "resistance");
        float voltage = Number(motor, "maxvoltage");
        float axles = Number(motor, "axle-count");
        if (speed <= 0 || resistance <= 0 || voltage <= 0 || axles < 1 || axles > 64 || axles != (int)axles)
            throw new InvalidDataException("Invalid authored electric motor inputs.");
        return new EngineData
        {
            Kuid = FormattableString.Invariant($"{resource.User}:{resource.Content}"),
            Kind = "engine",
            Source = "prepared-original-enginespec",
            Sha256 = PreparedLocalVehicleStore98.Hash(config.Encode()),
            TrainzBuild = build,
            MaxSpeedMps = speed,
            RawMaxAccelLbf = maxAccel,
            RawMaxDecelLbf = maxDecel,
            MaxAccelLbf = NativeEngineLimits.Acceleration(maxAccel, build ?? NativeEngineLimits.MissingBuild),
            MaxDecelLbf = NativeEngineLimits.Deceleration(maxDecel, build ?? NativeEngineLimits.MissingBuild),
            Adhesion = Number(motor, "adhesion"),
            FuelMassKg = Number(mass, "fuel") * Number(mass, "scale", 1),
            MotorResistance = resistance,
            MaximumVoltage = voltage,
            ThrottleNotches = Number(motor, "throttle-notches", 8),
            BrakeRatio = Number(motor, "brakeratio"),
            MovingFrictionCoefficient = Number(motor, "moving-friction-coefficient"),
            AirDragCoefficient = Number(motor, "air-drag-coefficient"),
            SurfaceArea = Number(motor, "surface-area"),
            AxleCount = (int)axles,
            DrivingWheelWeightRatio = Number(motor, "driving-wheel-weight-ratio", 1),
            ThrottleAdjustmentRate = Math.Clamp(Number(motor, "throttle-adjustment-rate", 0.01f), 0, 1),
            ThrottlePower = ForceTables(config, "throttle-power"),
            DynamicBrake = ForceTables(config, "dynamic-brake", optional: true),
            Pressures = NumericValues(Section(config, "pressure")),
            Volumes = NumericValues(Section(config, "volume")),
            Flowsizes = NumericValues(Section(config, "flowsize"))
        };
    }

    internal static float Number(SurveyorNativeConfig config, string name, float? fallback = null)
    {
        var field = config.Fields.SingleOrDefault(value => value.Name == name);
        if (field is null && fallback.HasValue) return fallback.Value;
        if (field is null) throw new InvalidDataException("Missing authored electric value " + name);
        return Number(config, field);
    }

    private static float Number(SurveyorNativeConfig config, SurveyorNativeConfigField field)
    {
        float value = field.Kind switch
        {
            1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
            2 when field.Value.Length == 4 => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(field.Value)),
            3 when float.TryParse(config.ReadText(field.Name), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) => parsed,
            _ => throw new InvalidDataException("Unsupported electric numeric field " + field.Name)
        };
        return float.IsFinite(value) ? value : throw new InvalidDataException("Nonfinite electric numeric field " + field.Name);
    }

    internal static Dictionary<string, float> NumericValues(SurveyorNativeConfig config) =>
        config.Fields.ToDictionary(field => field.Name, field => Number(config, field), StringComparer.Ordinal);

    internal static SurveyorNativeConfig Children(SurveyorNativeConfigField field)
    {
        if (field.Kind != 0) throw new InvalidDataException("Original configuration has a mistyped section " + field.Name);
        var bytes = new byte[16 + field.Value.Length];
        "ACS$"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), field.Value.Length);
        field.Value.CopyTo(bytes, 16);
        return new(bytes);
    }

    private static SurveyorNativeConfig Section(SurveyorNativeConfig config, string name) =>
        Children(config.Fields.Single(field => field.Name == name));

    internal static List<(float Speed, float Value)>[] ForceTables(SurveyorNativeConfig config, string name, bool optional = false)
    {
        var curves = Enumerable.Range(0, 9).Select(_ => new List<(float Speed, float Value)>()).ToArray();
        var group = config.Fields.SingleOrDefault(field => field.Name == name);
        if (group is null)
        {
            if (optional) return curves;
            throw new InvalidDataException("The authored electric locomotive has no " + name + " table.");
        }
        var used = new HashSet<int>();
        foreach (var row in Children(group).Fields)
        {
            if (!int.TryParse(row.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int notch)
                || (uint)notch >= curves.Length || !used.Add(notch))
                throw new InvalidDataException("Invalid electric notch index " + row.Name);
            var curve = Children(row);
            foreach (var sample in curve.Fields)
            {
                if (!float.TryParse(sample.Name, NumberStyles.Float, CultureInfo.InvariantCulture, out float speed)
                    || !float.IsFinite(speed) || speed < 0)
                    throw new InvalidDataException("Invalid electric notch speed " + sample.Name);
                curves[notch].Add((speed, Number(curve, sample)));
            }
            curves[notch].Sort((a, b) => a.Speed.CompareTo(b.Speed));
            if (curves[notch].Count == 0 || curves[notch].Select(p => p.Speed).Distinct().Count() != curves[notch].Count)
                throw new InvalidDataException("Missing or duplicate electric traction samples.");
        }
        if (!optional && used.Count != curves.Length)
            throw new InvalidDataException("The authored electric traction table does not define all nine notches.");
        return curves;
    }

    internal static IReadOnlyList<VehicleAnimationCatalogue.Bone> Bones(JsonElement rows, NativeKinAnimation clip)
    {
        var bones = new List<VehicleAnimationCatalogue.Bone>();
        foreach (var row in rows.EnumerateArray())
        {
            string name = PreparedLocalVehicleStore98.Text(row, "name");
            int parent = row.GetProperty("parent").GetInt32();
            var q = row.GetProperty("quaternion").EnumerateArray().Select(PreparedLocalVehicleStore98.Number).ToArray();
            if (q.Length != 4 || !q.Any(value => value != 0) || parent < -1 || parent >= bones.Count ||
                bones.Any(bone => bone.Name == name) || !clip.Bones.Any(bone => bone.Name == name))
                throw new InvalidDataException("Prepared electric rig has an invalid source bone.");
            bones.Add(new(name, parent, PreparedLocalVehicleStore98.Vector(row.GetProperty("translation")),
                new(q[0], q[1], q[2], q[3])));
        }
        return bones;
    }

    internal static CabCatalogue Cab(string directory, JsonElement row, SurveyorNativeConfig body, int meshBase,
        List<MeshData> meshes, out (CabControlSources.Interior Source, string Digest)? controls)
    {
        var description = row.GetProperty("cab");
        var resource = PreparedLocalVehicleStore98.Kuid(description.GetProperty("kuid"));
        var config = ReadConfig(directory, row, "interior");
        if (body.ReadKuid("interior") != resource || config.ReadKuid("kuid") != resource ||
            config.ReadText("kind") != "interior")
            throw new InvalidDataException("Prepared cab identity differs from the original traincar.");
        string member = PreparedLocalVehicleStore98.Text(description, "sourceMesh");
        byte[] originalShell = ReadMember(directory, row, "interior", member, 64 * 1024 * 1024);
        if (PreparedLocalVehicleStore98.Hash(originalShell) != PreparedLocalVehicleStore98.Text(description, "sourceMeshSha256"))
            throw new InvalidDataException("Prepared cab source mesh differs.");
        var cameraNumber = description.GetProperty("defaultCamera").GetInt32();
        if (cameraNumber < 0 || cameraNumber != Number(config, "cameradefault"))
            throw new InvalidDataException("Prepared cab camera selection differs.");
        string cameraName = "camera" + cameraNumber.ToString(CultureInfo.InvariantCulture);
        var sourceCamera = Section(config, "cameralist").Fields.Single(field => field.Name == cameraName);
        if (sourceCamera.Kind != 2 || sourceCamera.Value.Length is not (16 or 20))
            throw new InvalidDataException("Prepared cab has invalid authored camera coordinates.");
        float[] camera = Enumerable.Range(0, sourceCamera.Value.Length / 4)
            .Select(index => BinaryPrimitives.ReadSingleLittleEndian(sourceCamera.Value.AsSpan(index * 4))).ToArray();
        if (camera.Any(value => !float.IsFinite(value)))
            throw new InvalidDataException("Prepared cab camera is not finite.");
        var pin = row.GetProperty("sources").GetProperty("interior");
        bool looseSource = pin.TryGetProperty("sourceKind", out var sourceKind) && sourceKind.GetString() == "loose";
        var parts = new List<CabPartData>();
        int vertices = 0, triangles = 0;
        foreach (var sourcePart in description.GetProperty("parts").EnumerateArray())
        {
            int mesh = sourcePart.GetProperty("meshId").GetInt32();
            string name = PreparedLocalVehicleStore98.Text(sourcePart, "mesh");
            float opacity = PreparedLocalVehicleStore98.Number(sourcePart.GetProperty("railyard").GetProperty("opacity"));
            if ((uint)mesh >= meshes.Count || meshes[mesh].Name != name ||
                sourcePart.GetProperty("parent").ValueKind != JsonValueKind.Null || opacity is < 0 or > 1)
                throw new InvalidDataException("Prepared static cab has an unsupported mesh occurrence.");
            parts.Add(new CabPartData { MeshId = meshBase + mesh, Name = name, Source = member,
                Local = Matrix4.Identity, Material = name, Opacity = opacity });
        }
        controls = PreparedElectricCabControls98.Read(directory, row, config, resource, originalShell, member, parts, meshes, meshBase);
        foreach (var part in parts)
        {
            var model = meshes[part.MeshId - meshBase];
            vertices += model.VertexCount;
            triangles += model.TriangleCount;
        }
        if (parts.Count == 0) throw new InvalidDataException("The prepared cab has no drawable parts.");
        return new()
        {
            AssetKuid = FormattableString.Invariant($"{resource.User}:{resource.Content}"),
            AssetKind = "interior",
            AssetFilename = member,
            SourceArchive = PreparedLocalVehicleStore98.Text(pin, looseSource ? "directory" : "archive"),
            SourceArchiveSha256 = PreparedLocalVehicleStore98.Text(pin, looseSource ? "sourceTreeSha256" : "archiveSha256"),
            SourceDir = "original/interior",
            SourceEntryCount = pin.GetProperty("members").EnumerateObject().Count(),
            MainMesh = member,
            CameraEntry = cameraName,
            EyeLocal = new(camera[0], camera[2], -camera[1]),
            CameraYawRad = camera[3],
            CameraPitchRad = camera.Length == 5 ? camera[4] : 0,
            Parts = parts,
            VertexCount = vertices,
            TriangleCount = triangles,
            AttachmentPointCount = description.GetProperty("attachments").GetArrayLength(),
            UnresolvedTextureCount = 0
        };
    }

    internal static VehicleRenderAttachments.Vehicle CabMounts(string directory, SurveyorNativeConfig body,
        string key, string sourceMesh, string sourceSha)
    {
        var interior = body.ReadKuid("interior");
        var frames = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceMesh, sourceSha)
            .ToDictionary(frame => frame.Name, frame => new VehicleRenderAttachments.Frame(frame.Position,
                frame.Orientation), StringComparer.Ordinal);
        return new(key, FormattableString.Invariant($"{interior.User}:{interior.Content}"), frames);
    }
}
