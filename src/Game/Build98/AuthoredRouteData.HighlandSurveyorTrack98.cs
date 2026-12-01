using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public sealed partial class AuthoredRouteData
{
    private const string HighlandSurveyorTrackSha98 = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
    private const string HighlandSurveyorRouteKuid98 = "852338:100184:0";
    private const string HighlandJunctionDeltaSchema98 = "trainzlab-highland-route-junction-delta/1";

    private readonly record struct HighlandKnotFrame98(int HeaderOffset, int PayloadBytes)
    {
        internal int PayloadOffset => HeaderOffset + 20;
    }

    private IReadOnlyDictionary<uint, HighlandKnotFrame98>? HighlandKnotFrames98 { get; init; }

    internal (Dictionary<uint, SurveyorNativeCoordinate> Points, IReadOnlyDictionary<uint, SurveyorNativeKuid> Assets)
        ReadHighlandSurveyorTrack98(byte[] original)
    {
        var frames = RequireHighlandTrackSource98(original);
        var points = frames.ToDictionary(row => row.Key,
            row => SurveyorNativeCoordinate.Read(original, row.Value.PayloadOffset + 4));
        // RecordOffset is the absolute offset of the stretch tag inside HPT1.
        // Keep the two original resource words, including the saved revision.
        var resources = SerializedLinks98.ToFrozenDictionary(row => row.Key, row => new SurveyorNativeKuid(
            NativeBytes.U32(original, row.Value.RecordOffset + 4), NativeBytes.U32(original, row.Value.RecordOffset + 8)));
        return (points, resources);
    }

    internal (IReadOnlyDictionary<uint, SurveyorNativeRecord> Links,
        IReadOnlyDictionary<uint, SurveyorNativeRecord> Knots) ReadHighlandSurveyorRecordFrames98(byte[] original)
    {
        var frames = RequireHighlandTrackSource98(original);
        SurveyorNativeRecord Record(uint id, int offset) => new(id, NativeBytes.U32(original, offset + 4),
            new SurveyorNativeKuid(NativeBytes.U32(original, offset + 8), NativeBytes.U32(original, offset + 12)),
            offset, offset + 20, checked((int)NativeBytes.U32(original, offset + 16)));
        return (SerializedLinks98.ToFrozenDictionary(row => row.Key, row => Record(row.Key, row.Value.RecordOffset - 4)),
            frames.ToFrozenDictionary(row => row.Key, row => Record(row.Key, row.Value.HeaderOffset)));
    }

    internal NativeAuthoredTrackRoute OpenHighlandGraphWithJunctionDelta98(byte[] original, JsonElement delta)
    {
        var frames = RequireHighlandTrackSource98(original);
        RequireHighlandDeltaFields98(delta, "schema", "routeKuid", "sourceTrackSha256", "junctions");
        if (HighlandDeltaText98(delta, "schema") != HighlandJunctionDeltaSchema98 ||
            HighlandDeltaText98(delta, "routeKuid") != HighlandSurveyorRouteKuid98 ||
            HighlandDeltaText98(delta, "sourceTrackSha256") != Sha256 || Sha256 != HighlandSurveyorTrackSha98)
            throw new InvalidDataException("The junction delta belongs to another Highland source track bank.");

        var rows = delta.GetProperty("junctions");
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > Knots.Count)
            throw new InvalidDataException("Invalid Highland junction delta extent.");
        var knots = new Dictionary<uint, NativePortKnot>(Knots);
        uint? previous = null;
        foreach (var row in rows.EnumerateArray())
        {
            RequireHighlandDeltaFields98(row, "knot", "before", "after", "sourceRecordSha256");
            uint id = HighlandDeltaWord98(row, "knot");
            uint before = HighlandDeltaWord98(row, "before"), after = HighlandDeltaWord98(row, "after");
            if ((previous is uint prior && prior >= id) || before > 1 || after > 1 || before == after ||
                !frames.TryGetValue(id, out var frame) || frame.PayloadBytes != 170 || !knots.TryGetValue(id, out var knot))
                throw new InvalidDataException("Unsupported or noncanonical Highland junction edit.");

            var portSizes = Enumerable.Range(0, knot.Handles.Count).Where(i => knot.Handles[i] != uint.MaxValue)
                .GroupBy(i => knot.Groups[i]).Select(group => group.Count()).OrderBy(count => count);
            var sourceRecord = original.AsSpan(frame.HeaderOffset, frame.PayloadBytes + 20);
            string recordHash = Convert.ToHexString(SHA256.HashData(sourceRecord)).ToLowerInvariant();
            if (!portSizes.SequenceEqual(new[] { 1, 2 }) || knot.SelectedBranch != (sbyte)before ||
                original[frame.PayloadOffset + 156] != before || HighlandDeltaText98(row, "sourceRecordSha256") != recordHash)
                throw new InvalidDataException("Highland junction delta source record differs.");
            knots[id] = knot with { SelectedBranch = (sbyte)after };
            previous = id;
        }
        return BuildHighlandGraph98(knots);
    }

    private IReadOnlyDictionary<uint, HighlandKnotFrame98> RequireHighlandTrackSource98(byte[] original)
        => HighlandKnotFrames98 is { } frames && NativeBytes.Hash(original) == Sha256
            ? frames : throw new InvalidDataException("Highland Track/VTX source bytes differ from the decoded graph.");

    private static void RequireHighlandDeltaFields98(JsonElement row, params string[] expected)
    {
        if (row.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected a Highland junction delta object.");
        var remaining = expected.ToHashSet(StringComparer.Ordinal);
        foreach (var property in row.EnumerateObject())
            if (!remaining.Remove(property.Name))
                throw new InvalidDataException("Repeated or unknown Highland junction delta field.");
        if (remaining.Count != 0)
            throw new InvalidDataException("Incomplete Highland junction delta fields.");
    }

    private static string HighlandDeltaText98(JsonElement row, string name)
        => row.GetProperty(name) is { ValueKind: JsonValueKind.String } field && field.GetString() is string value
            ? value : throw new InvalidDataException("Expected Highland junction delta text: " + name);

    private static uint HighlandDeltaWord98(JsonElement row, string name)
        => row.GetProperty(name) is { ValueKind: JsonValueKind.Number } field && field.TryGetUInt32(out uint value)
            ? value : throw new InvalidDataException("Expected Highland junction delta number: " + name);
}
