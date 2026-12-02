using System.Buffers.Binary;
using System.Globalization;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>The native traincar light anchors and optical profile, independent of scripted mesh effects.</summary>
internal sealed record PreparedAuthoredElectricHeadlights98(NativeRailyardVehicleControls78.Emitter[] Emitters,
    Vector3 Color, float[] LowBeam, float[] HighBeam, bool RequiresFuel)
{
    private const string HeadlightPrefix = "a.light";
    private const int OpticalExtent = 20;

    internal static PreparedAuthoredElectricHeadlights98 Read(SurveyorNativeConfig config,
        VehicleAnimationCatalogue.Attachment[] frames)
    {
        if (config.Fields.Any(field => field.Name is "script" or "class" or "light" or "effects" or "soundscript"))
            throw new InvalidDataException("The authored electric light effects require their own receiver.");
        var table = PartitionedFirstSaveWire98.Nested(config, "mesh-table");
        foreach (var slot in table.Fields)
        {
            if (slot.Name is not ("default" or "shadow") ||
                PreparedElectricVehicle98.Children(slot).Fields.Any(field =>
                    field.Name is "effects" or "att" or "att-parent" or "mesh-asset" or "anim"))
                throw new InvalidDataException("The authored electric mesh slot needs a separate effect receiver.");
        }
        var dependencies = PartitionedFirstSaveWire98.Nested(config, "kuid-table");
        if (dependencies.Fields.Any(field => field.Name is "corona_white" or "corona_red"))
            throw new InvalidDataException("The prepared electric is missing its authored marker program.");

        var emitters = new List<NativeRailyardVehicleControls78.Emitter>();
        foreach (var frame in frames)
        {
            var name = frame.Name.AsSpan();
            if (name.StartsWith("a.ditch", StringComparison.Ordinal) &&
                int.TryParse(name[7..], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                throw new InvalidDataException("Prepared electrics need an authored auxiliary lamp control receiver.");
            if (!name.StartsWith(HeadlightPrefix, StringComparison.Ordinal) ||
                !int.TryParse(name[HeadlightPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                frame.Name != HeadlightPrefix + index.ToString(CultureInfo.InvariantCulture) || index >= OpticalExtent)
                continue;
            Vector3 point = new(frame.Position.X, frame.Position.Z, -frame.Position.Y);
            emitters.Add(new(index, point, NativeLighting.AttachmentFacing(point, frame.Orientation), false));
        }
        var authoredColor = Values(config, "light_color");
        Vector3 color = authoredColor.Length switch
        {
            0 => Vector3.One,
            3 when authoredColor.All(value => value >= 0 && value <= 255) =>
                new Vector3(authoredColor[0], authoredColor[1], authoredColor[2]) / 255f,
            _ => throw new InvalidDataException("Invalid authored electric light color.")
        };
        var low = Divisors(config, "low_beam_value", 2);
        var high = Divisors(config, "high_beam_value", 1);
        return new(emitters.OrderBy(emitter => emitter.Index).ToArray(), color, low, high,
            PreparedElectricVehicle98.Number(config, "real-engine", 1) == 1);
    }

    private static float[] Divisors(SurveyorNativeConfig config, string name, float fallback)
    {
        var authored = Values(config, name);
        var values = Enumerable.Repeat(fallback, OpticalExtent).ToArray();
        for (int index = 0; index < Math.Min(authored.Length, values.Length); index++)
        {
            if (authored[index] <= 0) throw new InvalidDataException("Invalid authored electric beam divisor.");
            values[index] = authored[index];
        }
        return values;
    }

    private static float[] Values(SurveyorNativeConfig config, string name)
    {
        var field = config.Fields.SingleOrDefault(field => field.Name == name);
        if (field is null) return [];
        if (field.Kind == 3) return [PreparedElectricVehicle98.Number(config, name)];
        if (field.Kind is not (1 or 2) || field.Value.Length == 0 || field.Value.Length % 4 != 0)
            throw new InvalidDataException("Invalid authored electric optical field " + name);
        var values = new float[field.Value.Length / 4];
        for (int index = 0; index < values.Length; index++)
        {
            int word = BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(index * 4, 4));
            float value = field.Kind == 1 ? word : BitConverter.Int32BitsToSingle(word);
            if (!float.IsFinite(value)) throw new InvalidDataException("Nonfinite authored electric optical field " + name);
            values[index] = value;
        }
        return values;
    }
}
