using System.Text;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal sealed record PaintAtlas98(byte[] Ground, byte[] Layers, IReadOnlyList<string> Textures);

    /// <summary>Publish render palette slots separately from the original terrain texture KUIDs.</summary>
    internal static PaintAtlas98 ProjectPaintAtlas(SurveyorNativeGround source,
        IReadOnlyDictionary<string, string> resolved, CancellationToken cancellation)
    {
        var sections = source.Sections;
        if (sections.Count == 0 || sections.Count > TerrainLimit / (BoardVertices * 13))
            throw new InvalidDataException("Classic paint layers exceed the prepared scene member bounds.");
        var used = new HashSet<SurveyorNativeKuid>();
        foreach (var board in sections)
        {
            cancellation.ThrowIfCancellationRequested();
            var palette = source.PaletteAt(board.X, board.Y);
            for (int y = Padding; y < Padding + Usable; y++)
                for (int x = Padding; x < Padding + Usable; x++)
                    foreach (var layer in source.VertexAt(board.X, board.Y, x, y).Materials)
                    {
                        if (layer.Slot >= palette.Count || palette[layer.Slot] is not { } key)
                            throw new InvalidDataException("Original Classic paint layer is outside its board palette.");
                        used.Add(key);
                    }
        }
        var keys = used.OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version).ToArray();
        if (keys.Length is < 1 or > 250)
            throw new InvalidDataException("Classic route paint requires 1 to 250 original KUIDs.");
        var missing = keys.Select(key => key.ToString()).Where(key => !resolved.ContainsKey(key)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException("Missing exact Classic paint providers: " + string.Join(", ", missing));
        var paths = keys.Select(key => resolved[key.ToString()]).ToArray();
        var slots = keys.Select((key, index) => (key, slot: (ushort)index)).ToDictionary(pair => pair.key, pair => pair.slot);

        using var ground = new MemoryStream();
        using var groundWriter = new BinaryWriter(ground);
        using var layers = new MemoryStream();
        using var layerWriter = new BinaryWriter(layers);
        groundWriter.Write("TLGT"u8);
        groundWriter.Write(1u);
        groundWriter.Write((ushort)paths.Length);
        foreach (string path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length > 450 ||
                path.Any(char.IsControl) || path.Contains('\\') || path.Contains(':') ||
                path.Split('/').Any(part => part is "" or "." or ".."))
                throw new InvalidDataException("Invalid resolved Classic ground texture path.");
            byte[] original = Encoding.UTF8.GetBytes(path);
            groundWriter.Write(original.Length);
            groundWriter.Write(original);
        }
        layerWriter.Write("TLGL"u8);
        layerWriter.Write(1u);
        layerWriter.Write(sections.Count * BoardVertices);
        foreach (var board in sections)
        {
            cancellation.ThrowIfCancellationRequested();
            var palette = source.PaletteAt(board.X, board.Y);
            for (int y = Padding; y < Padding + Usable; y++)
                for (int x = Padding; x < Padding + Usable; x++)
                {
                    var paint = source.VertexAt(board.X, board.Y, x, y).Materials;
                    if (paint.Length is < 1 or > 3 || paint.All(layer => layer.Weight == 0))
                        throw new InvalidDataException("Invalid original Classic paint coverage.");
                    var strongest = paint[0];
                    foreach (var layer in paint)
                        if (layer.Weight > strongest.Weight || layer.Weight == strongest.Weight && layer.Slot < strongest.Slot)
                            strongest = layer;
                    groundWriter.Write(slots[palette[strongest.Slot]!.Value]);
                    layerWriter.Write((byte)paint.Length);
                    foreach (var layer in paint)
                    {
                        layerWriter.Write(slots[palette[layer.Slot]!.Value]);
                        layerWriter.Write(layer.Weight);
                        layerWriter.Write(layer.Rotation);
                    }
                }
        }
        return new(ground.ToArray(), layers.ToArray(), paths);
    }
}
