using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record HighlandStoredCurve98(uint Sector, Vector3 StartDirection, Vector3 EndDirection,
    NativeRailCurve Curve);

public sealed partial class AuthoredRouteData
{
    internal IReadOnlyDictionary<uint, HighlandStoredCurve98>? HighlandCurves98 { get; private init; }

    // Geometry-domain readback for the retained route. Full scene binding still
    // requires its actual loaded shape owners, BridgeSpecs and sector projection.
    internal NativeAuthoredTrackRoute OpenHighlandDriverGraph98() => BuildHighlandGraph98(Knots);

    private NativeAuthoredTrackRoute BuildHighlandGraph98(IReadOnlyDictionary<uint, NativePortKnot> knots)
    {
        var curves = HighlandCurves98 ?? throw new InvalidDataException("Expected the stored Highland graph.");
        var links = Links.ToDictionary(pair => pair.Key, pair => new NativePortLink(pair.Key, pair.Value.Start,
            pair.Value.End, new NativePortOwner(pair.Value.Flags, HasComposite: CompositeParents.ContainsKey(pair.Key))));
        var catalog = new NativePortCurveCatalog(links, knots, new Dictionary<uint, NativeBridgePortOwner>());
        catalog.BindHighlandCurves98(curves);
        return new NativeAuthoredTrackRoute(links, catalog);
    }

