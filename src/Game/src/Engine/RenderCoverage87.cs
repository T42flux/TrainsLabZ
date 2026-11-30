using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Scene-owned immutable authored board domains, not triangle-presence
/// masks. Tunnel cuts and bridge clearances do not punch visibility holes.</summary>
public sealed class RenderCoverage87
{
    // fix6: the draw distance is real culling now (Renderer.Cells927), not a per-pixel board mask.
    public const string SettingsLabel87 = "World draw distance";
    public const string SettingsHelp87 = "Terrain, track, scenery and trees beyond this distance are not drawn. 0 = full world. The simulation keeps running everywhere.";
    private readonly Vector4[] _boards;
    public int Count => _boards.Length;
    public Vector4 this[int i] => _boards[i];

    private RenderCoverage87(Vector4[] boards) { _boards = boards; }

    public static RenderCoverage87 Build(float[] vertices, int stride,
        IEnumerable<(int Start, int Count)> sections)
    {
        if (stride < 3 || vertices.Length % stride != 0)
            throw new InvalidDataException("Invalid authored board vertex stream.");
        var boards = new List<Vector4>();
        foreach (var section in sections)
        {
            if (section.Start < 0 || section.Count <= 0 ||
                (long)section.Start + section.Count > vertices.Length / stride)
                throw new InvalidDataException("Authored board range outside vertex stream.");
            float minX = float.PositiveInfinity, minZ = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxZ = float.NegativeInfinity;
            for (int i = section.Start; i < section.Start + section.Count; i++)
            {
                int v = i * stride;
                float x = vertices[v], z = vertices[v + 2];
                if (!float.IsFinite(x) || !float.IsFinite(z))
                    throw new InvalidDataException("Nonfinite authored board domain.");
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }
            if (minX >= maxX || minZ >= maxZ)
                throw new InvalidDataException("Degenerate authored board domain.");
            boards.Add(new Vector4(minX, minZ, maxX, maxZ));
        }
        return new RenderCoverage87(boards.ToArray());
    }

    public bool Admit(int i, Vector3 eye, float distance)
    {
        if (!float.IsFinite(distance) || distance < 0)
            throw new ArgumentOutOfRangeException(nameof(distance));
        if (distance == 0) return true;
        var board = _boards[i];
        double dx = Math.Max(Math.Max(board.X - eye.X, eye.X - board.Z), 0);
        double dz = Math.Max(Math.Max(board.Y - eye.Z, eye.Z - board.W), 0);
        return dx * dx + dz * dz <= (double)distance * distance;
    }

    // CPU counterpart of the fragment consumer; height deliberately irrelevant.
    public bool Contains(Vector3 point, Vector3 eye, float distance)
    {
        if (distance == 0) return true;
        for (int i = 0; i < Count; i++)
        {
            var b = _boards[i];
            if (Admit(i, eye, distance) && point.X >= b.X && point.X <= b.Z &&
                point.Z >= b.Y && point.Z <= b.W) return true;
        }
        return false;
    }
}
