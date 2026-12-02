using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    private const int Grid = 76, Usable = 73, Padding = 2;
    private const int BoardIndices = (Usable - 1) * (Usable - 1) * 6;
    private const int BoardVertices = Usable * Usable;
    private const int TerrainLimit = 256 * 1024 * 1024;

    internal sealed record TerrainBoard98(int H, int V, double WorldX, double WorldY, int VertexStart,
        int VertexCount, int IndexStart, double HeightMin, double HeightMax, int Water,
        string HeightWordsSha256, int SourceWaterOffset, int SourceWaterBytes, int SourcePaintOffset, int SourcePaintBytes);

    internal sealed record Terrain98(byte[] Render, byte[] Paint, byte[] Water, TerrainBoard98[] Boards,
        int AdjacentBoardSeams, double MaxSharedHeightDifference, IReadOnlyDictionary<string, int> PaintResources);

    internal static Terrain98 ProjectTerrain(SurveyorNativeGround ground, CancellationToken cancellation)
    {
        var sections = ground.Sections;
        int boardBytes = BoardVertices * 9 * sizeof(float) + BoardIndices * sizeof(uint);
        if (sections.Count == 0 || sections.Count > TerrainLimit / boardBytes)
            throw new InvalidDataException("Classic route terrain exceeds the prepared scene member bounds.");
        using var render = new MemoryStream(sections.Count * boardBytes);
        using var terrainOut = new BinaryWriter(render);
        using var paint = new MemoryStream();
        using var paintOut = new BinaryWriter(paint);
        using var water = new MemoryStream();
        using var waterOut = new BinaryWriter(water);
        var boardHeights = sections.ToDictionary(board => (board.X, board.Y), board => ground.BoardHeights08(board.X, board.Y));
        double lowest = boardHeights.Values.Min(heights => heights.Min()), highest = boardHeights.Values.Max(heights => heights.Max());
        var boards = new TerrainBoard98[sections.Count];
        var resources = new Dictionary<SurveyorNativeKuid, int>();
        int seams = 0;
        double maxDifference = 0d;
        for (int index = 0; index < sections.Count; index++)
        {
            cancellation.ThrowIfCancellationRequested();
            var board = sections[index];
            var heights = boardHeights[(board.X, board.Y)];
            var palette = ground.PaletteAt(board.X, board.Y);
            if (palette.Count is < 1 or > 250 || board.WaterCount > 1296 || heights.Any(height => !float.IsFinite(height)))
                throw new InvalidDataException("Unsupported Classic palette, water or elevation extent.");
            int paintOffset = checked((int)paint.Position), waterOffset = checked((int)water.Position);
            double baseX = 720d * board.X, baseY = 720d * board.Y;
            using var heightHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var heightWord = new byte[4];
            foreach (float height in heights)
            {
                NativeBytes.F32(heightWord, 0, height);
                heightHash.AppendData(heightWord);
            }
            for (int y = Padding; y < Padding + Usable; y++)
                for (int x = Padding; x < Padding + Usable; x++)
                {
                    int at = y * Grid + x;
                    double height = heights[at];
                    double nx = -((double)heights[at + 1] - heights[at - 1]) / 20d;
                    double ny = -((double)heights[at + Grid] - heights[at - Grid]) / 20d;
                    double length = Math.Sqrt(nx * nx + ny * ny + 1d);
                    nx /= length;
                    ny /= length;
                    var (red, green, blue) = HeightColor(height, lowest, highest, ny);
                    terrainOut.Write((float)(baseX + (x - Padding) * 10d));
                    terrainOut.Write((float)height);
                    terrainOut.Write((float)-(baseY + (y - Padding) * 10d));
                    terrainOut.Write((float)nx);
                    terrainOut.Write((float)(1d / length));
                    terrainOut.Write((float)-ny);
                    terrainOut.Write((float)red);
                    terrainOut.Write((float)green);
                    terrainOut.Write((float)blue);

                    var layers = ground.VertexAt(board.X, board.Y, x, y).Materials;
                    if (layers.Length is < 1 or > 3 || !layers.Any(layer => layer.Weight != 0))
                        throw new InvalidDataException("Invalid Classic paint coverage.");
                    paintOut.Write((byte)layers.Length);
                    foreach (var layer in layers)
                    {
                        if (layer.Slot >= palette.Count || palette[layer.Slot] is not { } key)
                            throw new InvalidDataException("An original Classic paint layer has no palette KUID.");
                        resources[key] = resources.GetValueOrDefault(key) + 1;
                        paintOut.Write(key.Content);
                        paintOut.Write(key.PackedUser);
                        paintOut.Write(layer.Weight);
                        paintOut.Write(layer.Rotation);
                    }
                }
            waterOut.Write(board.WaterCount);
            foreach (var tile in ground.WaterAt(board.X, board.Y))
            {
                waterOut.Write(tile.X);
                waterOut.Write(tile.Y);
                waterOut.Write(tile.HeightBits);
            }
            boards[index] = new(board.X, board.Y, baseX, baseY, index * BoardVertices, BoardVertices,
                index * BoardIndices / 3, Math.Round(heights.Min(), 3), Math.Round(heights.Max(), 3), board.WaterCount,
                Convert.ToHexString(heightHash.GetHashAndReset()).ToLowerInvariant(), waterOffset,
                checked((int)water.Position) - waterOffset, paintOffset, checked((int)paint.Position) - paintOffset);

            if (boardHeights.TryGetValue((board.X + 1, board.Y), out var east))
            {
                seams++;
                for (int y = Padding; y < Usable + Padding; y++)
                    maxDifference = Math.Max(maxDifference, Math.Abs((double)heights[y * Grid + Usable + Padding - 1] -
                        east[y * Grid + Padding]));
            }
            if (boardHeights.TryGetValue((board.X, board.Y + 1), out var north))
            {
                seams++;
                for (int x = Padding; x < Usable + Padding; x++)
                    maxDifference = Math.Max(maxDifference, Math.Abs((double)heights[(Usable + Padding - 1) * Grid + x] -
                        north[Padding * Grid + x]));
            }
        }
        for (int index = 0; index < sections.Count; index++)
            for (int y = 0; y < Usable - 1; y++)
                for (int x = 0; x < Usable - 1; x++)
                {
                    int a = index * BoardVertices + y * Usable + x;
                    int b = a + 1, c = a + Usable, d = c + 1;
                    terrainOut.Write(d);
                    terrainOut.Write(c);
                    terrainOut.Write(a);
                    terrainOut.Write(b);
                    terrainOut.Write(d);
                    terrainOut.Write(a);
                }
        return new(render.ToArray(), paint.ToArray(), water.ToArray(), boards, seams, maxDifference, resources
            .OrderBy(row => row.Key.User).ThenBy(row => row.Key.Content).ThenBy(row => row.Key.Version)
            .ToDictionary(row => row.Key.ToString(), row => row.Value, StringComparer.Ordinal));
    }

    private static (double Red, double Green, double Blue) HeightColor(double height, double minimum, double maximum, double up)
    {
        double t = maximum <= minimum ? 0d : Math.Clamp((height - minimum) / (maximum - minimum), 0d, 1d);
        double shade = 1d - .35d * Math.Clamp(1d - up, 0d, 1d);
        if (t < .5d)
        {
            double k = t * 2d;
            return ((.30d + (.52d - .30d) * k) * shade, (.45d + (.55d - .45d) * k) * shade,
                (.22d + (.32d - .22d) * k) * shade);
        }
        double fade = (t - .5d) * 2d;
        return ((.52d + (.62d - .52d) * fade) * shade, (.55d + (.58d - .55d) * fade) * shade,
            (.32d + (.54d - .32d) * fade) * shade);
    }
}
