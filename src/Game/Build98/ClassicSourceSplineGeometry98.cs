using System.Text;

namespace TrainzLab.Assets;

/// <summary>Binds authored rigid spline modules to the existing portable spline geometry bank.</summary>
internal static class ClassicSourceSplineGeometry98
{
    internal sealed record Piece(int id, string file, double length);
    internal sealed record Result(Dictionary<string, List<Piece>> Roles, byte[] Meshes,
        IReadOnlyList<ClassicSourceSceneryMaterials98.Row> Materials, IReadOnlyDictionary<string, byte[]> Textures);

    internal static Result Prepare(Dictionary<string, byte[]> files, string assetName, string body,
        string? initiator, string? divider, string? terminator, int availablePackageBytes,
        CancellationToken cancellation, bool allowAuthoredWorldTerms = true,
        ClassicSourceGroundTextures98.RawSpline.DistanceLod98? distanceLod = null, bool allowDiffuseLighting = false) =>
        PrepareModules(files, assetName, body, initiator, divider, terminator, availablePackageBytes,
            cancellation, allowAuthoredWorldTerms, distanceLod, unlitSpline: false, allowDiffuseLighting);

    internal static Result PrepareUnlit(Dictionary<string, byte[]> files, string assetName, string body,
        string? initiator, string? divider, string? terminator, int availablePackageBytes, CancellationToken cancellation) =>
        PrepareModules(files, assetName, body, initiator, divider, terminator, availablePackageBytes,
            cancellation, allowAuthoredWorldTerms: false, distanceLod: null, unlitSpline: true);

    private static Result PrepareModules(Dictionary<string, byte[]> files, string assetName, string body,
        string? initiator, string? divider, string? terminator, int availablePackageBytes, CancellationToken cancellation,
        bool allowAuthoredWorldTerms, ClassicSourceGroundTextures98.RawSpline.DistanceLod98? distanceLod,
        bool unlitSpline, bool allowDiffuseLighting = false)
    {
        cancellation.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(body))
            throw new InvalidDataException("Classic spline needs an authored body mesh reference.");

        var materials = new ClassicSourceSceneryMaterials98(files, cancellation);
        var roles = new Dictionary<string, List<Piece>>(StringComparer.Ordinal);
        var parts = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();
        var source = new List<(string Role, string? Reference)> { ("body", body), ("initiator", initiator),
            ("divider", divider), ("terminator", terminator) };
        if (distanceLod is not null)
            foreach (var (slot, reference) in distanceLod.References)
                if (slot != distanceLod.Preview) source.Add((distanceLod.Role(slot), reference));
        long packedBytes = 16;
        int meshBudget = Math.Min(availablePackageBytes, ClassicStaticIm98.MaximumMemberBytes);
        foreach (var (role, reference) in source)
        {
            if (reference is null) continue;
            cancellation.ThrowIfCancellationRequested();
            string relative = ClassicSourceGroundTextures98.ResolveRelative(reference, "");
            string member = ClassicStaticIm98.ResolveMember(files, relative, "spline");
            var pieces = new List<Piece>();
            roles.Add(role, pieces);
            long remaining = Math.Min(meshBudget, (long)availablePackageBytes - materials.TextureBytes) - packedBytes;
            if (remaining <= 0)
                throw new InvalidDataException("Classic spline meshes and textures exceed the portable package limits.");
            foreach (var geometry in ClassicStaticIm98.ReadBounded(files[member], member, (int)remaining, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();
                var (index, materialName) = materials.AddSpline(geometry.Material.Span, member,
                    allowAuthoredWorldTerms, unlitSpline, allowDiffuseLighting);
                string label = assetName + "/" + materialName;
                packedBytes += 20 + Encoding.UTF8.GetByteCount(label) + 4L * (geometry.Vertices.Length + (long)geometry.Indices.Length);
                if (parts.Count >= ClassicStaticIm98.MaximumParts || packedBytes > meshBudget ||
                    packedBytes + materials.TextureBytes > availablePackageBytes)
                    throw new InvalidDataException("Classic spline meshes and textures exceed the portable package limits.");
                pieces.Add(new(parts.Count, member, LongitudinalLength(geometry.Vertices, member, cancellation)));
                parts.Add((geometry, index, label));
            }
        }
        return new(roles, ClassicStaticIm98.Pack(parts), materials.Rows, materials.Textures);
    }

    private static double LongitudinalLength(float[] vertices, string member, CancellationToken cancellation)
    {
        // The rigid IM reader has already mapped source (x,y,z) to world (x,z,-y).
        float minimum = vertices[2], maximum = minimum;
        for (int i = 0; i < vertices.Length; i += ClassicStaticIm98.VertexWidth)
        {
            if ((i & 0x7fff) == 0) cancellation.ThrowIfCancellationRequested();
            float value = vertices[i + 2];
            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }
        double length = (double)maximum - minimum;
        return float.IsFinite((float)length) ? length :
            throw new InvalidDataException("Classic spline longitudinal extent exceeds binary32 at " + member);
    }
}
