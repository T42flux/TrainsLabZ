using OpenTK.Mathematics;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// report 32 (fix22): derive the missing yaw for track-attached scenery.
///
/// Root cause: the v2 scenery pipeline writes the special obs records
/// (bOgs signals, 2Ost speed boards / track marks, bOnj levers, rCbo
/// crossings) with a hardcoded <c>rot = 0.0</c> (build_v2_assets.py
/// parse_obs_v2 line "rot": 0.0 - the payload rotation field was never
/// located). Every signal / sign / track mark therefore renders at world yaw
/// 0 regardless of the track it belongs to. JBOm/sbom scenery keeps its
/// parsed rotation; only yaw==0 trackside objects are corrected here.
///
/// Rule (game semantics, same as the GameScript TrackHost used in the VM
/// round): a signal faces the traffic it controls. The traffic direction is
/// the direction in which the signal's track walk finds the first junction
/// (the signal protects the junction ahead / block boundary a train reaches
/// next); the mesh face then points back at the approaching driver
/// (opposite the traffic direction). Where no junction is within
/// <see cref="MaxWalkMeters"/> (plain block sections), the direction is
/// resolved on UK left-hand running: the driver travels on the side the
/// signal stands to the left of. Block signals without a junction are the
/// only case the data cannot decide; the side fallback is documented in the
/// round report. Signage (speed boards, rail ends, point motors, levers)
/// uses the same driver-facing rule; directional markers point along the
/// traffic direction itself.
/// </summary>
public static class TracksideOrientation
{
    /// <summary>Walk cap when looking for the protected junction.</summary>
    public const float MaxWalkMeters = 600f;

    private enum Kind
    {
        None,
        FaceDriver,   // signal, speed board, rail end, point motor, lever
        AlongTraffic, // track direction marker, track mark
    }

    private static Kind Classify(string name)
    {
        if (name.Contains("Signal", StringComparison.Ordinal))
            return Kind.FaceDriver;
        if (name.StartsWith("Tside_Speed", StringComparison.Ordinal) ||
            name.StartsWith("Tside_Rail_End", StringComparison.Ordinal) ||
            name.StartsWith("Tside_Point_Motor", StringComparison.Ordinal) ||
            name.StartsWith("Switch Lever", StringComparison.Ordinal))
            return Kind.FaceDriver;
        if (name.StartsWith("Track Direction Marker", StringComparison.Ordinal) ||
            name.Equals("Track mark", StringComparison.Ordinal))
            return Kind.AlongTraffic;
        return Kind.None;
    }