    private static AuthoredRouteData ReadHighlandPartitions98(byte[] bytes, string hash)
    {
        uint U(int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at, 4));
        float F(int at) => BitConverter.UInt32BitsToSingle(U(at));
        Vector3 Point(int at) => new(F(at), F(at + 4), F(at + 8));
        static bool Finite(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
        if (bytes.Length < 12 || U(4) != 1 || U(8) != 10)
            throw new InvalidDataException("Unsupported Highland partition wrapper.");

        var names = new HashSet<string>(StringComparer.Ordinal) { "mapfile_index.trk", "mapfile_index.vtx" };
        for (int sector = 0; sector < 4; sector++)
        {
            names.Add($"mapfile_{sector}_0.trk");
            names.Add($"mapfile_{sector}_0.vtx");
        }
        var knots = new Dictionary<uint, NativePortKnot>();
        var knotFrames = new Dictionary<uint, HighlandKnotFrame98>();
        var links = new Dictionary<uint, AuthoredRouteLink>();
        var curves = new Dictionary<uint, HighlandStoredCurve98>();
        int cursor = 12;
        while (names.Count != 0)
        {
            if (bytes.Length - cursor < 8) throw new InvalidDataException("Truncated Highland source member.");
            int nameSize = checked((int) U(cursor)), length = checked((int) U(cursor + 4));
            cursor += 8;
            if (nameSize <= 0 || nameSize > 32 || length < 4 || (long) nameSize + length > bytes.Length - cursor)
                throw new InvalidDataException("Invalid Highland source member extent.");
            string name = Encoding.ASCII.GetString(bytes, cursor, nameSize);
            if (!names.Remove(name)) throw new InvalidDataException("Unknown or repeated Highland partition.");
            int start = cursor + nameSize;
            cursor = start + length;
            if (name.StartsWith("mapfile_index.", StringComparison.Ordinal))
            {
                if (U(start) != 2) throw new InvalidDataException("Unsupported original Highland index version.");
                continue;
            }
            if (length < 28 || U(start) != 8 || U(start + 4) != 2)
                throw new InvalidDataException("Unsupported original Highland partition domain.");
            bool track = name.EndsWith(".trk", StringComparison.Ordinal);
            int frame = start + 8;
            while (cursor - frame >= 20 && U(frame) != uint.MaxValue)
            {
                uint id = U(frame);
                int rowSize = checked((int) U(frame + 16));
                int body = frame + 20;
                if (id > int.MaxValue || rowSize < 4 || rowSize > cursor - body)
                    throw new InvalidDataException("Invalid original Highland partition record.");
                int end = body + rowSize;
                if (!track)
                {
                    if (!bytes.AsSpan(frame + 4, 4).SequenceEqual("xVkt"u8) || rowSize is not (170 or 178) ||
                        U(frame + 8) != uint.MaxValue || U(frame + 12) != uint.MaxValue || U(body) != 7 ||
                        bytes[body + 156] > 1 || (bytes[body + 165] != 0) != (rowSize == 178))
                        throw new InvalidDataException("Unsupported original Highland v7 knot.");
                    var handles = new uint[4];
                    var groups = new byte[4];
                    for (int slot = 0; slot < 4; slot++)
                    {
                        int at = body + 20 + slot * 34;
                        handles[slot] = U(at);
                        groups[slot] = bytes[at + 4];
                        if (groups[slot] > 1 || bytes[at + 5] != (handles[slot] == uint.MaxValue ? 1 : 0))
                            throw new InvalidDataException("Original Highland slot occupancy or group differs.");
                    }
                    Vector3 position = Point(body + 8);
                    if (!Finite(position) || !knots.TryAdd(id, new(id, new(U(body + 4), position),
                            Array.AsReadOnly(handles), Array.AsReadOnly(groups), (sbyte) bytes[body + 156])))
                        throw new InvalidDataException("Invalid or repeated original Highland knot.");
                    knotFrames.Add(id, new(frame, rowSize));
                }
                else
                {
                    bool bridge = bytes.AsSpan(frame + 4, 4).SequenceEqual("rBkt"u8);
                    if (bridge)
                    {
                        if (U(body) != 3) throw new InvalidDataException("Unsupported original Highland bridge version.");
                        body += 4;
                    }
                    else if (!bytes.AsSpan(frame + 4, 4).SequenceEqual("tSkt"u8))
                        throw new InvalidDataException("Unsupported original Highland link type.");
                    if (end - body < 171 || U(body) != 13)
                        throw new InvalidDataException("Unsupported original Highland v13 stretch.");
                    int labelSize = checked((int) U(body + 158));
                    if (labelSize <= 0 || labelSize > end - body - 170 || bytes[body + 161 + labelSize] != 0)
                        throw new InvalidDataException("Invalid original Highland link name.");
                    int tail = body + 170 + labelSize;
                    var children = new List<AuthoredRouteChild>();
                    IReadOnlyList<byte>? label = null;
                    if (bridge)
                    {
                        if (tail >= end || end - tail != 1 + 12 * bytes[tail])
                            throw new InvalidDataException("Invalid original Highland bridge children.");
                        label = Array.AsReadOnly(bytes.AsSpan(body + 162, labelSize).ToArray());
                        for (int child = tail + 1; child < end; child += 12)
                            children.Add(new(U(child), U(child + 4), U(child + 8)));
                    }
                    else if (tail != end) throw new InvalidDataException("Invalid original Highland ordinary link tail.");
                    string kuid = $"{unchecked((int) U(frame + 12))}:{U(frame + 8)}";
                    var coefficients = new float[12];
                    for (int axis = 0; axis < coefficients.Length; axis++) coefficients[axis] = F(body + 66 + axis * 4);
                    float lengthMetres = F(body + 114);
                    Vector3 startDirection = Point(body + 42), endDirection = Point(body + 54);
                    uint sector = U(body + 122);
                    if (!Finite(startDirection) || !Finite(endDirection) || U(body + 150) != sector ||
                        U(body + 34) != U(body + 114) || U(body + 38) != U(body + 114))
                        throw new InvalidDataException("Original Highland curve controls or length words differ.");
                    if (!links.TryAdd(id, new(id, U(body + 4), U(body + 8), U(body + 20),
                            bridge ? "rBkt" : "tSkt", kuid, frame + 4, children.AsReadOnly(), label)))
                        throw new InvalidDataException("Repeated original Highland link.");
                    curves.Add(id, new(sector, startDirection, endDirection, NativeRailCurve.ReadHighlandCurve98(coefficients, lengthMetres)));
                }
                frame = end;
            }
            if (cursor - frame < 20 || U(frame) != uint.MaxValue || U(frame + 4) != uint.MaxValue ||
                U(frame + 8) != uint.MaxValue || U(frame + 12) != uint.MaxValue ||
                cursor - frame != 20L + 12L * U(frame + 16))
                throw new InvalidDataException("Invalid original Highland resource trailer.");
        }
        if (cursor != bytes.Length || links.Count != 1067 || knots.Count != 1149)
            throw new InvalidDataException("Unexpected original Highland track extent or population.");

        var parents = new Dictionary<uint, uint>();
        foreach (var knot in knots.Values)
        {
            var own = new HashSet<uint>();
            foreach (uint handle in knot.Handles)
                if (handle != uint.MaxValue && (!links.TryGetValue(handle, out var link) ||
                    (link.Start != knot.Id && link.End != knot.Id) || !own.Add(handle)))
                    throw new InvalidDataException("Original Highland knot has an unrelated or repeated port.");
            if (own.Count is < 1 or > 3) throw new InvalidDataException("Unsupported original Highland port count.");
        }
        foreach (var link in links.Values)
        {
            if (!knots.TryGetValue(link.Start, out var first) || !knots.TryGetValue(link.End, out var last) ||
                link.Start == link.End || !first.Handles.Contains(link.Id) || !last.Handles.Contains(link.Id))
                throw new InvalidDataException("Original Highland link has a missing reciprocal endpoint.");
            var curve = curves[link.Id];
            var p0 = curve.Curve.Evaluate(0);
            var p1 = curve.Curve.Evaluate(1);
            var target = last.Point.Position + new Vector3(((short) last.Point.Sector - (short) curve.Sector) * 720f,
                ((short) (last.Point.Sector >> 16) - (short) (curve.Sector >> 16)) * 720f, 0f);
            if (curve.Sector != first.Point.Sector || p0 != first.Point.Position ||
                MathF.Max(MathF.Abs(p1.X - target.X), MathF.Max(MathF.Abs(p1.Y - target.Y), MathF.Abs(p1.Z - target.Z))) >= .001f)
                throw new InvalidDataException("Original Highland cubic does not match its own endpoints.");
            foreach (var child in link.Children)
                if (!links.TryGetValue(child.Link, out var owned) || owned.Kind != "tSkt" ||
                    !parents.TryAdd(child.Link, link.Id) ||
                    !((owned.Start == child.Start && owned.End == child.End) || (owned.Start == child.End && owned.End == child.Start)))
                    throw new InvalidDataException("Original Highland bridge child has a different owner or endpoints.");
        }
        return new AuthoredRouteData(hash, knots, links, parents)
        {
            HighlandCurves98 = curves.ToFrozenDictionary(),
            HighlandKnotFrames98 = knotFrames.ToFrozenDictionary(),
        };
    }
}
