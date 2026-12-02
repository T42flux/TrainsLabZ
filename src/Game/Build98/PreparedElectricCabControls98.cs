using System.Buffers.Binary;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedElectricCabControls98
{
    private static readonly HashSet<string> AllowedFields = new(StringComparer.Ordinal)
    {
        "kind", "mesh", "att", "limits", "angles", "notches", "notchheight", "radius",
        "mousespeed", "mousemode", "opacity", "auto-create",
    };

    internal static (CabControlSources.Interior Source, string Digest)? Read(string directory, JsonElement row,
        SurveyorNativeConfig config, SurveyorNativeKuid resource, byte[] shell, string shellMember,
        List<CabPartData> parts, List<MeshData> meshes, int meshBase)
    {
        var tableField = config.Fields.SingleOrDefault(field => field.Name == "mesh-table");
        bool prepared = row.GetProperty("cab").TryGetProperty("slots", out var slots);
        if (tableField is null)
        {
            if (prepared || !string.Equals(config.ReadText("asset-filename") + ".im", shellMember, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Prepared legacy cab asset filename differs from its source.");
            return null;
        }
        var table = PreparedElectricVehicle98.Children(tableField);
        var defaultSlot = PreparedElectricVehicle98.Children(table.Fields.Single(field => field.Name == "default"));
        if (defaultSlot.Fields.Count != 2 || PreparedElectricVehicle98.Number(defaultSlot, "auto-create") != 1 ||
            Member(defaultSlot) != shellMember.Replace('\\', '/').ToLowerInvariant() ||
            config.Fields.Any(field => field.Name is "script" or "class" or "soundscript") ||
            prepared != (table.Fields.Count > 1))
            throw new InvalidDataException("Prepared legacy cab shell or control owner differs from its source.");
        // A verified default-only table still owns its cab and an empty set of controls.
        var frames = new List<ClassicStaticIm98.Attachment>();
        var description = row.GetProperty("cab");
        var sourceFrames = ClassicStaticIm98.ReadBounded(shell, shellMember, ClassicStaticIm98.MaximumMemberBytes,
            default, lampAttachments: frames, allowTangents: true);
        RequireGeometry(sourceFrames, description.GetProperty("parts"), meshes);
        var attachments = frames.ToDictionary(frame => frame.Name, StringComparer.OrdinalIgnoreCase);
        var controls = new Dictionary<string, CabControlSources.Control>(StringComparer.Ordinal);
        var partControls = parts.ToDictionary(part => part.MeshId, _ => "default");
        var sourceSlots = table.Fields.Where(field => field.Name != "default").ToArray();
        if (prepared && sourceSlots.Length != slots.GetArrayLength())
            throw new InvalidDataException("Prepared legacy cab omitted an authored slot.");
        for (int i = 0; i < sourceSlots.Length; i++)
        {
            var field = sourceSlots[i];
            var slot = PreparedElectricVehicle98.Children(field);
            var projected = slots[i];
            string name = PreparedLocalVehicleStore98.Text(projected, "name");
            string member = PreparedLocalVehicleStore98.Text(projected, "sourceMesh");
            string kind = OptionalText(slot, "kind") ?? "";
            string? attachment = OptionalText(slot, "att");
            float opacity = PreparedElectricVehicle98.Number(slot, "opacity", 1);
            float auto = PreparedElectricVehicle98.Number(slot, "auto-create", 1);
            if (name != field.Name || Member(slot) != member.Replace('\\', '/').ToLowerInvariant() ||
                kind is not ("" or "needle" or "lever" or "light") ||
                opacity is < 0 or > 1 || auto is not (0 or 1) ||
                slot.Fields.Any(field => !AllowedFields.Contains(field.Name)))
                throw new InvalidDataException("Prepared legacy cab slot differs from its authored control: " + name);
            Matrix4 local = Matrix4.Identity;
            if (attachment is not null)
            {
                if (!attachments.TryGetValue(attachment, out var frame))
                    throw new InvalidDataException("Prepared legacy cab slot has no original attachment: " + name);
                // ClassicStaticIm98 supplies the attachment position in renderer axes.
                local = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, frame.Orientation);
                local.Row3 = new Vector4(frame.Position[0], frame.Position[1], frame.Position[2], 1f);
            }
            byte[] original = PreparedElectricVehicle98.ReadMember(directory, row, "interior", member, ClassicStaticIm98.MaximumMemberBytes);
            if (PreparedLocalVehicleStore98.Hash(original) != PreparedLocalVehicleStore98.Text(projected, "sourceMeshSha256"))
                throw new InvalidDataException("Prepared legacy cab control model differs from its original: " + name);
            var model = ClassicStaticIm98.ReadBounded(original, member, ClassicStaticIm98.MaximumMemberBytes, default,
                lampAttachments: [], allowTangents: true);
            var sourceParts = projected.GetProperty("parts");
            RequireGeometry(model, sourceParts, meshes);
            controls.Add(name, new(name, kind, member, opacity, auto != 0, Configuration(slot)));
            foreach (var part in sourceParts.EnumerateArray())
            {
                int mesh = part.GetProperty("meshId").GetInt32();
                string meshName = meshes[mesh].Name;
                int id = meshBase + mesh;
                if (!partControls.TryAdd(id, name))
                    throw new InvalidDataException("Repeated prepared legacy cab control part.");
                parts.Add(new() { MeshId = id, Name = meshName, Source = member, Local = local,
                    Material = meshName, ControlName = name, Opacity = opacity });
            }
        }
        string hash = PreparedLocalVehicleStore98.Hash(config.Encode());
        string key = FormattableString.Invariant($"{resource.User}:{resource.Content}");
        return (new(key, null, null, controls, partControls, hash), hash);
    }

    private static string Member(SurveyorNativeConfig slot) =>
        ClassicSourceGroundTextures98.ResolveRelative(slot.ReadText("mesh"), "").ToLowerInvariant();

    private static string? OptionalText(SurveyorNativeConfig slot, string name) =>
        slot.Fields.Any(field => field.Name == name) ? slot.ReadText(name) : null;

    private static void RequireGeometry(ClassicStaticIm98.Part[] model, JsonElement parts, List<MeshData> meshes)
    {
        if (model.Length != parts.GetArrayLength())
            throw new InvalidDataException("Prepared legacy cab model omitted an original indexed part.");
        for (int i = 0; i < model.Length; i++)
        {
            var part = parts[i];
            int mesh = part.GetProperty("meshId").GetInt32();
            if ((uint)mesh >= (uint)meshes.Count ||
                meshes[mesh].Name != PreparedLocalVehicleStore98.Text(part, "mesh") ||
                part.GetProperty("parent").ValueKind != JsonValueKind.Null || model[i].Parent is not null ||
                !model[i].Vertices.AsSpan().SequenceEqual(meshes[mesh].Vertices) ||
                !model[i].Indices.AsSpan().SequenceEqual(meshes[mesh].Indices))
                throw new InvalidDataException("Prepared legacy cab geometry differs from its original slot.");
        }
    }

    private static JsonElement Configuration(SurveyorNativeConfig slot)
    {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var field in slot.Fields)
        {
            var bytes = field.Value;
            switch (field.Kind)
            {
                case 1 when bytes.Length != 0 && bytes.Length % 4 == 0:
                    result.Add(field.Name, Enumerable.Range(0, bytes.Length / 4)
                        .Select(i => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * 4))).ToArray());
                    break;
                case 2 when bytes.Length != 0 && bytes.Length % 4 == 0:
                    var values = Enumerable.Range(0, bytes.Length / 4)
                        .Select(i => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4))).ToArray();
                    if (values.Any(value => !float.IsFinite(value)))
                        throw new InvalidDataException("Non-finite original legacy cab control value: " + field.Name);
                    result.Add(field.Name, values);
                    break;
                case 3:
                    result.Add(field.Name, slot.ReadText(field.Name));
                    break;
                default:
                    throw new InvalidDataException("Unknown original legacy cab control value: " + field.Name);
            }
        }
        return JsonSerializer.SerializeToElement(result);
    }
}
