using System.Runtime.CompilerServices;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Partition a ground-projected spline face at the actual terrain
/// triangle boundaries. Subdivision by an arbitrary distance cannot stop a
/// face from cutting below a terrain ridge or cell diagonal.</summary>
internal static class TerrainSplineConformer
{
    internal readonly record struct Vertex(Vector3 Position, Vector3 Normal,
        Vector2 Uv, float GroundOffset);
    private sealed record Section(SectionInfo Source, float X, float Z,
        bool ColumnX, float ColumnStep, bool RowX, float RowStep,
        float MinX, float MaxX, float MinZ, float MaxZ);
    private sealed record LayoutIndex(IReadOnlyDictionary<(int, int), Section[]> Sections);
    private static readonly ConditionalWeakTable<TerrainData, LayoutIndex> Layouts = new();

    /// <summary>Loaded portions follow their terrain planes. Portions outside
    /// loaded boards retain the input face; they are never discarded.</summary>
    internal static bool Emit(TerrainData terrain, Vertex a, Vertex b, Vertex c,
        Action<Vertex, Vertex, Vertex> emit)
    {
        double originalArea = Math.Abs(Cross(a.Position, b.Position, c.Position));
        if (originalArea < 1e-9) return false;
        float minX = MathF.Min(a.Position.X, MathF.Min(b.Position.X, c.Position.X));
        float maxX = MathF.Max(a.Position.X, MathF.Max(b.Position.X, c.Position.X));
        float minZ = MathF.Min(a.Position.Z, MathF.Min(b.Position.Z, c.Position.Z));
        float maxZ = MathF.Max(a.Position.Z, MathF.Max(b.Position.Z, c.Position.Z));
        var fragments = new List<(Vertex A, Vertex B, Vertex C)>();
        var uncovered = new List<List<Vertex>> { new() { a, b, c } };
        var planes = new List<(Vector3 A, Vector3 B, Vector3 C)>();
        double covered = 0;
        var nearby = new HashSet<Section>();
        var layout = Layouts.GetValue(terrain, Layout);
        for (int x = (int)MathF.Floor(minX / 720); x <= (int)MathF.Floor(maxX / 720); x++)
            for (int z = (int)MathF.Floor(minZ / 720); z <= (int)MathF.Floor(maxZ / 720); z++)
                if (layout.Sections.TryGetValue((x, z), out var sections))
                    nearby.UnionWith(sections);
        foreach (Section section in nearby)
        {
            if (maxX <= section.MinX || minX >= section.MaxX ||
                maxZ <= section.MinZ || minZ >= section.MaxZ) continue;
#if TRAINZLAB_SURVEYOR_90S1
            terrain.RecordSplineSection98(section.Source);
#endif
            float U(float x, float z) => (section.ColumnX ? x - section.X : z - section.Z) / section.ColumnStep;
            float W(float x, float z) => (section.RowX ? x - section.X : z - section.Z) / section.RowStep;
            float u0 = U(minX, minZ), u1 = U(maxX, maxZ);
            float w0 = W(minX, minZ), w1 = W(maxX, maxZ);
            int firstColumn = Math.Clamp((int)MathF.Floor(MathF.Min(u0, u1)), 0, 71);
            int lastColumn = Math.Clamp((int)MathF.Floor(MathF.Max(u0, u1)), 0, 71);
            int firstRow = Math.Clamp((int)MathF.Floor(MathF.Min(w0, w1)), 0, 71);
            int lastRow = Math.Clamp((int)MathF.Floor(MathF.Max(w0, w1)), 0, 71);
            for (int row = firstRow; row <= lastRow; row++)
                for (int column = firstColumn; column <= lastColumn; column++)
                    for (int t = 0; t < 2; t++)
                    {
                        int index = section.Source.IndexStart + (row * 72 + column) * 6 + t * 3;
                        Vector3 Read(int i)
                        {
                            int offset = checked((int)terrain.Indices[i] * TerrainData.VertexStrideFloats);
                            return new(terrain.Vertices[offset], terrain.Vertices[offset + 1], terrain.Vertices[offset + 2]);
                        }
                        Vector3 ta = Read(index), tb = Read(index + 1), tc = Read(index + 2);
                        double orientation = Cross(ta, tb, tc);
                        if (Math.Abs(orientation) < 1e-9) continue;
                        var polygon = new List<Vertex> { a, b, c };
                        polygon = Clip(polygon, ta, tb, orientation);
                        polygon = Clip(polygon, tb, tc, orientation);
                        polygon = Clip(polygon, tc, ta, orientation);
                        if (!HasArea(polygon)) continue;
                        planes.Add((ta, tb, tc));
                        // Subtract this terrain triangle from the remaining
                        // source footprint. Each outside half-plane is disjoint
                        // from the subsequent inside portion, so a partial map
                        // boundary keeps exactly its uncovered original pieces.
                        var remaining = new List<List<Vertex>>();
                        foreach (var pending in uncovered)
                        {
                            var inside = pending;
                            foreach (var edge in new[] { (ta, tb), (tb, tc), (tc, ta) })
                            {
                                var outside = Clip(inside, edge.Item1, edge.Item2, -orientation);
                                if (HasArea(outside)) remaining.Add(outside);
                                inside = Clip(inside, edge.Item1, edge.Item2, orientation);
                                if (inside.Count == 0) break;
                            }
                        }
                        uncovered = remaining;
                        Vertex Ground(Vertex v)
                        {
                            double wb = Cross(ta, v.Position, tc) / orientation;
                            double wc = Cross(ta, tb, v.Position) / orientation;
                            float y = (float)(ta.Y + (tb.Y - ta.Y) * wb + (tc.Y - ta.Y) * wc);
                            return v with { Position = new(v.Position.X, y + v.GroundOffset, v.Position.Z) };
                        }
                        Vertex first = Ground(polygon[0]);
                        for (int i = 1; i + 1 < polygon.Count; i++)
                        {
                            Vertex next = Ground(polygon[i]), last = Ground(polygon[i + 1]);
                            double area = Math.Abs(Cross(first.Position, next.Position, last.Position));
                            if (area < 1e-9) continue;
                            covered += area;
                            fragments.Add((first, next, last));
                        }
                    }
        }
        if (fragments.Count == 0) return false;
        float Ulp(float value) => MathF.Abs(MathF.BitIncrement(value) - value);
        float ulp = new[] { a, b, c }.Max(v => MathF.Max(Ulp(v.Position.X), Ulp(v.Position.Z)));
        Vertex GroundBorder(Vertex vertex)
        {
            // A clipped outside polygon shares its border with a grounded
            // inside polygon. Ground that shared boundary vertex as well,
            // retaining the original face only beyond loaded terrain.
            foreach (var plane in planes)
            {
                double den = Cross(plane.A, plane.B, plane.C);
                double wb = Cross(plane.A, vertex.Position, plane.C) / den;
                double wc = Cross(plane.A, plane.B, vertex.Position) / den;
                double tolerance = ulp * 2 * Math.Max((plane.B - plane.A).Length, (plane.C - plane.A).Length) / Math.Abs(den);
                if (wb < -tolerance || wc < -tolerance || wb + wc > 1 + tolerance) continue;
                float y = (float)(plane.A.Y + (plane.B.Y - plane.A.Y) * wb + (plane.C.Y - plane.A.Y) * wc);
                return vertex with { Position = new(vertex.Position.X, y + vertex.GroundOffset, vertex.Position.Z) };
            }
            return vertex;
        }
        foreach (var polygon in uncovered)
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                double area = Math.Abs(Cross(polygon[0].Position, polygon[i].Position, polygon[i + 1].Position));
                if (area < 1e-9) continue;
                covered += area;
                fragments.Add((GroundBorder(polygon[0]), GroundBorder(polygon[i]), GroundBorder(polygon[i + 1])));
            }
        // Intersection vertices use the same float world storage as the scene.
        // Bound their possible area rounding by that storage's ULP and the
        // original perimeter, rather than silently losing an uncovered piece.
        double perimeter = (a.Position - b.Position).Length + (b.Position - c.Position).Length + (c.Position - a.Position).Length;
        if (Math.Abs(covered - originalArea) > Math.Max(1e-6, perimeter * ulp * 8 + originalArea * 1e-5))
            throw new InvalidDataException("Terrain spline partition does not preserve the source face footprint.");
        foreach (var triangle in fragments) emit(triangle.A, triangle.B, triangle.C);
        return fragments.Count != 0;
    }

    private static double Cross(Vector3 a, Vector3 b, Vector3 c) =>
        ((double)b.X - a.X) * ((double)c.Z - a.Z) - ((double)b.Z - a.Z) * ((double)c.X - a.X);

    private static bool HasArea(List<Vertex> polygon)
    {
        double area = 0;
        for (int i = 1; i + 1 < polygon.Count; i++)
            area += Math.Abs(Cross(polygon[0].Position, polygon[i].Position, polygon[i + 1].Position));
        return area >= 1e-9;
    }

    private static List<Vertex> Clip(List<Vertex> input, Vector3 a, Vector3 b, double orientation)
    {
        var output = new List<Vertex>();
        double Side(Vertex vertex) => Cross(a, b, vertex.Position) * (orientation > 0 ? 1 : -1);
        for (int i = 0; i < input.Count; i++)
        {
            Vertex current = input[i], next = input[(i + 1) % input.Count];
            double d0 = Side(current), d1 = Side(next);
            bool inside0 = d0 >= 0, inside1 = d1 >= 0;
            if (inside0) output.Add(current);
            if (inside0 == inside1) continue;
            float t = (float)(d0 / (d0 - d1));
            output.Add(new(Vector3.Lerp(current.Position, next.Position, t),
                Vector3.Lerp(current.Normal, next.Normal, t), Vector2.Lerp(current.Uv, next.Uv, t),
                current.GroundOffset + (next.GroundOffset - current.GroundOffset) * t));
        }
        return output;
    }

    private static LayoutIndex Layout(TerrainData terrain)
    {
        var result = new List<Section>();
        foreach (SectionInfo section in terrain.Sections)
        {
            if (section.VertexCount != 73 * 73) continue;
            int start = section.VertexStart * TerrainData.VertexStrideFloats;
            int column = start + TerrainData.VertexStrideFloats;
            int row = start + 73 * TerrainData.VertexStrideFloats;
            float x = terrain.Vertices[start], z = terrain.Vertices[start + 2];
            bool columnX = MathF.Abs(terrain.Vertices[column] - x) >= MathF.Abs(terrain.Vertices[column + 2] - z);
            bool rowX = MathF.Abs(terrain.Vertices[row] - x) >= MathF.Abs(terrain.Vertices[row + 2] - z);
            float columnStep = columnX ? terrain.Vertices[column] - x : terrain.Vertices[column + 2] - z;
            float rowStep = rowX ? terrain.Vertices[row] - x : terrain.Vertices[row + 2] - z;
            if (columnX == rowX || MathF.Abs(columnStep) < .001f || MathF.Abs(rowStep) < .001f) continue;
            float endX = x + 72 * (columnX ? columnStep : rowStep);
            float endZ = z + 72 * (columnX ? rowStep : columnStep);
            result.Add(new(section, x, z, columnX, columnStep, rowX, rowStep,
                MathF.Min(x, endX), MathF.Max(x, endX), MathF.Min(z, endZ), MathF.Max(z, endZ)));
        }
        var buckets = new Dictionary<(int, int), List<Section>>();
        foreach (Section section in result)
            for (int x = (int)MathF.Floor(section.MinX / 720); x <= (int)MathF.Floor(section.MaxX / 720); x++)
                for (int z = (int)MathF.Floor(section.MinZ / 720); z <= (int)MathF.Floor(section.MaxZ / 720); z++)
                {
                    if (!buckets.TryGetValue((x, z), out var list)) buckets[(x, z)] = list = new();
                    list.Add(section);
                }
        return new(buckets.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
    }
}
