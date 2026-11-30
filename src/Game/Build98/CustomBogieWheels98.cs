using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Rendering-only rolling for specific stock meshes that have no original KIN.
// The triangle partitions and contact radii come from the stock PM geometry.
internal static class CustomBogieWheels98
{
    private sealed record Group(float Y, float Z, float Radius, int[] Triangles);
    private sealed record Recipe(byte[] IndexHash, Group[] Groups);
    internal sealed record Piece(uint[] Indices, Vector3 Centre, float Radius)
    {
        internal Matrix4 Pose(double travel)
        {
            if (Radius == 0) return Matrix4.Identity;
            float angle = (float)(travel / Radius % Math.Tau);
            return Matrix4.CreateTranslation(-Centre) * Matrix4.CreateRotationX(angle) *
                Matrix4.CreateTranslation(Centre);
        }
    }

    private static readonly Lazy<Dictionary<int, Recipe>> Recipes = new(Read);

    internal static bool Contains(int meshId) => Recipes.Value.ContainsKey(meshId);

    internal static Piece[]? Split(int meshId, MeshData source)
    {
        if (!BitConverter.IsLittleEndian || !Recipes.Value.TryGetValue(meshId, out var recipe) ||
            !SHA256.HashData(MemoryMarshal.AsBytes(source.Indices.AsSpan())).AsSpan().SequenceEqual(recipe.IndexHash))
            return null;

        var wheels = new List<Piece>(recipe.Groups.Length + 1);
        var used = new bool[source.TriangleCount];
        foreach (var group in recipe.Groups)
        {
            var indices = new uint[group.Triangles.Length * 3];
            for (int i = 0; i < group.Triangles.Length; i++)
            {
                int triangle = group.Triangles[i];
                if ((uint)triangle >= (uint)used.Length || used[triangle])
                    throw new InvalidDataException("Custom wheel triangle partition is invalid.");
                used[triangle] = true;
                source.Indices.AsSpan(triangle * 3, 3).CopyTo(indices.AsSpan(i * 3));
            }
            wheels.Add(new(indices, new(0, group.Y, group.Z), group.Radius));
        }

        var frame = new List<uint>();
        for (int triangle = 0; triangle < used.Length; triangle++)
            if (!used[triangle])
            {
                int index = triangle * 3;
                frame.Add(source.Indices[index]);
                frame.Add(source.Indices[index + 1]);
                frame.Add(source.Indices[index + 2]);
            }
        if (frame.Count > 0) wheels.Add(new(frame.ToArray(), Vector3.Zero, 0));
        return wheels.ToArray();
    }

    private static Dictionary<int, Recipe> Read()
    {
        using var stream = typeof(CustomBogieWheels98).Assembly.GetManifestResourceStream("TrainzLab.CustomBogieWheels98.json")
            ?? throw new InvalidDataException("Custom wheel geometry data is missing.");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-custom-bogie-wheels/1")
            throw new InvalidDataException("Unknown custom wheel geometry schema.");
        var recipes = new Dictionary<int, Recipe>();
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
        {
            var groups = mesh.GetProperty("groups").EnumerateArray().Select(group => new Group(
                group.GetProperty("pivotY").GetSingle(), group.GetProperty("pivotZ").GetSingle(),
                group.GetProperty("radius").GetSingle(),
                group.GetProperty("triangles").EnumerateArray().Select(t => t.GetInt32()).ToArray())).ToArray();
            recipes.Add(mesh.GetProperty("meshId").GetInt32(),
                new(Convert.FromHexString(mesh.GetProperty("indexSha256").GetString()!), groups));
        }
        return recipes;
    }
}