    /// <summary>
    /// Yaw per placement, degrees, for <see cref="Matrix4.CreateRotationY"/>.
    /// Equals <see cref="SceneryPlacementData.YawDeg"/> except for trackside
    /// objects the pipeline wrote as 0.
    /// </summary>
    public static float[] Resolve(SceneAssets assets,
        IReadOnlyList<SceneryPlacementData> placements, SmoothRailPath? railPath,
        out int corrected, out int viaJunction, out int viaSource)
    {
        corrected = 0;
        viaJunction = 0;
        viaSource = 0;
        var yaws = new float[placements.Count];
        var native = new List<(Vector3 Position, float Yaw)>();
        string sourcePath = Path.Combine(assets.AssetsDir, "maps", assets.MapId,
            "source_orientation.json");
        if (File.Exists(sourcePath))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(sourcePath));
            foreach (JsonElement row in doc.RootElement.GetProperty("instances").EnumerateArray())
            {
                JsonElement p = row.GetProperty("position");
                native.Add((new Vector3(p[0].GetSingle(), p[1].GetSingle(),
                    p[2].GetSingle()), row.GetProperty("yaw").GetSingle()));
            }
        }
        var presentation926=LoadPresentationOrientations926(Path.Combine(assets.AssetsDir,"maps",assets.MapId),placements);
        TrackData track = assets.Track;
        // Baked native TrackCoordinate facings never use the fallback walk.
        // Construct its adjacency only when a mesh actually needs that walk.
        List<int>[]? adjacency = null;

        for (int i = 0; i < placements.Count; i++)
        {
            SceneryPlacementData p = placements[i];
            yaws[i] = p.YawDeg;
            if(assets.NativeRemainingPlan93?.Scenery.MovedTracksidePlacements98.Contains(i) == true) continue;
            if(presentation926.TryGetValue(i,out float sourceYaw926))
            { yaws[i]=sourceYaw926;corrected++;viaSource++;continue; }
            // Explicit source transforms also own a legitimate zero yaw.
            // Do not infer facing from track proximity or local traffic rules.
            if (p.SourceAttached) continue;
            if (p.YawDeg != 0f)
                continue;
            string name = p.MeshId >= 0 && p.MeshId < assets.Meshes.Count
                ? assets.Meshes[p.MeshId].Name : "";
            Kind kind = Classify(name);
            if (kind == Kind.None)
                continue;
            var authored = native.Where(n => (n.Position - p.Position).Length < 0.1f).ToArray();
            if (authored.Length == 1)
            {
                yaws[i] = authored[0].Yaw;
                corrected++;
                viaSource++;
                continue;
            }

            adjacency ??= BuildFallbackAdjacency97f11(track);
            (float distance, int edge, float s, Vector3 projection) =
                NearestRailPoint(track, adjacency, railPath, p.Position);
            if (edge < 0)
                continue;
            Vector3 tangent = railPath is not null
                ? railPath.TangentAt(edge, s)
                : ChordTangent(track, edge);
            tangent.Y = 0f;
            if (tangent.LengthSquared < 1e-8f)
                continue;
            tangent = Vector3.Normalize(tangent);

            float forward = FirstJunctionDistance(track, adjacency, edge, s, +1);
            float backward = FirstJunctionDistance(track, adjacency, edge, s, -1);
            Vector3 traffic;
            bool junctionDecided =
                MathF.Min(forward, backward) < MaxWalkMeters;
            if (junctionDecided)
            {
                traffic = forward <= backward ? tangent : -tangent;
                viaJunction++;
            }
            else
            {
                Vector3 offset = p.Position - projection;
                var left = new Vector3(tangent.Z, 0f, -tangent.X);
                traffic = Vector3.Dot(offset, left) > 0f ? tangent : -tangent;
            }

            Vector3 face = kind == Kind.FaceDriver ? -traffic : traffic;
            yaws[i] = MathF.Atan2(face.X, face.Z) * (180f / MathF.PI);
            corrected++;
        }
        return yaws;
    }

    // Optional presentation-only corrections generated from the saved native
    // TrackCoordinate and analytic tangent. Keep legacy source/save inputs intact.
    internal static Dictionary<int,float> LoadPresentationOrientations926(string directory,
        IReadOnlyList<SceneryPlacementData> placements)
    {
        string path=Path.Combine(directory,"trackside_orientation926.json");
        var result=new Dictionary<int,float>();if(!File.Exists(path))return result;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trackside-presentation-orientation/1")
            throw new InvalidDataException("Unsupported trackside presentation orientation schema.");
        string sourceHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            File.ReadAllBytes(Path.Combine(directory,"source_attachments.json"))));
        if(!sourceHash.Equals(root.GetProperty("sourceAttachmentsSha256").GetString(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Trackside orientation source attachments changed.");
        foreach(var row in root.GetProperty("instances").EnumerateArray())
        {
            float yaw=row.GetProperty("yaw").GetSingle();string? name=row.GetProperty("assetName").GetString();
            if(!float.IsFinite(yaw))throw new InvalidDataException("Nonfinite trackside orientation.");
            foreach(var index in row.GetProperty("placementIndices").EnumerateArray())
            {
                int i=index.GetInt32();
                if(i<0||i>=placements.Count||!placements[i].SourceAttached||placements[i].Name!=name||!result.TryAdd(i,yaw))
                    throw new InvalidDataException("Trackside orientation placement identity mismatch.");
            }
        }
        return result;
    }

    private static List<int>[] BuildFallbackAdjacency97f11(TrackData track)
    {
        var adjacency = new List<int>[track.VertexCount];
        for (int v = 0; v < adjacency.Length; v++) adjacency[v] = new List<int>(2);
        for (int e = 0; e < track.EdgeCount; e++)
        {
            adjacency[(int)track.Edges[e * 2]].Add(e);
            adjacency[(int)track.Edges[e * 2 + 1]].Add(e);
        }
        return adjacency;
    }

    private static Vector3 ChordTangent(TrackData track, int edge)
    {
        Vector3 a = track.Vertex((int)track.Edges[edge * 2]);
        Vector3 b = track.Vertex((int)track.Edges[edge * 2 + 1]);
        Vector3 d = b - a;
        return d.LengthSquared > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitZ;
    }

    /// <summary>Nearest point on the rail graph: (distance, edge, arc s,
    /// world point). Uses the smooth curve when available (report 32), else
    /// chord projection.</summary>
    private static (float, int, float, Vector3) NearestRailPoint(TrackData track,
        List<int>[] adjacency, SmoothRailPath? railPath, Vector3 position)
    {
        float best = float.MaxValue;
        int bestEdge = -1;
        float bestS = 0f;
        Vector3 bestPoint = Vector3.Zero;
        for (int e = 0; e < track.EdgeCount; e++)
        {
            float distance;
            float s;
            Vector3 point;
            if (railPath is not null)
            {
                (distance, s) = railPath.Project(e, position);
                point = railPath.PositionAt(e, s);
            }
            else
            {
                Vector3 a = track.Vertex((int)track.Edges[e * 2]);
                Vector3 b = track.Vertex((int)track.Edges[e * 2 + 1]);
                Vector3 ab = b - a;
                float lengthSq = ab.LengthSquared;
                float t = lengthSq > 1e-9f
                    ? Math.Clamp(Vector3.Dot(position - a, ab) / lengthSq, 0f, 1f)
                    : 0f;
                point = a + ab * t;
                distance = (position - point).Length;
                s = t * MathF.Sqrt(lengthSq);
            }
            if (distance < best)
            {
                best = distance;
                bestEdge = e;
                bestS = s;
                bestPoint = point;
            }
        }
        return (best, bestEdge, bestS, bestPoint);
    }

    /// <summary>Distance from an edge point to the first degree>=3 vertex in
    /// the given edge direction (+1 = toward B), or +inf when none inside
    /// <see cref="MaxWalkMeters"/>. Straightforward chain continuation (only
    /// degree-2 vertices are passed through).</summary>
    private static float FirstJunctionDistance(TrackData track,
        List<int>[] adjacency, int edge, float s, int direction)
    {
        int a = (int)track.Edges[edge * 2];
        int b = (int)track.Edges[edge * 2 + 1];
        float length = (track.Vertex(b) - track.Vertex(a)).Length;
        int vertex = direction > 0 ? b : a;
        float distance = direction > 0 ? length - s : s;
        int previous = edge;
        for (int guard = 0; guard < 20_000; guard++)
        {
            if (adjacency[vertex].Count >= 3)
                return distance;
            if (distance > MaxWalkMeters || adjacency[vertex].Count <= 1)
                return float.PositiveInfinity;
            int next = -1;
            foreach (int candidate in adjacency[vertex])
                if (candidate != previous)
                {
                    next = candidate;
                    break;
                }
            if (next < 0)
                return float.PositiveInfinity;
            int nextA = (int)track.Edges[next * 2];
            int nextB = (int)track.Edges[next * 2 + 1];
            int far = nextA == vertex ? nextB : nextA;
            distance += (track.Vertex(far) - track.Vertex(vertex)).Length;
            previous = next;
            vertex = far;
        }
        return float.PositiveInfinity;
    }
}
