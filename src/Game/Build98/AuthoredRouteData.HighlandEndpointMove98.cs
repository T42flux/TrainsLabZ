using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed record SurveyorHighlandEndpointMove98(string Schema, string RouteKuid, string TrackSha256,
    string TrackIndexSha256, string VertexIndexSha256, uint Knot, string SourcePointSha256,
    uint Sector, uint XBits, uint YBits, uint ZBits)
{
    [JsonIgnore]
    public IReadOnlyList<uint> AffectedHandles => HighlandEndpointCohort98.Handles(Knot);
}

public sealed partial class AuthoredRouteData
{
    private const string HighlandEndpointSchema98 = "trainzlab-highland-endpoint-move/1";
    private const string HighlandEndpointTrackIndexSha98 = "d99555beebe6e71f3477bfcdcdbf1a6415ee2ff24bcee465d1ee518c19ec1c12";
    private const string HighlandEndpointVertexIndexSha98 = "afcba78b9d27ed9df1992c1fbf16c13ea7b5a437d2adf5c79abed0c9a27cf411";
    private bool HasHighlandEndpointOverlay98 { get; init; }

    internal bool CanMoveHighlandEndpoint98(uint knot) => Sha256 == HighlandSurveyorTrackSha98 &&
        HighlandCurves98 is not null && HighlandEndpointCohort98.Contains(knot);

    internal bool HighlandEndpointAcceptsHeight98(uint knot)
    {
        // The older source has a positive terminal replay. Its runtime
        // link flags have no established mapping to the modern saved bank.
        return CanMoveHighlandEndpoint98(knot) && HighlandEndpointPorts98(Knots[knot]).Count() == 1;
    }

    internal SurveyorHighlandEndpointMove98 CreateHighlandEndpointMove98(byte[] original, uint knot, NativeSectorPoint target)
    {
        var frames = RequireHighlandTrackSource98(original);
        if (!CanMoveHighlandEndpoint98(knot) || !frames.TryGetValue(knot, out var frame))
            throw new InvalidDataException("The Highland endpoint has an unverified original owner.");
        var edit = new SurveyorHighlandEndpointMove98(HighlandEndpointSchema98, HighlandSurveyorRouteKuid98,
            Sha256, HighlandEndpointTrackIndexSha98, HighlandEndpointVertexIndexSha98, knot,
            HighlandEndpointFrameSha98(original, frame), target.Sector, BitConverter.SingleToUInt32Bits(target.Position.X),
            BitConverter.SingleToUInt32Bits(target.Position.Y), BitConverter.SingleToUInt32Bits(target.Position.Z));
        _ = ValidateHighlandEndpointMove98(original, frames, edit);
        return edit;
    }

    internal AuthoredRouteData WithHighlandEndpointMove98(byte[] original, SurveyorHighlandEndpointMove98 edit)
        => WithHighlandEndpointMoves98(original, new[] { edit });

    internal AuthoredRouteData WithHighlandEndpointMoves98(byte[] original, IReadOnlyList<SurveyorHighlandEndpointMove98> edits)
    {
        var frames = RequireHighlandTrackSource98(original);
        if (HasHighlandEndpointOverlay98 || Sha256 != HighlandSurveyorTrackSha98 || HighlandCurves98 is null ||
            edits.Count > HighlandEndpointCohort98.Count)
            throw new InvalidDataException("Highland endpoint geometry needs the unchanged original partition basis.");
        if (edits.Count == 0) return this;
        var knots = new Dictionary<uint, NativePortKnot>(Knots);
        var targets = new Dictionary<uint, Vector3>();
        var closure = new SortedSet<uint>();
        foreach (var edit in edits)
        {
            var target = ValidateHighlandEndpointMove98(original, frames, edit);
            if (!targets.TryAdd(edit.Knot, target))
                throw new InvalidDataException("Repeated Highland endpoint in the same journal.");
            var knot = Knots[edit.Knot];
            knots[edit.Knot] = knot with { Point = new(edit.Sector, target) };
            closure.UnionWith(edit.AffectedHandles);
        }
        var curves = new Dictionary<uint, HighlandStoredCurve98>(HighlandCurves98!);
        foreach (uint id in closure) curves[id] = RefitHighlandEndpointLink98(id, targets);
        return new AuthoredRouteData(Sha256, knots.ToFrozenDictionary(), this)
        {
            HighlandKnotFrames98 = HighlandKnotFrames98,
            HighlandCurves98 = curves.ToFrozenDictionary(),
            HasHighlandEndpointOverlay98 = true
        };
    }

