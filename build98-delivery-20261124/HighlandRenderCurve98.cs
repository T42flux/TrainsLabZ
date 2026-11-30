using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandRenderCurve98
{
    internal const string Sha256 = "05d0b5a3a4cf1cdb18da83a0f08fc4b9aa89617f95e3eb2ca43d291a7dcdffa0";

    internal static HighlandStoredCurve98 Read(string directory, string? expected, HighlandStoredCurve98 physical)
    {
        if (expected != Sha256) throw new InvalidDataException("Highland renderer cache fingerprint differs.");
        using var source = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "render-curve.json"),
            64 * 1024, Sha256));
        var root = source.RootElement;
        if (root.GetProperty("schema").GetString() != "highland-trs22-cached-spline-replay/1" ||
            root.GetProperty("sourceLink").GetUInt32() != HighlandProceduralTrackPlan98.Handle ||
            root.GetProperty("serializedLengthWord").GetUInt32() != BitConverter.SingleToUInt32Bits(physical.Curve.Length))
            throw new InvalidDataException("Highland renderer cache belongs to another saved curve.");
        var arclengths = ReadWords("arcs");
        var parameters = ReadWords("parameters");
        if (arclengths.Length != 128 || parameters.Length != 128 || arclengths[0] != 0f || parameters[0] != 0f ||
            arclengths.Zip(arclengths.Skip(1), (a, b) => a < b).Any(increasing => !increasing) ||
            parameters.Zip(parameters.Skip(1), (a, b) => a < b).Any(increasing => !increasing) ||
            root.GetProperty("renderLengthWord").GetUInt32() != BitConverter.SingleToUInt32Bits(arclengths[^1]))
            throw new InvalidDataException("Highland native renderer cache table differs.");
        var curve = NativeRailCurve.FromHighlandRendererCache98(physical.Curve.Coefficients, arclengths, parameters);
        foreach (var control in root.GetProperty("controls").EnumerateArray())
        {
            float arc = BitConverter.UInt32BitsToSingle(control.GetProperty("arcWord").GetUInt32());
            var point = curve.PositionAt(arc);
            var words = control.GetProperty("positionWords").EnumerateArray().Select(word => word.GetUInt32());
            if (!words.SequenceEqual(new[] { BitConverter.SingleToUInt32Bits(point.X),
                    BitConverter.SingleToUInt32Bits(point.Y), BitConverter.SingleToUInt32Bits(point.Z) }))
                throw new InvalidDataException("Highland renderer arc lookup differs from native readback.");
        }
        return physical with { Curve = curve };

        float[] ReadWords(string key) => root.GetProperty(key).EnumerateArray()
            .Select(value => BitConverter.UInt32BitsToSingle(value.GetUInt32())).ToArray();
    }
}
