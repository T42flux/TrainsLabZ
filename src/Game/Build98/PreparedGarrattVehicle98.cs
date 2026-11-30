using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedGarrattVehicle98
{
    internal const string Schema = "trainzlab-local-vehicle-preparation/4";
    internal const string PreparedSha256 = "f56b651b55cf60c23501ca115f8b401b543f2394eeee3faf248ff5bf6f3204d3";
    internal static readonly string[] BogieAttachments = ["a.bog0", "a.bog1:Cull", "a.bog2:Cull"];

    internal static void Validate(JsonElement row, SurveyorNativeKuid resource, string manifestSha256)
    {
        if (resource != new SurveyorNativeKuid(8442, 44700u | (7u << 25)) || manifestSha256 != PreparedSha256 ||
            row.TryGetProperty("donor", out _) || PreparedLocalVehicleStore98.Text(row, "nativePlacement") != "quickdrive-steam/1")
            throw new InvalidDataException("The Garratt requires its exact local QuickDrive preparation.");
    }

    internal static PreparedGarrattSteam98 Steam(string directory, JsonElement row)
    {
        byte[] Read(string role) => PreparedElectricVehicle98.ReadMember(directory, row, role, "config.chump", 64 * 1024);
        return PreparedGarrattSteam98.Load(Read("body"), Read("engine"), Read("coal"), Read("water"));
    }

    internal static MaterialData[] ReflectionMaps(JsonElement row)
    {
        return row.GetProperty("materials").EnumerateArray()
            .Where(part => part.TryGetProperty("finish", out var finish) && finish.ValueKind == JsonValueKind.Object)
            .Select(part => PreparedLocalVehicleStore98.Text(part.GetProperty("finish"), "texture"))
            .Distinct(StringComparer.Ordinal)
            .Select(path => new MaterialData { Id = 0, Name = "Garratt environment map", Texture = path }).ToArray();
    }

    internal static WorldMaterialFinish97f12? Finish(JsonElement material, IReadOnlyDictionary<string, TextureImage> existing,
        IReadOnlyDictionary<string, TextureImage> added)
    {
        if (!material.TryGetProperty("finish", out var row) || row.ValueKind == JsonValueKind.Null) return null;
        string path = PreparedLocalVehicleStore98.Text(row, "texture");
        var map = added.TryGetValue(path, out var image) ? image : existing[path];
        return new(WorldFinishMode.Reflective, map,
            PreparedLocalVehicleStore98.Number(row.GetProperty("amount")),
            new Vector4(PreparedLocalVehicleStore98.Vector(row.GetProperty("specular")),
                PreparedLocalVehicleStore98.Number(row.GetProperty("shininess"))));
    }

    internal static PreparedAttachmentLod98 AttachmentLod(JsonElement row, IReadOnlyList<ConsistPartData> parts,
        IReadOnlyList<VehicleAnimationCatalogue.Bogie> bogies)
    {
        var lod = row.GetProperty("lod");
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        float cutoff = float.Parse(PreparedLocalVehicleStore98.Text(lod, "attachmentCutOff"), invariant);
        float render = float.Parse(PreparedLocalVehicleStore98.Text(lod, "renderCutOff"), invariant);
        float multiplier = float.Parse(PreparedLocalVehicleStore98.Text(lod, "multiplier"), invariant);
        // The original LM builder uses the greater cutoff, normalized by the LM multiplier.
        if (!float.IsFinite(cutoff) || cutoff < 0f || !float.IsFinite(render) || render < 0f || multiplier != 1f)
            throw new InvalidDataException("Unexpected detail values in the authenticated Garratt LM.");
        int[] meshes = bogies.Where(bogie => BogieAttachments[bogie.Ordinal].EndsWith(":Cull", StringComparison.OrdinalIgnoreCase))
            .SelectMany(bogie => bogie.Parts).Select(ordinal => parts[ordinal].MeshId).Distinct().ToArray();
        return new(MathF.Max(cutoff, render) / multiplier, meshes);
    }

    internal static Matrix4 BogieMount(JsonElement bogie, int ordinal, VehicleAnimationCatalogue.Attachment frame,
        string directory, JsonElement row)
    {
        if (frame.Name != BogieAttachments[ordinal] || frame.Name != PreparedLocalVehicleStore98.Text(bogie, "attachmentName") ||
            !frame.Orientation.SequenceEqual(bogie.GetProperty("orientationTrainz").EnumerateArray().Select(PreparedLocalVehicleStore98.Number)) ||
            new Vector3(frame.Position.X, frame.Position.Z, -frame.Position.Y) != PreparedLocalVehicleStore98.Vector(bogie.GetProperty("attachmentGl")))
            throw new InvalidDataException("Garratt bogie pose differs from its authored attachment.");
        string source = PreparedLocalVehicleStore98.Text(bogie, "sourceDirectory");
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, source);
        if (config.ReadText("kind") != "bogey" || config.ReadKuid("kuid") != PreparedLocalVehicleStore98.Kuid(bogie.GetProperty("source")) ||
            PreparedLocalVehicleStore98.Hash(PreparedElectricVehicle98.ReadMember(directory, row, source,
                PreparedLocalVehicleStore98.Text(bogie, "sourceMesh"), 64 * 1024 * 1024)) != PreparedLocalVehicleStore98.Text(bogie, "sourceMeshSha256") ||
            PreparedElectricVehicle98.Number(config, "direct-drive") != bogie.GetProperty("directDrive").GetByte() ||
            PreparedElectricVehicle98.Number(config, "animdist") != PreparedLocalVehicleStore98.Number(bogie.GetProperty("animationDistanceM")))
            throw new InvalidDataException("Garratt bogie dependency differs from its source.");
        return VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
    }
}
