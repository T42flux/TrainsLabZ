using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Declared ownership inputs to 0x602914. These describe initialized
/// owners; they do not initialize or load native shape resources.</summary>
public readonly record struct NativePortOwner(uint Flags, ulong ResourceIdentity = 0,
    bool ResourceLoaded = false, bool HasComposite = false)
{
    /// <summary>Original comparison result; the point selector tests bit zero.</summary>
    public int Compare(NativePortOwner other)
    {
        if (ResourceLoaded && other.ResourceLoaded)
            return ResourceIdentity == other.ResourceIdentity ? 3 : 0;
        if (ResourceLoaded) return 2;
        if (other.ResourceLoaded) return 1;
        if (ResourceIdentity != 0) return other.ResourceIdentity != 0 ? 3 : 2;
        if (other.ResourceIdentity != 0) return 1;
        if (HasComposite) return other.HasComposite ? 3 : 2;
        if (other.HasComposite) return 1;
        bool straight = (Flags & 0x20) != 0;
        bool otherStraight = (other.Flags & 0x20) != 0;
        return straight == otherStraight ? 3 : straight ? 2 : 1;
    }
}

public sealed record NativePortKnot(uint Id, NativeSectorPoint Point,
    IReadOnlyList<uint> Handles, IReadOnlyList<byte> Groups, sbyte SelectedBranch = 0);

public sealed record NativePortLink(uint Id, uint Start, uint End, NativePortOwner Owner);

public readonly record struct NativeSelectedPort(NativeSectorPoint Point, bool UsesOwnPoint, int Contributors);

/// <summary>0x5fad60's initialized, valid-registry selection path. Excludes
/// the current port group, admits compatible opposite links in slot order,
/// and averages their far knots in the owning knot's sector. Native dirty-group
/// rebuilding and dangling-link removal are separate mutation services.</summary>
public static class NativePortSelector
{
    public static NativeSelectedPort Select(NativePortKnot knot, uint currentHandle,
        NativePortOwner? owner, IReadOnlyDictionary<uint, NativePortLink> links,
        IReadOnlyDictionary<uint, NativePortKnot> knots)
    {
        if (knot.Handles.Count != 4 || knot.Groups.Count != 4)
            throw new ArgumentException("A native knot has four ordered port slots.", nameof(knot));
        byte ownGroup = 0;
        for (int i = 0; i < 4; i++)
            if (knot.Handles[i] == currentHandle) { ownGroup = knot.Groups[i]; break; }
        Vector3 sum = Vector3.Zero;
        int count = 0;
        for (int i = 0; i < 4; i++)
        {
            if (knot.Groups[i] == ownGroup || !links.TryGetValue(knot.Handles[i], out var link)) continue;
            if (owner is { } own && (own.Compare(link.Owner) & 1) == 0) continue;
            uint farId = link.Start == knot.Id ? link.End : link.End == knot.Id ? link.Start : uint.MaxValue;
            if (!knots.TryGetValue(farId, out var far))
                throw new InvalidOperationException("Dangling native port needs the owning registry repair service.");
            // Shift the far point to the own sector before summing. Computing
            // world coordinates first changes the original float rounding.
            float x = far.Point.Position.X + ((short)far.Point.Sector - (short)knot.Point.Sector) * 720f;
            float y = far.Point.Position.Y + ((short)(far.Point.Sector >> 16) - (short)(knot.Point.Sector >> 16)) * 720f;
            float z = far.Point.Position.Z + 0f;
            sum = new(sum.X + x, sum.Y + y, sum.Z + z);
            count++;
        }
        return count == 0 ? new(knot.Point, true, 0)
            : new(new(knot.Point.Sector, new(sum.X / count, sum.Y / count, sum.Z / count)), false, count);
    }
}
