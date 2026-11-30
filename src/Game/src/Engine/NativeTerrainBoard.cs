using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original 0x1c7344 padded 76x76 board sampler. Coordinates are local
/// east/north, with 10 m cells. Conversion truncates toward zero; interpolation
/// follows the three separate ARM vmla operations, without fused arithmetic.</summary>
public sealed class NativeTerrainBoard
{
    private readonly float[] _heights;
    public NativeTerrainBoard(IEnumerable<float> heights)
    {
        _heights = heights.ToArray();
        if (_heights.Length != 76 * 76)
            throw new ArgumentException("An original terrain board has 76x76 padded heights.");
    }

    internal bool HasSameHeights98(NativeTerrainBoard other)
        => System.Runtime.InteropServices.MemoryMarshal.AsBytes(_heights.AsSpan())
            .SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(other._heights.AsSpan()));

    internal Vector3 ClassicWallNormal98(int column, int row)
    {
        // 0x1cdffc selects this single padded source triangle per side.
        // 0x16c64c normalizes (p1-p2) cross (p3-p2), in east/north/up.
        int middle = row * 76 + column + 1;
        float x = 0f - 10f * (_heights[middle - 1] - _heights[middle]);
        float z = -(10f * (_heights[middle + 76] - _heights[middle]) - 0f);
        const float y = -100f;
        float squareLength = z * z + x * x + y * y;
        float scale = 1f / (squareLength * (1f / MathF.Sqrt(squareLength)));
        // Renderer axes are east/up/negative north.
        return new Vector3(x * scale, y * scale, z * scale);
    }

    public float Height(float east, float north)
    {
        float u = east / 10f, v = north / 10f;
        int x = (int)u, y = (int)v;
        int column = x + 2, row = y + 2;
        if ((uint)column > 74 || row < 0 || row > 74) return 0;
        float du = u - x, dv = v - y;
        int i = row * 76 + column;
        float a = _heights[i], b = _heights[i + 76];
        float da = (_heights[i + 1] - a) * du;
        float db = (_heights[i + 77] - b) * du;
        a += da; b += db;
        float d = (b - a) * dv;
        return a + d;
    }
}

/// <summary>Projection admission from 0x6025f4 and 0x6016d4. The two parent
/// asset bytes are declared initialized owner inputs, not guessed config tags.
/// Knot composite admission and adjacent elevated links are registry inputs.</summary>
public readonly record struct NativeProjectionOwner(bool BridgeNode, bool Composite, bool ParentPresent,
    bool ParentByteA0, bool ParentByteA1, byte StartKnotFlags,
    byte EndKnotFlags, bool ElevatedAtEitherKnot)
{
    public int Mode
    {
        get
        {
            if (BridgeNode) return !ParentPresent || ParentByteA0 || ParentByteA1 ? 2 : 1;
            if (Composite && (!ParentPresent || ParentByteA0 || ParentByteA1)) return 2;
            int mode = Composite ? 1 : 0;
            if ((StartKnotFlags & 2) != 0)
            { if ((StartKnotFlags & 4) != 0) return 2; mode = 1; }
            if ((EndKnotFlags & 2) != 0)
            { if ((EndKnotFlags & 4) != 0) return 2; mode = 1; }
            return mode;
        }
    }
    public bool PreservesCurve => Mode == 2 || ElevatedAtEitherKnot;
}

/// <summary>Loaded original terrain service. Missing-board queries preserve the
/// curve height. Board loading, dirty flags and invalid-sector repair remain
/// separate owning services.</summary>
public sealed class NativeTerrainProjection(
    IReadOnlyDictionary<uint, NativeTerrainBoard> boards,
    IReadOnlyDictionary<uint, NativeProjectionOwner> owners)
{
    internal bool HasSameHeightBoards98(NativeTerrainProjection previous)
    {
        if (ReferenceEquals(this,previous)) return true;
        var priorBoards = previous.HeightBoards98;
        if (boards.Count != priorBoards.Count) return false;
        foreach (var pair in boards)
            if (!priorBoards.TryGetValue(pair.Key,out var prior) || !ReferenceEquals(pair.Value,prior)) return false;
        return true;
    }

    private IReadOnlyDictionary<uint,NativeTerrainBoard> HeightBoards98 => boards;

    public Vector3 Project(uint handle, ref uint sector, Vector3 local)
        => Project(handle, ref sector, local, out _);

    public Vector3 Project(uint handle, ref uint sector, Vector3 local, out byte rawPointFlag)
    {
        rawPointFlag = 0;
        if (!owners.TryGetValue(handle, out var owner))
            throw new InvalidOperationException("Original projection owner is missing.");
        return ProjectDraft98(owner, ref sector, local, out rawPointFlag);
    }

    internal Vector3 ProjectDraft98(NativeProjectionOwner owner, ref uint sector, Vector3 local, out byte rawPointFlag)
    {
        rawPointFlag = 0;
        if (!owner.PreservesCurve)
        {
            // 0x864400 unconditionally writes the point's +0x10 byte to 1,
            // including when both sector shifts are zero.
            rawPointFlag = 1;
            (sector, local) = Normalize(sector, local);
            if (boards.TryGetValue(sector, out var board)) local.Z = board.Height(local.X, local.Y);
        }
        return local;
    }

    internal float KnotGroundHeight98(uint sector, float east, float north, float previous)
        => boards.TryGetValue(sector, out var board) ? board.Height(east, north) : previous;

    /// <summary>Original 0x864400 sector normalization, including the 0.0001f
    /// bias and signed-16 shifts. Global-first conversion changes rounding.</summary>
    public static (uint Sector, Vector3 Local) Normalize(uint sector, Vector3 local)
    {
        static short Shift(float value)
        {
            float scaled = value * (1f / 720f);
            int shift = (int)(0.0001f + scaled);
            if (value < 0) shift--;
            return unchecked((short)shift);
        }
        short dx = Shift(local.X), dy = Shift(local.Y);
        ushort east = unchecked((ushort)((ushort)sector + dx));
        ushort north = unchecked((ushort)((ushort)(sector >> 16) + dy));
        local.X += dx * -720f; local.Y += dy * -720f;
        return ((uint)east | (uint)north << 16, local);
    }
}