    private Vector3 ValidateHighlandEndpointMove98(byte[] original,
        IReadOnlyDictionary<uint, HighlandKnotFrame98> frames, SurveyorHighlandEndpointMove98 edit)
    {
        if (HasHighlandEndpointOverlay98 || edit is null || edit.Schema != HighlandEndpointSchema98 || edit.RouteKuid != HighlandSurveyorRouteKuid98 ||
            edit.TrackSha256 != Sha256 || edit.TrackIndexSha256 != HighlandEndpointTrackIndexSha98 ||
            edit.VertexIndexSha256 != HighlandEndpointVertexIndexSha98 || !CanMoveHighlandEndpoint98(edit.Knot) ||
            !frames.TryGetValue(edit.Knot, out var frame) || frame.PayloadBytes != 170 ||
            edit.SourcePointSha256 != HighlandEndpointFrameSha98(original, frame))
            throw new InvalidDataException("Highland endpoint delta differs from its original physical owner or base partition.");
        var point = Knots[edit.Knot];
        var target = new Vector3(BitConverter.UInt32BitsToSingle(edit.XBits), BitConverter.UInt32BitsToSingle(edit.YBits),
            BitConverter.UInt32BitsToSingle(edit.ZBits));
        if (edit.Sector != point.Point.Sector || !HighlandEndpointInsideSector98(target) || target == point.Point.Position ||
            (edit.ZBits != BitConverter.SingleToUInt32Bits(point.Point.Position.Z) && !HighlandEndpointAcceptsHeight98(edit.Knot)))
            throw new InvalidDataException("Highland endpoint movement must use a verified coordinate in its original sector.");

        var incident = HighlandEndpointPorts98(point).Select(port => port.Link).ToArray();
        if (incident.Length is < 1 or > 2)
            throw new InvalidDataException("Highland endpoint has unsupported physical incidence.");
        var closure = incident.ToHashSet();
        foreach (uint id in incident)
        {
            var link = HighlandOrdinaryEndpointLink98(id);
            uint far = HighlandOtherEndpoint98(link, edit.Knot);
            if (HighlandEndpointCompanion98(link, far) is { } neighbor) closure.Add(neighbor.Id);
        }
        if (!closure.Order().SequenceEqual(edit.AffectedHandles))
            throw new InvalidDataException("Highland endpoint refit differs from the verified original dependency closure.");
        return target;
    }

    private HighlandStoredCurve98 RefitHighlandEndpointLink98(uint id, IReadOnlyDictionary<uint, Vector3> targets)
    {
        var link = HighlandOrdinaryEndpointLink98(id);
        var saved = HighlandCurves98![id];
        (Vector3 start, Vector3 end, float[] words) = FitHighlandEndpointGeometry98(link, knot => Knots[knot].Point.Position);
        if (!HighlandEndpointVectorBits98(start, saved.StartDirection) || !HighlandEndpointVectorBits98(end, saved.EndDirection) ||
            !words.Select(BitConverter.SingleToUInt32Bits).SequenceEqual(saved.Curve.Coefficients.Select(BitConverter.SingleToUInt32Bits)))
            throw new InvalidDataException("Highland endpoint before-geometry differs from the original cubic or directions.");
        _ = NativeRailCurve.ReadHighlandCurve98(words, saved.Curve.Length);
        var after = FitHighlandEndpointGeometry98(link, knot => targets.TryGetValue(knot, out var target) ? target : Knots[knot].Point.Position);
        var curve = NativeRailCurve.FitHighlandCurve98(after.Words);
        // The Bézier convex hull bounds the entire same-sector curve.
        for (int axis = 0; axis < 2; axis++)
        {
            int i = axis * 4;
            double d = after.Words[i + 3], c = after.Words[i + 2], b = after.Words[i + 1], a = after.Words[i];
            if (!HighlandEndpointInsideAxis98(d) || !HighlandEndpointInsideAxis98(d + c / 3) ||
                !HighlandEndpointInsideAxis98(d + (2 * c + b) / 3) || !HighlandEndpointInsideAxis98(d + c + b + a))
                throw new InvalidDataException("Refitted Highland curve could leave the original sector.");
        }
        return new(saved.Sector, after.Start, after.End, curve);
    }

    private AuthoredRouteLink HighlandOrdinaryEndpointLink98(uint id)
    {
        if (!Links.TryGetValue(id, out var link) || link.Kind != "tSkt" || link.Children.Count != 0 ||
            CompositeParents.ContainsKey(id) || HighlandCurves98 is null || !HighlandCurves98.TryGetValue(id, out var geometry) ||
            Knots[link.Start].Point.Sector != geometry.Sector || Knots[link.End].Point.Sector != geometry.Sector)
            throw new InvalidDataException("Highland endpoint refit requires an ordinary same-sector span.");
        return link;
    }

