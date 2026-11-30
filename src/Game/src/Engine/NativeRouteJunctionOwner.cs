using System.Buffers.Binary;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Current source junction state, immediate 0x4e3b8c and pending
/// 0x4e3358 receivers. Refresh belongs to the actual controller/registry owner:
/// complete immediate requests do not emit 0x603220 curve invalidation.</summary>
public sealed class NativeRouteJunctionOwner
{
    private readonly NativePortCurveCatalog catalog;
    private readonly Action<uint, sbyte> refresh;
    private readonly Dictionary<uint, sbyte> pending = new();
    public NativeRouteJunctionOwner(NativePortCurveCatalog catalog, Action<uint, sbyte> refresh)
    { this.catalog = catalog; this.refresh = refresh ?? throw new ArgumentNullException(nameof(refresh)); }
    public sbyte Branch(uint knot) => catalog.Branch(knot);
    public sbyte CycleImmediate(uint knot)
    {
        sbyte branch = catalog.CycleBranch(knot);
        refresh(knot, branch);
        return branch;
    }
    public void SetPending(uint knot, sbyte branch)
    { _ = catalog.Branch(knot); pending[knot] = branch; }
    public void CommitPending(uint knot, bool ownerAvailable)
    {
        sbyte branch = pending.GetValueOrDefault(knot, sbyte.MinValue);
        if (ownerAvailable && branch != sbyte.MinValue && catalog.Branch(knot) != branch)
        { catalog.PublishBranch(knot, branch); refresh(knot, branch); }
        pending[knot] = sbyte.MinValue;
    }

    /// <summary>Read actual serialized version-3 branch bytes once at cold
    /// construction. Never overwrite current junctions from this initial seed.</summary>
    public static IReadOnlyDictionary<uint, sbyte> ReadInitialBranches(AuthoredRouteData source, byte[] bytes)
    {
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), source.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Junction source fingerprint mismatch.");
        if (source.HighlandCurves98 is not null)
            return source.Knots.ToDictionary(pair => pair.Key, pair => pair.Value.SelectedBranch);
        uint U(int p) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(p, 4));
        var branches = new Dictionary<uint, sbyte>();
        int offset = 16;
        while (offset + 20 <= bytes.Length)
        {
            bool knot = bytes.AsSpan(offset, 4).SequenceEqual("xVkt"u8);
            if (!knot && !bytes.AsSpan(offset, 4).SequenceEqual("tSkt"u8) && !bytes.AsSpan(offset, 4).SequenceEqual("rBkt"u8))
            { offset++; continue; }
            int end = checked(offset + 16 + (int)U(offset + 12));
            if (end > bytes.Length - 4) throw new InvalidDataException("Truncated junction source.");
            if (knot)
            {
                if (U(offset + 16) != 3 || end != offset + 57 || !source.Knots.ContainsKey(U(offset - 4)))
                    throw new InvalidDataException("Unsupported junction source record.");
                branches.Add(U(offset - 4), unchecked((sbyte)bytes[offset + 56]));
            }
            offset = end + 4;
        }
        if (!branches.Keys.ToHashSet().SetEquals(source.Knots.Keys)) throw new InvalidDataException("Incomplete junction source.");
        return branches;
    }
}
