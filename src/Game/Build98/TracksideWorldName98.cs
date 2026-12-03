using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Supported source name effects and the project-owned block glyph metrics.</summary>
internal sealed record TracksideWorldName98(float Size, Vector4 Color, TracksideWorldName98.Anchor[] Anchors)
{
    internal const string Face = "trainzlab-block";
    internal const string ClassicSwiss = "classic-swiss";
    internal const string ClassicArial = "classic-arial";
    internal string Alias { get; init; } = Face;
    private const float FontScale = .025f;
    private const int Cell = 3, Advance = 6 * Cell, Line = 9 * Cell, MaximumGlyphs = 128;
    internal sealed record Anchor(string Name, float[] Position, float[] Orientation)
    {
        // The portable position is already GL x,z,-y. ATCH axes remain source words.
        internal Matrix4 Frame => new(Axis(0), Axis(3), Axis(6), new(Position[0], Position[1], Position[2], 1));
        private Vector4 Axis(int index) => new(Orientation[index], Orientation[index + 2], -Orientation[index + 1], 0);
    }

    internal static bool ValidColor(float[]? color) => color is { Length: 3 } && color.All(word => word is >= 0 and <= 255);

    internal static TracksideWorldName98 Read(JsonElement row) => ReadName(row, passiveTrackside: false);
    internal static TracksideWorldName98 ReadPassive(JsonElement row) => ReadName(row, passiveTrackside: true);

    private static TracksideWorldName98 ReadName(JsonElement row, bool passiveTrackside)
    {
        if (row.GetProperty("font").GetString() is not { } alias ||
            (passiveTrackside ? ResolvePassiveAlias(alias) : ResolveAlias(alias)) is not { } font ||
            row.GetProperty("binding").GetString() != "name")
            throw new InvalidDataException("Unsupported portable Track Object world name font or binding.");
        var points = row.GetProperty("anchors");
        if (points.GetArrayLength() is < 1 or > 64) throw new InvalidDataException("A world name needs 1–64 authored frames.");
        return Create(row.GetProperty("size").GetSingle(), Vector(row.GetProperty("color"), 3),
            points.EnumerateArray().Select(point => new Anchor(point.GetProperty("name").GetString() ?? "",
                Vector(point.GetProperty("position"), 3), Vector(point.GetProperty("orientation"), 9))).ToList()) with
        {
            Alias = font
        };

        static float[] Vector(JsonElement input, int count) => input.GetArrayLength() == count
            ? input.EnumerateArray().Select(value => value.GetSingle()).ToArray()
            : throw new InvalidDataException("Invalid Track Object name vector extent.");
    }

