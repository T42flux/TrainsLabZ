using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Small geometric font for the source portal's red editor label.</summary>
internal static class WorldLabel
{
    public static Mesh CreatePortalText()
    {
        string[] glyphs = {
            "11110/10001/10001/11110/10000/10000/10000", // P
            "01110/10001/10001/10001/10001/10001/01110", // O
            "11110/10001/10001/11110/10100/10010/10001", // R
            "11111/00100/00100/00100/00100/00100/00100", // T
            "01110/10001/10001/11111/10001/10001/10001", // A
            "10000/10000/10000/10000/10000/10000/11111", // L
            "00000/00000/00000/00000/00000/00000/00000", // space
            "11111/10000/10000/11110/10000/10000/11111", // E
            "10001/11001/11001/10101/10011/10011/10001", // N
            "10001/10001/01010/00100/00100/00100/00100", // Y
        };
        string letters = "PORTAL ENY", text = "PORTAL ENTRY";
        var vertices = new List<float>(); var indices = new List<uint>();
        const float pixel = 0.1f;
        for (int c = 0; c < text.Length; c++)
        {
            string[] rows = glyphs[letters.IndexOf(text[c])].Split('/');
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                {
                    if (rows[y][x] != '1') continue;
                    uint first = (uint)(vertices.Count / 8);
                    float px = (c * 6 + x - text.Length * 3) * pixel;
                    float py = (6 - y) * pixel;
                    foreach (Vector2 corner in new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) })
                        vertices.AddRange(new[] { px + corner.X * pixel, py + corner.Y * pixel, 0f, 0f, 0f, 1f, 0f, 0f });
                    indices.AddRange(new[] { first, first+1, first+2, first, first+2, first+3 });
                }
        }
        return Mesh.Create(vertices.ToArray(), indices.ToArray(), 8, PrimitiveType.Triangles);
    }
}
