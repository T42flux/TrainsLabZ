namespace TrainzLab.Engine;

/// <summary>Native 20-metre cell bounds. Empty is a raw byte; padding is not state.</summary>
public readonly record struct NativeCellBounds(byte Empty, int MinX, int MaxX, int MinY, int MaxY);

/// <summary>0x4c0494 attachment lookup and weak/area branches of 0x4cd6ac.
/// Computed spatial owners, not script-reference allocation or AI commands.
/// Cold bounds must be rebuilt by the owning curve producer.</summary>
public static class NativeManagerTargetReference
{
    public readonly record struct Attachment(uint Identity, byte Active, NativeSpatialPosition Position);
    public readonly record struct TrackBounds(byte CurveFlags, NativeCellBounds Bounds)
    {
        public NativeCellBounds Read()
        {
            if ((CurveFlags & 4) == 0)
                throw new InvalidOperationException("Rebuild the owning native curve before reading bounds.");
            return Bounds;
        }
    }

    public static bool TryAttachment(IReadOnlyList<Attachment> slots, int declaredCount,
        uint referenceIdentity, out NativeSpatialPosition position)
    {
        if (declaredCount < 0 || declaredCount > slots.Count)
            throw new ArgumentOutOfRangeException(nameof(declaredCount));
        for (int i = 0; i < declaredCount; i++)
            if (slots[i].Active != 0 && slots[i].Identity == referenceIdentity)
            { position = slots[i].Position; return true; }
        position = default;
        return false;
    }

    public static float ObjectDistance(NativeSpatialPosition objectPosition,
        NativeSpatialPosition memberPosition, bool hasWrapper, bool hasObservedOwner,
        IReadOnlyList<Attachment> attachments, int declaredCount, uint wrapperIdentity,
        Func<float, float>? librarySqrt = null)
    {
        NativeSpatialPosition target = objectPosition;
        if (hasWrapper && hasObservedOwner &&
            !TryAttachment(attachments, declaredCount, wrapperIdentity, out target)) return 0;
        return NativeManagerTargetDistance.ObjectDistance(target, memberPosition, librarySqrt);
    }

    /// <summary>0x610090 ordered union. Bounds callbacks retain actual curve ownership.</summary>
    public static NativeCellBounds Union<T>(IEnumerable<T> members, Func<T, NativeCellBounds> bounds)
    {
        var result = new NativeCellBounds(1, 0, 0, 0, 0);
        foreach (T member in members)
        {
            var child = bounds(member);
            if (result.Empty != 0) result = child;
            else if (child.Empty == 0)
                result = new(0, Math.Min(result.MinX, child.MinX), Math.Max(result.MaxX, child.MaxX),
                    Math.Min(result.MinY, child.MinY), Math.Max(result.MaxY, child.MaxY));
        }
        return result;
    }

    /// <summary>0x0ff7cc. Division precedes signed-short sector storage; local
    /// coordinates use that truncated sector, including integer wrap.</summary>
    public static NativeSpatialPosition CellPosition(int x, int y)
    {
        short sx = unchecked((short)(unchecked(x < 0 ? x - 35 : x) / 36));
        short sy = unchecked((short)(unchecked(y < 0 ? y - 35 : y) / 36));
        int localX = unchecked(x - sx * 36), localY = unchecked(y - sy * 36);
        return new(sx, sy, (float)localX * 20f, (float)localY * 20f, 0);
    }

    private static int Cell(float local, short sector)
    {
        float scaled = local * .05f;
        // ARM VCVT rounds toward zero and saturates; NaN becomes zero.
        int truncated = float.IsNaN(scaled) ? 0 : scaled >= 2147483648f ? int.MaxValue :
            scaled <= -2147483648f ? int.MinValue : (int)scaled;
        return unchecked(truncated + sector * 36);
    }

    public static (int X, int Y) ClosestCell(NativeCellBounds bounds, NativeSpatialPosition member)
    {
        int x = Cell(member.X, member.SectorX), y = Cell(member.Y, member.SectorY);
        if (x < bounds.MinX) x = bounds.MinX;
        if (x >= bounds.MaxX) x = bounds.MaxX;
        if (y < bounds.MinY) y = bounds.MinY;
        if (y >= bounds.MaxY) y = bounds.MaxY;
        return (x, y);
    }

    public static float AreaDistance(NativeCellBounds bounds, NativeSpatialPosition member,
        Func<float, float>? librarySqrt = null)
    {
        if (bounds.Empty != 0) return 0;
        var cell = ClosestCell(bounds, member);
        return NativeManagerTargetDistance.ObjectDistance(CellPosition(cell.X, cell.Y), member, librarySqrt);
    }
}