    internal static TracksideWorldName98 Create(float size, float[] color, List<Anchor> points)
    {
        if (!float.IsFinite(size) || size is <= 0 or > 256 || !ValidColor(color) || points.Count is < 1 or > 64)
            throw new InvalidDataException("A world name needs positive fontsize, finite RGB and bounded authored frames.");
        var ordered = new Anchor[points.Count];
        foreach (var point in points)
        {
            if (!point.Name.StartsWith("a.name", StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(point.Name.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                (uint)index >= (uint)ordered.Length || ordered[index] is not null ||
                point.Name.Length != (index < 10 ? 7 : 8) || point.Position.Length != 3 ||
                point.Orientation.Length != 9 || point.Position.Any(value => !float.IsFinite(value)) ||
                point.Orientation.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("World name ATCH frames must be uniquely numbered from a.name0.");
            float determinant = point.Frame.Determinant;
            if (!float.IsFinite(determinant) || determinant <= 1e-6f)
                throw new InvalidDataException("A world name needs a nondegenerate right-handed authored attachment frame.");
            ordered[index] = point;
        }
        return new(size, new Vector4(color[0] / 255f, color[1] / 255f, color[2] / 255f, 1), ordered);
    }

    internal Matrix4 Model(Anchor anchor, Matrix4 body) => Matrix4.CreateScale(Size * FontScale, Size * FontScale, 1) *
        Matrix4.CreateRotationZ(MathF.PI) * anchor.Frame * body;

    internal static string? ResolveAlias(string? alias)
    {
        if (alias is null || alias.Equals("swiss", StringComparison.OrdinalIgnoreCase) ||
            alias.Equals(ClassicSwiss, StringComparison.OrdinalIgnoreCase)) return ClassicSwiss;
        return alias.Equals(Face, StringComparison.OrdinalIgnoreCase) ? Face : null;
    }

    internal static string? ResolvePassiveAlias(string alias)
    {
        if (alias.Equals("arial", StringComparison.OrdinalIgnoreCase) ||
            alias.Equals(ClassicArial, StringComparison.OrdinalIgnoreCase)) return ClassicArial;
        return ResolveAlias(alias) == ClassicSwiss ? ClassicSwiss : null;
    }

    internal static string ClassicDisplay(string text)
    {
        // ANG1 0x84603c folds only ASCII capitals and bytes at or below space.
        var display = new StringBuilder(Math.Min(text.Length, 1024));
        int bytes = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > 1024) break;
            int code = rune.Value;
            if (code <= ' ') display.Append('_');
            else if (code is >= 'A' and <= 'Z') display.Append((char)(code + ('a' - 'A')));
            else display.Append(rune.ToString());
        }
        return display.ToString();
    }

    internal static string Display(string text)
    {
        if (text.Length <= MaximumGlyphs) return text;
        Rune[] runes = text.EnumerateRunes().Take(MaximumGlyphs + 1).ToArray();
        return runes.Length <= MaximumGlyphs ? text : string.Concat(runes.Take(MaximumGlyphs - 1)) + "…";
    }

    internal static (float[] Vertices, uint[] Indices, Vector2 Min, Vector2 Max) Geometry(string text)
    {
        var lines = Display(text).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var glyphRows = lines.Select(line => line.EnumerateRunes().ToArray()).ToArray();
        int width = glyphRows.Max(line => line.Length) * Advance;
        var vertices = new List<float>();
        var indices = new List<uint>();
        for (int line = 0; line < glyphRows.Length; line++)
            for (int glyph = 0; glyph < glyphRows[line].Length; glyph++)
            {
                var rune = glyphRows[line][glyph];
                if (rune.Value == ' ') continue;
                int[] rows = rune.IsBmp ? Glyphs.GetValueOrDefault((char)Rune.ToUpperInvariant(rune).Value, Missing) : Missing;
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                    {
                        if ((rows[y] & (16 >> x)) == 0) continue;
                        float left = (glyph * Advance) + (x * Cell) - width * .5f;
                        float bottom = ((6 - y) * Cell) - (line * Line);
                        uint first = (uint)(vertices.Count / 6);
                        vertices.AddRange([left,bottom,0,0,0,1, left+Cell,bottom,0,0,0,1,
                            left+Cell,bottom+Cell,0,0,0,1, left,bottom+Cell,0,0,0,1]);
                        indices.AddRange([first,first+1,first+2, first,first+2,first+3]);
                    }
            }
        return (vertices.ToArray(), indices.ToArray(), new(-width * .5f, -(glyphRows.Length - 1) * Line), new(width * .5f, 7 * Cell));
    }

    // 5-bit rows use a fixed-width printable alphabet written for this face.
    // Both ASCII cases share the same glyph. Uncovered Unicode has a visible box.
    private static readonly int[] Missing = [31, 17, 17, 17, 17, 17, 31];
    private static readonly IReadOnlyDictionary<char, int[]> Glyphs = new Dictionary<char, int[]>
    {
        ['A'] = [14,17,17,31,17,17,17], ['B'] = [30,17,17,30,17,17,30], ['C'] = [15,16,16,16,16,16,15],
        ['D'] = [30,17,17,17,17,17,30], ['E'] = [31,16,16,30,16,16,31], ['F'] = [31,16,16,30,16,16,16],
        ['G'] = [15,16,16,19,17,17,15], ['H'] = [17,17,17,31,17,17,17], ['I'] = [14,4,4,4,4,4,14],
        ['J'] = [7,1,1,1,1,17,14], ['K'] = [17,18,20,24,20,18,17], ['L'] = [16,16,16,16,16,16,31],
        ['M'] = [17,27,21,17,17,17,17], ['N'] = [17,25,21,19,17,17,17], ['O'] = [14,17,17,17,17,17,14],
        ['P'] = [30,17,17,30,16,16,16], ['Q'] = [14,17,17,17,21,18,13], ['R'] = [30,17,17,30,20,18,17],
        ['S'] = [15,16,16,14,1,1,30], ['T'] = [31,4,4,4,4,4,4], ['U'] = [17,17,17,17,17,17,14],
        ['V'] = [17,17,17,17,17,10,4], ['W'] = [17,17,17,17,21,27,17], ['X'] = [17,17,10,4,10,17,17],
        ['Y'] = [17,17,10,4,4,4,4], ['Z'] = [31,1,2,4,8,16,31], ['0'] = [14,17,19,21,25,17,14],
        ['1'] = [4,12,4,4,4,4,14], ['2'] = [14,17,1,2,4,8,31], ['3'] = [30,1,1,14,1,1,30],
        ['4'] = [2,6,10,18,31,2,2], ['5'] = [31,16,16,30,1,1,30], ['6'] = [14,16,16,30,17,17,14],
        ['7'] = [31,1,2,4,8,8,8], ['8'] = [14,17,17,14,17,17,14], ['9'] = [14,17,17,15,1,1,14],
        ['-'] = [0,0,0,14,0,0,0], ['_'] = [0,0,0,0,0,0,31], ['.'] = [0,0,0,0,0,6,6],
        [':'] = [0,6,6,0,6,6,0], ['/'] = [1,1,2,4,8,8,16], ['\''] = [4,4,2,0,0,0,0],
        ['+'] = [0,4,4,14,4,4,0], ['&'] = [12,18,18,4,26,18,13], ['…'] = [0,0,0,0,0,21,21],
    };
}
