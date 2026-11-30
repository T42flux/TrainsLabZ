using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class HighlandProceduralTrackPlan98
{
    internal const string Wire = "-25:1320";
    internal const uint Handle = 1142;
    private const string Parent = "-25:1320:127";
    private const string Graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
    internal const string MeshReceipt = "1473913e327bdb88f0aaac56475ca5975e3b20e6b48cfcb6bae66e9e6d5394ec";

    // Link 1142's sector-local saved endpoints and unit tangents from TRS22 0x1659470.
    private static readonly Vector3 PreviousCapOrigin = new Vector3(BitConverter.UInt32BitsToSingle(0x427797d3u), BitConverter.UInt32BitsToSingle(0x4286aeebu), BitConverter.UInt32BitsToSingle(0x3dccccd0u));
    private static readonly Vector3 PreviousCapTangent = new Vector3(BitConverter.UInt32BitsToSingle(0x3f7f0912u), BitConverter.UInt32BitsToSingle(0x3db19decu), BitConverter.UInt32BitsToSingle(0x00000000u));
    private static readonly Vector3 NextCapOrigin = new Vector3(BitConverter.UInt32BitsToSingle(0x42bc8925u), BitConverter.UInt32BitsToSingle(0x428d2db7u), BitConverter.UInt32BitsToSingle(0xb2000000u));
    private static readonly Vector3 NextCapTangent = new Vector3(BitConverter.UInt32BitsToSingle(0x3f7eb850u), BitConverter.UInt32BitsToSingle(0x3dcc72d1u), BitConverter.UInt32BitsToSingle(0xbb497307u));
    private static readonly float NextCapSpan = BitConverter.UInt32BitsToSingle(0x4089999au);

    internal readonly record struct Seat(float First, float Last, float Span);

    internal sealed record VisualPart(string Owner, string File, HighlandProceduralMeshPart98 Part,
        Seat Seat, float Offset, float MeshStart, float MeshSpan);
    internal sealed class LodHistory
    {
        private HashSet<(string Owner, object Node, Seat Seat)> _prior = new();
        private HashSet<(string Owner, object Node, Seat Seat)> _current = new();

        internal bool Choose(string owner, object node, Seat seat, float scaledDistance, float cutoffSquared, float minimum)
        {
            var key = (owner, node, seat);
            bool high = scaledDistance < cutoffSquared && (minimum < cutoffSquared || _prior.Contains(key));
            if (high) _current.Add(key);
            return high;
        }

        internal void Advance()
        {
            (_prior, _current) = (_current, _prior);
            _current.Clear();
        }
    }
    private sealed record Node(string? Mesh, float? Distance, float? Length, int? Season, int Split, Node? High, Node? Low);
    private sealed record Placement(Seat Seat, IReadOnlyDictionary<int, Placement[]> Splits);
    private sealed record Owner(string Name, Node Tree, ExternalRouteSeasonSelector98 Season, float Offset,
        float Before, float After, Placement[] Seats);
    private readonly HighlandProceduralTrackData98 _source;
    private readonly HighlandStoredCurve98 _curve;
    private readonly Owner[] _owners;
    private readonly float _originAltitude;
    private readonly float _snowLine;

    internal string SourceName => _source.SourceConfigs.GetProperty(Parent).GetProperty("username").GetString()!;
    internal float BodyPeriod => Scalar(_source.SourceConfigs.GetProperty(Parent).GetProperty("track"), "mesh-length");

    private HighlandProceduralTrackPlan98(HighlandProceduralTrackData98 source, HighlandStoredCurve98 curve,
        Owner[] owners, float originAltitude, float snowLine)
    { _source = source; _curve = curve; _owners = owners; _originAltitude = originAltitude; _snowLine = snowLine; }

    internal static HighlandProceduralTrackPlan98 Load(string mapDir, JsonElement declaration)
    {
        if (declaration.GetProperty("receiptSha256").GetString() != MeshReceipt)
            throw new InvalidDataException("Highland procedural material receipt differs from the authored inputs.");
        var route = AuthoredRouteData.LoadOptional(mapDir) ?? throw new InvalidDataException("Missing Highland native track bank.");
        string shapeDirectory = Path.Combine(mapDir, "external-highland-procedural");
        string layoutPath = Path.Combine(shapeDirectory, "native-layout.json");
        if (!File.Exists(layoutPath))
            throw new InvalidDataException("Highland procedural rail requires the original ordinary-track layout capture.");
        var data = HighlandProceduralTrackData98.Read(shapeDirectory, MeshReceipt, route);
        const string layoutSha256 = "045479f397457f71789c42089d2d7fe35ba9d6d2a10c3dd0c3f830536ab75879";
        if (declaration.GetProperty("nativeLayoutSha256").GetString() != layoutSha256)
            throw new InvalidDataException("Highland procedural layout fingerprint differs.");
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(layoutPath, 1024 * 1024, layoutSha256));
        if (route.HighlandCurves98 is not { } curves || !curves.TryGetValue(Handle, out var physical))
            throw new InvalidDataException("Highland native track bank has no saved procedural curve.");
        var render = HighlandRenderCurve98.Read(shapeDirectory, declaration.GetProperty("renderCurveSha256").GetString(), physical);
        return FromNativeLayout(route, data, render, document.RootElement);
    }

    internal static HighlandProceduralTrackPlan98 FromNativeLayout(AuthoredRouteData route, HighlandProceduralTrackData98 source,
        HighlandStoredCurve98 curve, JsonElement layout)
    {
        if (route.Sha256 != Graph || layout.GetProperty("renderCurveSha256").GetString() != HighlandRenderCurve98.Sha256 ||
            layout.GetProperty("schema").GetString() != "trainzlab-highland-procedural-native-layout/2" ||
            layout.GetProperty("trackSha256").GetString() != Graph || layout.GetProperty("meshReceiptSha256").GetString() != MeshReceipt ||
            layout.GetProperty("sourceLink").GetUInt32() != Handle)
            throw new InvalidDataException("The native Highland render layout has another source owner.");
        var configs = source.SourceConfigs;
        var parent = configs.GetProperty(Parent);
        var attached = parent.GetProperty("attached-splines");
        var keys = new HashSet<string>(StringComparer.Ordinal) { "track", "endcap-prev", "endcap-next" };
        keys.UnionWith(attached.EnumerateObject().Select(row => row.Name));
        var owners = new List<Owner>(keys.Count);
        foreach (var row in layout.GetProperty("owners").EnumerateObject())
        {
            if (!keys.Remove(row.Name)) throw new InvalidDataException("Unexpected or repeated Highland render owner.");
            JsonElement config = parent;
            float offset = 0f;
            string slot = row.Name;
            if (attached.TryGetProperty(row.Name, out var attachment))
            {
                if (attachment.GetProperty("visual-only")[0].GetInt32() != 1 || attachment.GetProperty("use-same-direction")[0].GetInt32() != 1)
                    throw new InvalidDataException("Highland expects the authored same-direction visual attachments.");
                offset = Scalar(attachment, "lateral-offset");
                string family = attachment.GetProperty("spline-kuid").GetProperty("kuid").GetString()!;
                config = configs.EnumerateObject().Single(value => value.Name.StartsWith(family + ":", StringComparison.Ordinal)).Value;
                slot = "track";
            }

            var seats = row.Value.GetProperty("seats").EnumerateArray().Select(value => ReadSeat(value, curve.Curve.Length, 0)).ToArray();
            if (seats.Length is < 1 or > 128 || seats.Zip(seats.Skip(1), (a, b) => a.Seat.Last == b.Seat.First).Any(equal => !equal) ||
                slot == "track" && (seats[0].Seat.First != 0f || seats[^1].Seat.Last != curve.Curve.Length) ||
                slot != "track" && seats.Length != 1)
                throw new InvalidDataException("The Highland native repeat or endcap layout is incomplete.");
            var definition = config.GetProperty(slot);
            if (definition.TryGetProperty("coordinate-transformation", out _) ||
                definition.TryGetProperty("adjust-height-to-ground-threshold", out _) ||
                definition.TryGetProperty("adjust-height-to-ground-offset", out _) ||
                OptionalScalar(definition, "adjust-cross-section-to-ground") != 0f ||
                OptionalScalar(definition, "follows-spline-gradient") != 0f ||
                OptionalScalar(definition, "follows-ground-height-at-ends-of-mesh") != 0f ||
                OptionalScalar(definition, "dont-scale-mesh-to-fit-length") != 0f)
                throw new InvalidDataException("Highland's original ordinary mesh requires a different stitch owner.");
            float before = OptionalScalar(definition, "spacing-length-before");
            float after = OptionalScalar(definition, "spacing-length-after");
            if (!float.IsFinite(before) || !float.IsFinite(after) || before < 0f || after < 0f)
                throw new InvalidDataException("Highland's original ordinary mesh spacing differs.");
            if (slot == "endcap-prev" && seats[0].Seat.Last != 0f || slot == "endcap-next" && seats[0].Seat.First != curve.Curve.Length)
                throw new InvalidDataException("The Highland endcap lost its authored outer endpoint.");
            var tree = ReadTree(definition.GetProperty("track-lod-tree"), config.GetProperty("mesh-table"), source.Meshes);
            foreach (var seat in seats) ValidateSplits(tree, seat);
            owners.Add(new(row.Name, tree, ExternalRouteSeasonSelector98.Read(config.GetProperty("season-selector")),
                offset, before, after, seats));
        }
        if (keys.Count != 0) throw new InvalidDataException("Missing Highland ballast, attachment or endcap layout.");
        float altitude = layout.GetProperty("originAltitude").GetSingle(), snow = layout.GetProperty("snowLine").GetSingle();
        if (!float.IsFinite(altitude) || !float.IsFinite(snow)) throw new InvalidDataException("Invalid authored Highland climate.");
        return new(source, curve, owners.ToArray(), altitude, snow);
    }

    private static Placement ReadSeat(JsonElement value, float sourceLength, int depth)
    {
        float[] a = value.GetProperty("arc").EnumerateArray().Select(n => n.GetSingle()).ToArray();
        if (a.Length != 3 || a.Any(n => !float.IsFinite(n)) || a[0] < -20f || a[1] > sourceLength + 20f ||
            !(a[0] < a[1]) || !(a[2] > 0f) || depth > 4)
            throw new InvalidDataException("Invalid original Highland render seat.");
        var splits = new Dictionary<int, Placement[]>();
        if (value.TryGetProperty("splits", out var split))
            foreach (var child in split.EnumerateObject())
            {
                // TRS22 0x1650800 rounds a chord-based count and clamps it
                // to the configured subdivision limit at 0x16508be.
                int maximum = child.Name is "2" ? 2 : child.Name is "4" ? 4 : 0;
                int count = child.Value.GetArrayLength();
                if (count < 1 || count > maximum) throw new InvalidDataException("Invalid Highland native subdivision count.");
                var parts = child.Value.EnumerateArray().Select(part => ReadSeat(part, sourceLength, depth + 1)).ToArray();
                if (parts[0].Seat.First != a[0] || parts[^1].Seat.Last != a[1] ||
                    parts.Zip(parts.Skip(1), (x, y) => x.Seat.Last == y.Seat.First).Any(equal => !equal))
                    throw new InvalidDataException("The Highland native subdivision does not cover its original seat.");
                splits.Add(maximum, parts);
            }
        return new(new(a[0], a[1], a[2]), splits);
    }

    private static void ValidateSplits(Node node, Placement seat)
    {
        if (node.Split == 1) { ValidateChildren(seat); return; }
        if (!seat.Splits.TryGetValue(node.Split, out var pieces))
            throw new InvalidDataException("Original Highland render layout is missing an authored subdivision.");
        foreach (var piece in pieces) ValidateChildren(piece);

        void ValidateChildren(Placement piece)
        {
            if (node.High is { } high) ValidateSplits(high, piece);
            if (node.Low is { } low) ValidateSplits(low, piece);
        }
    }

    private static float Scalar(JsonElement obj, string key) => obj.GetProperty(key)[0].GetSingle();

    private static float OptionalScalar(JsonElement obj, string key)
        => obj.TryGetProperty(key, out var value) ? value[0].GetSingle() : 0f;

    private static Node ReadTree(JsonElement value, JsonElement meshes, IReadOnlyDictionary<string, HighlandProceduralMeshPart98[]> shapes)
    {
        if (value.EnumerateObject().Any(entry => entry.Name is not ("mesh" or "lod-distance" or "lod-length" or
            "lod-season-index" or "subdivisions" or "high-detail" or "low-detail")))
            throw new InvalidDataException("Unsupported original Highland LOD selector.");
        string? mesh = null;
        if (value.TryGetProperty("mesh", out var name))
        {
            mesh = meshes.GetProperty(name.GetString()!).GetProperty("mesh").GetString()!.ToLowerInvariant();
            if (!shapes.ContainsKey(mesh)) throw new InvalidDataException("Original Highland LOD mesh has no verified geometry.");
        }
        float? distance = value.TryGetProperty("lod-distance", out var d) ? d[0].GetSingle() : null;
        float? length = value.TryGetProperty("lod-length", out var l) ? l[0].GetSingle() : null;
        int? season = value.TryGetProperty("lod-season-index", out var s) ? s[0].GetInt32() : null;
        int split = value.TryGetProperty("subdivisions", out var splitValue) ? splitValue[0].GetInt32() : 1;
        if (split is < 1 or > 4 || distance is float x && (!(x > 0f) || !float.IsFinite(x)) ||
            length is float y && (!(y > 0f) || !float.IsFinite(y)))
            throw new InvalidDataException("Invalid authored Highland LOD bound.");
        int modes = (distance.HasValue ? 1 : 0) + (length.HasValue ? 1 : 0) + (season.HasValue ? 1 : 0);
        var high = Child("high-detail");
        var low = Child("low-detail");
        if (modes > 1 || (modes == 1) != (high is not null || low is not null) || mesh is not null && modes != 0)
            throw new InvalidDataException("Inconsistent authored Highland LOD node.");
        return new(mesh, distance, length, season, split, high, low);

        Node? Child(string key) => value.TryGetProperty(key, out var child) ? ReadTree(child, meshes, shapes) : null;
    }

    internal IEnumerable<VisualPart> Select(ExternalSplineLodView98 view, float? snowLine, LodHistory history)
    {
        foreach (var owner in _owners)
            foreach (var seat in owner.Seats)
                foreach (var part in SelectNode(owner, owner.Tree, seat, view, snowLine ?? _snowLine, history))
                    yield return part;
        history.Advance();
    }

    private IEnumerable<VisualPart> SelectNode(Owner owner, Node node, Placement seat, ExternalSplineLodView98 view,
        float snowLine, LodHistory history)
    {
        IEnumerable<Placement> placements = node.Split == 1 ? new[]{seat} : seat.Splits[node.Split];
        foreach (var place in placements)
        {
            var slice = place.Seat;
            if (node.Mesh is { } file)
            {
                foreach (var part in _source.Meshes[file])
                {
                    // TRS22 0x1668cc7 / 0x1668fba use the selected model's negative Y bound.
                    float denominator = owner.Before + part.LongitudinalBound;
                    denominator += owner.After;
                    float scale = slice.Span / denominator;
                    float start = slice.First + owner.Before * scale;
                    float width = slice.Span - (owner.Before + owner.After) * scale;
                    yield return new(owner.Name, file, part, slice, owner.Offset, start, width);
                }
                continue;
            }
            Vector3 a = Point(slice.First, owner.Name), b = Point(slice.Last, owner.Name);
            byte season = owner.Season.Select(0f, (a.Y + b.Y) * .5f + _originAltitude >= snowLine);
            bool detailed = node.Distance is float far ?
                history.Choose(owner.Name, node, slice, ExternalSplineLodDraw98.DistanceSquared(a, b, view.Eye) *
                    view.DistanceScale * view.DistanceScale, far * far, view.MinimumDistanceSquared) :
                node.Length is float length ? (b - a).LengthSquared < length * length : node.Season is int threshold && season >= threshold;
            var branch = detailed ? node.High : node.Low;
            if (branch is not null)
                foreach (var part in SelectNode(owner, branch, place, view, snowLine, history)) yield return part;
        }
    }

    private Vector3 Point(float arc, string? capOwner = null)
    {
        var curve = _curve.Curve;
        float at = Math.Clamp(arc, 0f, curve.Length);
        Vector3 p;
        if (capOwner == "endcap-prev" && at == 0f)
            p = PreviousCapOrigin + PreviousCapTangent * arc;
        else if (capOwner == "endcap-next" && at == curve.Length)
            p = NextCapOrigin + NextCapTangent * (arc == at + NextCapSpan ? NextCapSpan : arc - at);
        else
        {
            p = curve.PositionAt(at);
            if (arc != at) p += curve.PlanarTangentAt(at) * (arc - at);
        }
        return new(p.X + (short)_curve.Sector * 720f, p.Z, -(p.Y + (short)(_curve.Sector >> 16) * 720f));
    }

    internal (float[] Vertices, float[] Tangents, Vector3 Min, Vector3 Max) Stitch(VisualPart visual, TerrainData terrain)
    {
        float[] input = visual.Part.Vertices, tangents = visual.Part.Tangents;
        var v = new float[input.Length];
        var t = new float[tangents.Length];
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        int count = input.Length / MeshData.VertexStrideFloats;
        for (int i = 0; i < count; i++)
        {
            int at = i * MeshData.VertexStrideFloats, tangent = i * 3;
            float along = visual.MeshStart + (input[at + 2] / visual.Part.LongitudinalBound) * visual.MeshSpan;
            Vector3 direction = NativeVehicleRenderPlacement.ToRender(_curve.Curve.PlanarTangentAt(along));
            Vector3 across = Vector3.Cross(Vector3.UnitY, direction);
            Vector3 middle = Point(along, visual.Owner), p = middle + across * (visual.Offset + input[at]);
            // The authored zero cross-section flag and native initialized ground mode
            // sample height at the spline center, then retain the source vertex height.
            p.Y = terrain.SampleNativeSurveyorHeight98(middle.X, middle.Z) ??
                throw new InvalidDataException("A projected Highland vertex leaves admitted ground.");
            p.Y += input[at + 1];
            Write(v, at, p);
            Write(v, at + 3, across * input[at + 3] + Vector3.UnitY * input[at + 4] + direction * input[at + 5]);
            v[at + 6] = input[at + 6];
            v[at + 7] = input[at + 7];
            Write(t, tangent, across * tangents[tangent] + Vector3.UnitY * tangents[tangent + 1] + direction * tangents[tangent + 2]);
            min = Vector3.ComponentMin(min, p);
            max = Vector3.ComponentMax(max, p);
        }
        return (v, t, min, max);

        static void Write(float[] values, int at, Vector3 v) { values[at] = v.X; values[at + 1] = v.Y; values[at + 2] = v.Z; }
    }
}