    private AuthoredRouteLink? HighlandEndpointCompanion98(AuthoredRouteLink link, uint point)
    {
        var ports = HighlandEndpointPorts98(Knots[point]).ToArray();
        if (ports.Count(port => port.Link == link.Id) != 1)
            throw new InvalidDataException("Highland endpoint refit lost its original physical port.");
        if (ports.Length == 1) return null;
        if (ports.Length == 2 && ports[0].Group != ports[1].Group)
        {
            var other = HighlandOrdinaryEndpointLink98(ports.Single(port => port.Link != link.Id).Link);
            if (other.Kuid == link.Kuid && other.Flags == link.Flags) return other;
        }
        throw new InvalidDataException("Highland endpoint refit needs a homogeneous opposite-group connection.");
    }

    private (Vector3 Start, Vector3 End, float[] Words) FitHighlandEndpointGeometry98(AuthoredRouteLink link, Func<uint, Vector3> Position)
    {
        Vector3 Direction(uint id)
        {
            Vector3 own = Position(id);
            var companion = HighlandEndpointCompanion98(link, id);
            Vector3 coming = companion is null ? own : Position(HighlandOtherEndpoint98(companion, id));
            Vector3 outgoing = Position(HighlandOtherEndpoint98(link, id)) - own;
            Vector3 tangent = HighlandEndpointUnit98(outgoing) + HighlandEndpointUnit98(own - coming);
            if (HighlandEndpointMagnitude98(outgoing) <= .1f || HighlandEndpointMagnitude98(tangent) <= .1f ||
                (companion is not null && HighlandEndpointMagnitude98(own - coming) <= .1f))
                throw new InvalidDataException("Highland endpoint refit has a degenerate chord or tangent.");
            return HighlandEndpointUnit98(tangent);
        }

        Vector3 start = Position(link.Start), end = Position(link.End);
        Vector3 first = Direction(link.Start), last = Direction(link.End);
        float chord = HighlandEndpointMagnitude98(end - start);
        var words = new float[12];
        for (int axis = 0; axis < 3; axis++)
        {
            float a = start[axis], b = end[axis], m = first[axis] * chord, n = -last[axis] * chord;
            int i = axis * 4;
            words[i] = ((2f * a + -2f * b) + m) + n;
            words[i + 1] = ((3f * b + -2f * m) - n) + -3f * a;
            words[i + 2] = m;
            words[i + 3] = a;
        }
        return (first, last, words);
    }

    private static IEnumerable<(uint Link, int Group)> HighlandEndpointPorts98(NativePortKnot knot)
    {
        for (int i = 0; i < knot.Handles.Count; i++)
            if (knot.Handles[i] != uint.MaxValue) yield return (knot.Handles[i], knot.Groups[i]);
    }

    private static uint HighlandOtherEndpoint98(AuthoredRouteLink link, uint point)
        => link.Start == point ? link.End : link.End == point ? link.Start :
            throw new InvalidDataException("Highland physical port refers to a different endpoint.");

    private static Vector3 HighlandEndpointUnit98(Vector3 vector)
    {
        float length = HighlandEndpointMagnitude98(vector);
        return length <= .1f ? vector : vector * (1f / length);
    }

    private static float HighlandEndpointMagnitude98(Vector3 vector)
        => MathF.Sqrt((vector.X * vector.X + vector.Y * vector.Y) + vector.Z * vector.Z);

    private static bool HighlandEndpointVectorBits98(Vector3 left, Vector3 right)
        => BitConverter.SingleToUInt32Bits(left.X) == BitConverter.SingleToUInt32Bits(right.X) &&
            BitConverter.SingleToUInt32Bits(left.Y) == BitConverter.SingleToUInt32Bits(right.Y) &&
            BitConverter.SingleToUInt32Bits(left.Z) == BitConverter.SingleToUInt32Bits(right.Z);

    private static bool HighlandEndpointInsideSector98(Vector3 point)
        => HighlandEndpointInsideAxis98(point.X) && HighlandEndpointInsideAxis98(point.Y) && float.IsFinite(point.Z);

    private static bool HighlandEndpointInsideAxis98(double value) => value >= 0d && value < 720d;

    private static string HighlandEndpointFrameSha98(byte[] original, HighlandKnotFrame98 frame)
        => Convert.ToHexString(SHA256.HashData(original.AsSpan(frame.HeaderOffset, frame.PayloadBytes + 20))).ToLowerInvariant();
}
