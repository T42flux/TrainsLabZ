namespace TrainzLab.Assets;

internal static class ClassicSourceVehicleTangents98
{
    internal static (ClassicStaticIm98.Part Geometry, uint[][]? Dropped) Prepare(
        ClassicStaticIm98.Part part, string name, int remainingDropRows, CancellationToken cancellation)
    {
        int count = part.Vertices.Length / ClassicStaticIm98.VertexWidth;
        if (part.Tangents is not { } tangents || tangents.Length != count * 3)
            throw new InvalidDataException("Originally bump-mapped part lacks vertex tangents: " + name);

        var remap = new int[count];
        int retained = 0;
        for (int i = 0; i < count; i++)
            remap[i] = float.IsFinite(tangents[i * 3]) && float.IsFinite(tangents[i * 3 + 1]) &&
                float.IsFinite(tangents[i * 3 + 2]) ? retained++ : -1;
        if (retained == count) return (part, null);

        int stride = ClassicStaticIm98.VertexWidth;
        var vertices = new float[retained * stride];
        var compact = new float[retained * 3];
        for (int source = 0; source < count; source++)
        {
            int destination = remap[source];
            if (destination < 0) continue;
            part.Vertices.AsSpan(source * stride, stride).CopyTo(vertices.AsSpan(destination * stride));
            tangents.AsSpan(source * 3, 3).CopyTo(compact.AsSpan(destination * 3));
        }

        var dropped = new List<uint[]>();
        var indices = new uint[part.Indices.Length];
        int written = 0;
        for (int i = 0; i < part.Indices.Length; i += 3)
        {
            if ((i & 0x3fff) == 0) cancellation.ThrowIfCancellationRequested();
            uint a = part.Indices[i], b = part.Indices[i + 1], c = part.Indices[i + 2];
            int ra = remap[a], rb = remap[b], rc = remap[c];
            if (ra >= 0 && rb >= 0 && rc >= 0)
            {
                indices[written++] = (uint)ra;
                indices[written++] = (uint)rb;
                indices[written++] = (uint)rc;
                continue;
            }
            if (!ZeroArea(part.Vertices, (int)a * stride, (int)b * stride, (int)c * stride))
                throw new InvalidDataException("Drawable bump-mapped triangle has nonfinite original tangents: " + name);
            if (dropped.Count == remainingDropRows)
                throw new InvalidDataException("Too many discarded Classic bump triangles to pin in the prepared manifest: " + name);
            dropped.Add([a, b, c]);
        }
        if (written == 0)
            throw new InvalidDataException("Originally bump-mapped part has no retained triangles: " + name);
        Array.Resize(ref indices, written);
        return (part with { Vertices = vertices, Indices = indices, Tangents = compact }, dropped.ToArray());
    }

    private static bool ZeroArea(float[] vertices, int a, int b, int c)
    {
        double bx = (double)vertices[b] - vertices[a], by = (double)vertices[b + 1] - vertices[a + 1],
            bz = (double)vertices[b + 2] - vertices[a + 2];
        double cx = (double)vertices[c] - vertices[a], cy = (double)vertices[c + 1] - vertices[a + 1],
            cz = (double)vertices[c + 2] - vertices[a + 2];
        return by * cz == bz * cy && bz * cx == bx * cz && bx * cy == by * cx;
    }
}
