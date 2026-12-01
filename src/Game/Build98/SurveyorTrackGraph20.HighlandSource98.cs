#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed partial class SurveyorTrackGraph20
{
    // The authenticated Highland route has a single v4 LYR row in slot zero.
    // Its profile has no stretches. Saved branches have their own VTX owner.
    private const byte HighlandRouteLayer98 = 0;
    private readonly AuthoredRouteData? _highlandSource98;
    private readonly IReadOnlyDictionary<uint, SurveyorNativeCoordinate>? _highlandPoints98;

    internal bool IsHighlandSource98 => _highlandSource98 is not null;

    internal static bool HasHighlandTrackMarker98(ReadOnlySpan<byte> bytes) => bytes.StartsWith("HPT1"u8);

    private static bool VerifyUnchangedHighlandHistory98(byte[] original, byte[] current)
    {
        if (!HasHighlandTrackMarker98(original) && !HasHighlandTrackMarker98(current)) return false;
        if (NativeBytes.Hash(original) != SurveyorNativeTrack.HighlandTrackSha98 || !original.AsSpan().SequenceEqual(current))
            throw new InvalidDataException("Highland history requires its exact original Track/VTX bank and separate junction edits.");
        return true;
    }

    private void RequireLegacyTrackWriter98()
    {
        if (IsHighlandSource98)
            throw new NotSupportedException("Highland spline mutation requires an authenticated partition writer.");
    }

    private static (int Slot, uint Handle, byte Side)[] HighlandPorts98(NativePortKnot knot) =>
        Enumerable.Range(0, knot.Handles.Count).Where(slot => knot.Handles[slot] != uint.MaxValue)
            .Select(slot => (slot, knot.Handles[slot], knot.Groups[slot])).ToArray();

    private static uint[] HighlandAssembly98(AuthoredRouteData source, uint selected)
    {
        _ = source.SerializedLinks98[selected];
        uint root = selected;
        while (source.CompositeParents.TryGetValue(root, out uint parent)) root = parent;
        var members = new List<uint>();
        void Visit(uint id)
        {
            members.Add(id);
            foreach (var child in source.SerializedLinks98[id].Children) Visit(child.Link);
        }
        Visit(root);
        members.Sort();
        return members.ToArray();
    }

    private static uint[] HighlandPointDependencies98(AuthoredRouteData source, uint point)
    {
        _ = source.Knots[point];
        var related = new HashSet<uint> { point };
        var bridges = source.Links.Values.Where(link => link.Kind == "rBkt")
            .Select(link => link.Children.SelectMany(lane => new[] { lane.Start, lane.End })
                .Append(link.Start).Append(link.End).ToArray()).ToArray();
        int before;
        do
        {
            before = related.Count;
            foreach (var bridge in bridges)
                if (related.Overlaps(bridge)) related.UnionWith(bridge);
        } while (before != related.Count);
        return related.SelectMany(id => source.Knots[id].Handles).Where(handle => handle != uint.MaxValue)
            .Distinct().ToArray();
    }
}
#endif
