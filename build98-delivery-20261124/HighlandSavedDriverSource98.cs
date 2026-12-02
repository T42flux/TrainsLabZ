using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal bool HighlandSavedRoster98 { get; private set; }

    internal SceneAssets WithHighlandSavedDriverSource98(SurveyorAuthoringDocument93 document, string originalBundle)
    {
        if (document.HighlandEndpoints98 is null && document.HighlandRoster98 is null) return this;
        if (MapId != HighlandProfile4Placement98.Map || HighlandProfile498 is null ||
            NativeCompletion93 is not null || UserTrackInput93 is not null || UserTerrainHeight93 is not null ||
            NativeRemainingPlan93 is not null || AuthoredRoute is not { } original ||
            original.Sha256 != HighlandProfile4Placement98.TrackSha)
            throw new InvalidDataException("Saved Highland edits require the original partitioned route and authored roster.");

        var authoring = new SurveyorAuthoring93(document, allowRoute: false, allowSession: false);
        string map = Path.Combine(AssetsDir, "maps", MapId);
        var prepared = this;
        if (document.HighlandEndpoints98 is { } endpoints)
        {
            byte[] raw = PreparedLocalVehicleStore98.Read(Path.Combine(map, "authored_route.trk"),
                1024 * 1024, HighlandProfile4Placement98.TrackSha);
            var current = original.WithHighlandEndpointMoves98(raw, endpoints);
            prepared = ProjectHighlandSavedEndpoints98(original, current, endpoints);
        }
        if (document.HighlandRoster98 is not null)
        {
            string source = Path.Combine(map, HighlandProfile4Session98.Bank);
            byte[] profile = PreparedLocalVehicleStore98.Read(Path.Combine(source, "profile.dat"), 64 * 1024,
                HighlandProfile4Placement98.ProfileSha);
            byte[] entry = PreparedLocalVehicleStore98.Read(Path.Combine(source, "entry.json"), 64 * 1024,
                HighlandProfile4Placement98.EntrySha);
            byte[] layers = PreparedLocalVehicleStore98.Read(Path.Combine(originalBundle, "session", "profile.lyr"),
                64 * 1024, "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d");
            var roster = new SurveyorHighlandRoster98(original, profile, entry, layers, authoring);
            prepared = HighlandProfile4Session98.Apply(prepared, roster);
            prepared.HighlandSavedRoster98 = true;
        }
        return prepared;
    }

    private SceneAssets ProjectHighlandSavedEndpoints98(AuthoredRouteData original, AuthoredRouteData current,
        IReadOnlyList<SurveyorHighlandEndpointMove98> endpoints)
    {
        var affected = endpoints.SelectMany(edit => edit.AffectedHandles).ToHashSet();
        if (Consists.SelectMany(train => train.Vehicles).Any(car =>
            car.AuthoredSeed is { } seed && (affected.Contains(seed.Handle) || affected.Contains(seed.ResolvedHandle))))
            throw new InvalidDataException("A saved Highland endpoint would change an authored vehicle's occupied span.");

        var replacements = new Dictionary<string, Dictionary<int, Vector3>>(StringComparer.Ordinal);
        var currentHandles = new List<LinkHandle>(LinkHandles.Count);
        foreach (var handle in LinkHandles)
        {
            if (!affected.Contains(handle.Handle))
            {
                currentHandles.Add(handle);
                continue;
            }
            var track = HighlandDriverTrackClass98(handle.Class);
            var link = original.Links[handle.Handle];
            var before = original.HighlandCurves98![handle.Handle];
            var after = current.HighlandCurves98![handle.Handle];
            if (handle.Kind != "tSkt" || handle.KnotA != link.Start || handle.KnotB != link.End ||
                handle.Kuid != link.Kuid || handle.LengthM != before.Curve.Length ||
                !SourceLinkPaths.TryGetValue(handle.Handle, out var path) || path.Length != 129 ||
                path.Any(id => (uint)id >= (uint)track.VertexCount))
                throw new InvalidDataException("The Highland edit lost its original Driver spline path: " + handle.Handle);

            if (!replacements.TryGetValue(handle.Class, out var points))
                replacements.Add(handle.Class, points = new());
            for (int i = 0; i < path.Length; i++)
            {
                int vertex = path[i];
                Vector3 oldPoint = HighlandPathSample98(original, link, before, i);
                Vector3 newPoint = HighlandPathSample98(current, link, after, i);
                if (track.Vertex(vertex) != oldPoint ||
                    (!points.TryAdd(vertex, newPoint) && points[vertex] != newPoint))
                    throw new InvalidDataException("A saved Highland spline sample lost its source vertex or weld.");
            }
            var a = points[path[0]];
            var b = points[path[^1]];
            currentHandles.Add(new LinkHandle { Handle = handle.Handle, Kind = handle.Kind, Class = handle.Class,
                Kuid = handle.Kuid, KnotA = handle.KnotA, KnotB = handle.KnotB,
                A = [a.X, a.Y, a.Z], B = [b.X, b.Y, b.Z], LengthM = after.Curve.Length,
                IsCollapsedRailConnector98 = handle.IsCollapsedRailConnector98 });
        }
        if (currentHandles.Count(row => affected.Contains(row.Handle)) != affected.Count)
            throw new InvalidDataException("A saved Highland spline has no Driver render owner.");
        foreach (var handle in LinkHandles)
        {
            if (affected.Contains(handle.Handle) || !replacements.TryGetValue(handle.Class, out var points)) continue;
            var track = HighlandDriverTrackClass98(handle.Class);
            if (SourceLinkPaths[handle.Handle].Any(id => points.TryGetValue(id, out var point) && track.Vertex(id) != point))
                throw new InvalidDataException("A saved Highland spline would move a vertex outside its verified closure.");
        }

        var result = (SceneAssets)MemberwiseClone();
        result.originalRouteTrack93 = current;
        result.originalTrackLinks93 = currentHandles;
        // Live native preparation mutates rail positions. Give the edited
        // view its own buffer even when the edit changes a non-rail spline.
        result.originalTrackHeight93 = ProjectTrack("rail", Track);
        result.originalRoads93 = ProjectIfChanged("road", Roads);
        result.originalFences93 = ProjectIfChanged("fence", Fences);
        result.originalWires93 = ProjectIfChanged("wire", Wires);
        result.originalTrees93 = ProjectIfChanged("trees", Trees);
        result.originalOtherTrack98 = ProjectIfChanged("other", Other);
        return result;

        TrackData? ProjectIfChanged(string kind, TrackData? track) => replacements.ContainsKey(kind)
            ? ProjectTrack(kind, HighlandDriverTrackClass98(kind)) : track;

        TrackData ProjectTrack(string kind, TrackData track)
        {
            var vertices = (float[])track.Vertices.Clone();
            if (replacements.TryGetValue(kind, out var points))
                foreach (var (index, p) in points)
                {
                    int offset = index * TrackData.VertexStrideFloats;
                    vertices[offset] = p.X;
                    vertices[offset + 1] = p.Y;
                    vertices[offset + 2] = p.Z;
                }
            return AssetLoader.TrackFromBuffers98(vertices, track.Edges, track.Junctions);
        }
    }

    private TrackData HighlandDriverTrackClass98(string kind) => (kind switch
    {
        "rail" => Track, "road" => Roads, "fence" => Fences, "wire" => Wires, "trees" => Trees, "other" => Other,
        _ => null
    }) ?? throw new InvalidDataException("Missing Highland Driver spline class: " + kind);

    private static Vector3 HighlandPathSample98(AuthoredRouteData route, AuthoredRouteLink link,
        HighlandStoredCurve98 curve, int index)
    {
        if (index == 0 || index == 128)
        {
            var knot = route.Knots[index == 0 ? link.Start : link.End].Point;
            return HighlandWorldPoint98(knot.Position, knot.Sector);
        }
        return HighlandWorldPoint98(curve.Curve.Evaluate(index / 128f), curve.Sector);
    }

    private static Vector3 HighlandWorldPoint98(Vector3 point, uint sector)
        => new(point.X + (short)sector * 720f, point.Z, -(point.Y + (short)(sector >> 16) * 720f));
}
