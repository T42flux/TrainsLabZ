#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;

namespace TrainzLab.Engine.Surveyor.Native;

/// <summary>build96: one-pass reader/writer for the original GND13/14 board file (same grammar as
/// SurveyorNativeGround, 76x76 padded vertices per 720 m board, 10 m tiles). The old setters re-parsed the
/// whole file once per changed vertex (a 20 m brush dab on a 100-board route re-read the file ~12 times and the
/// board rebuild then called VertexAt ~2.6 million times). Edits here read the file once, change every peer
/// copy of each logical 10 m vertex and write the file once; untouched bytes are copied unchanged.</summary>
public static class SurveyorGndFast96
{
    public sealed class Board
    {
        public int X, Y, Descriptor, Start, Trailer, PaletteCount, WaterOffset, WaterCount, VertexStart;
        public readonly float[] Heights = new float[76 * 76];
        /// <summary>Byte offset of each vertex record; length = 76*76+1 (last = end of vertex block).</summary>
        public readonly int[] Record = new int[76 * 76 + 1];
        /// <summary>Byte offset of the 4 height bytes, -1 for the short 0xfe form (height 0).</summary>
        public readonly int[] HeightAt = new int[76 * 76];
        /// <summary>Strongest material slot of each vertex (palette index).</summary>
        public readonly byte[] Dominant = new byte[76 * 76];
        public readonly List<SurveyorNativeKuid?> Palette = new();
        public float Height(int px, int py) => Heights[py * 76 + px];
    }

    public static List<Board> Read(byte[] b)
    {
        if (b.Length < 8 || b[0] != (byte)'G' || b[1] != (byte)'N' || b[2] != (byte)'D' || b[3] is not (13 or 14))
            throw new InvalidDataException("Original GND magic/version mismatch.");
        int count = checked((int)BitConverter.ToUInt32(b, 4));
        if (count < 0 || count > 4096 || 8 + count * 20 > b.Length) throw new InvalidDataException("Invalid GND board count.");
        var boards = new List<Board>(count);
        for (int i = 0; i < count; i++)
        {
            int d = 8 + i * 20;
            var board = new Board
            {
                X = BitConverter.ToInt32(b, d), Y = BitConverter.ToInt32(b, d + 4), Descriptor = d,
                Start = checked((int)BitConverter.ToUInt32(b, d + 12)), Trailer = checked((int)BitConverter.ToUInt32(b, d + 16)),
            };
            int p = board.Start;
            board.PaletteCount = checked((int)BitConverter.ToUInt32(b, p)); p += 4;
            for (int s = 0; s < board.PaletteCount; s++)
            {
                float usage = BitConverter.ToSingle(b, p); p += 4;
                if (usage != 0) { board.Palette.Add(new SurveyorNativeKuid(BitConverter.ToUInt32(b, p), BitConverter.ToUInt32(b, p + 4))); p += 8; }
                else board.Palette.Add(null);
            }
            board.WaterOffset = p; board.WaterCount = checked((int)BitConverter.ToUInt32(b, p)); p += 4 + board.WaterCount * 8;
            board.VertexStart = p;
            for (int n = 0; n < 76 * 76; n++)
            {
                board.Record[n] = p;
                byte op = b[p++];
                if (op is 0xfe or 0xfd)
                {
                    board.Dominant[n] = b[p];
                    p += 2;
                    if (op == 0xfd) { board.HeightAt[n] = p; board.Heights[n] = BitConverter.ToSingle(b, p); p += 4; }
                    else { board.HeightAt[n] = -1; board.Heights[n] = 0; }
                }
                else
                {
                    p--; byte best = 0; int bestWeight = -1;
                    while (b[p] != 0xff)
                    {
                        if (b[p + 1] > bestWeight) { bestWeight = b[p + 1]; best = b[p]; }
                        p += 3;
                    }
                    p++; board.Dominant[n] = best; board.HeightAt[n] = p; board.Heights[n] = BitConverter.ToSingle(b, p); p += 4;
                }
            }
            board.Record[76 * 76] = p;
            if (p != board.Trailer) throw new InvalidDataException("GND vertex extent mismatch (fast reader).");
            boards.Add(board);
        }
        return boards;
    }

    /// <summary>Logical 10 m vertex of a padded board vertex.</summary>
    public static (long X, long Y) Logical(Board board, int px, int py) => ((long)board.X * 72 + px - 2, (long)board.Y * 72 + py - 2);

    internal static byte DominantRotation98(byte[] ground, Board board, int vertex)
    {
        int offset = board.Record[vertex];
        if (ground[offset] is 0xfe or 0xfd) return ground[offset + 2];

        int highestWeight = -1;
        byte rotation = 0;
        for (; ground[offset] != 0xff; offset += 3)
        {
            int weight = ground[offset + 1];
            if (weight <= highestWeight) continue;
            highestWeight = weight;
            rotation = ground[offset + 2];
        }
        return rotation;
    }

    internal static (SurveyorNativeKuid Resource, byte Weight, byte Rotation)[] CopiedMaterials09(byte[] ground, Board board, int vertex)
    {
        int offset = board.Record[vertex];
        SurveyorNativeKuid Resource(int slot) => board.Palette[slot] ??
            throw new InvalidDataException("Copy refers to an absent native paint resource.");
        if (ground[offset] is 0xfe or 0xfd)
            return [(Resource(ground[offset + 1]), 255, ground[offset + 2])];
        int count = (board.Record[vertex + 1] - offset - 5) / 3;
        var result = new (SurveyorNativeKuid, byte, byte)[count];
        for (int i = 0; i < count; i++, offset += 3)
            result[i] = (Resource(ground[offset]), ground[offset + 1], ground[offset + 2]);
        return result;
    }

    /// <summary>Height of a logical vertex (the first board that stores it), or null when no loaded board has it.</summary>
    public static float? HeightOf(List<Board> boards, long x, long y)
    {
        foreach (var board in boards)
        {
            long px = x - (long)board.X * 72 + 2, py = y - (long)board.Y * 72 + 2;
            if (px >= 0 && px < 76 && py >= 0 && py < 76) return board.Heights[py * 76 + px];
        }
        return null;
    }

    /// <summary>Write new heights for logical vertices (every padded peer copy on every board) in one pass.
    /// Values are clamped to the original [-3000,3000] range. Returns the original array when nothing changed.</summary>
    public static byte[] SetHeights(byte[] source, IReadOnlyDictionary<(long X, long Y), float> heights)
    {
        if (heights.Count == 0) return source;
        var boards = Read(source);
        // Each board has a 72x72 core with a two-vertex overlap on each edge.
        var sectors = new Dictionary<(long X, long Y), int>(boards.Count);
        for (int i = 0; i < boards.Count; i++) sectors.Add((boards[i].X, boards[i].Y), i);
        var edits = new Dictionary<int, float>?[boards.Count];
        bool any = false, grow = false;
        foreach (var pair in heights)
        {
            var (bx, x) = SplitGrid07(pair.Key.X);
            var (by, y) = SplitGrid07(pair.Key.Y);
            float value = Math.Clamp(pair.Value, -3000f, 3000f);
            for (int dy = y < 2 ? -1 : 0; dy <= (y >= 70 ? 1 : 0); dy++)
                for (int dx = x < 2 ? -1 : 0; dx <= (x >= 70 ? 1 : 0); dx++)
                {
                    if (!sectors.TryGetValue((bx + dx, by + dy), out int i)) continue;
                    if (!float.IsFinite(value)) throw new ArgumentException("Nonfinite terrain height.");
                    var board = boards[i];
                    int index = (y - dy * 72 + 2) * 76 + x - dx * 72 + 2;
                    if (board.Heights[index] == value && (board.HeightAt[index] >= 0 || value == 0)) continue;
                    (edits[i] ??= new())[index] = value;
                    any = true;
                    if (board.HeightAt[index] < 0 && BitConverter.SingleToUInt32Bits(value) != 0) grow = true;
                }
        }
        if (!any) return source;
        if (!grow)
        {
            byte[] patched = (byte[])source.Clone();
            for (int i = 0; i < boards.Count; i++)
                if (edits[i] is { } boardEdits)
                    foreach (var e in boardEdits)
                    {
                        int at = boards[i].HeightAt[e.Key];
                        if (at >= 0) BitConverter.TryWriteBytes(patched.AsSpan(at, 4), e.Value);
                    }
            return patched;
        }
        // Some short (0xfe) vertices need a 4-byte height: rebuild the file once, shifting later sections.
        using var output = new MemoryStream(source.Length + 4096);
        int firstStart = boards.Count > 0 ? boards[0].Start : source.Length;
        output.Write(source, 0, firstStart);
        var starts = new int[boards.Count]; var trailers = new int[boards.Count];
        Span<byte> heightBytes = stackalloc byte[4];
        for (int i = 0; i < boards.Count; i++)
        {
            var board = boards[i];
            int end = i + 1 < boards.Count ? boards[i + 1].Start : source.Length;
            starts[i] = checked((int)output.Position);
            if (edits[i] is not { } map)
            {
                trailers[i] = starts[i] + board.Trailer - board.Start;
                output.Write(source, board.Start, end - board.Start);
                continue;
            }
            output.Write(source, board.Start, board.VertexStart - board.Start);
            for (int n = 0; n < 76 * 76; n++)
            {
                int at = board.Record[n], length = board.Record[n + 1] - at;
                if (!map.TryGetValue(n, out float value)) { output.Write(source, at, length); continue; }
                if (board.HeightAt[n] >= 0)
                {
                    int head = board.HeightAt[n] - at;
                    output.Write(source, at, head);
                    BitConverter.TryWriteBytes(heightBytes, value); output.Write(heightBytes);
                    output.Write(source, board.HeightAt[n] + 4, length - head - 4);
                }
                else if (BitConverter.SingleToUInt32Bits(value) == 0) output.Write(source, at, length);
                else
                {
                    // 0xfe slot rot  ->  0xfd slot rot height
                    output.WriteByte(0xfd); output.WriteByte(source[at + 1]); output.WriteByte(source[at + 2]);
                    BitConverter.TryWriteBytes(heightBytes, value); output.Write(heightBytes);
                }
            }
            trailers[i] = checked((int)output.Position);
            output.Write(source, board.Trailer, end - board.Trailer);
        }
        byte[] result = output.ToArray();
        for (int i = 0; i < boards.Count; i++)
        {
            BitConverter.TryWriteBytes(result.AsSpan(boards[i].Descriptor + 12, 4), (uint)starts[i]);
            BitConverter.TryWriteBytes(result.AsSpan(boards[i].Descriptor + 16, 4), (uint)trailers[i]);
        }
        return result;
    }

    private static (long Sector, int Offset) SplitGrid07(long vertex)
    {
        long sector = vertex / 72;
        int offset = (int)(vertex % 72);
        return offset < 0 ? (sector - 1, offset + 72) : (sector, offset);
    }

    /// <summary>All logical vertices of the loaded boards inside a circle (world metres: x east, north = -z).</summary>
    public static List<(long X, long Y, float Height, float Distance)> Disc(List<Board> boards, float east, float north, float radius)
    {
        var result = new List<(long, long, float, float)>();
        var seen = new HashSet<(long, long)>();
        long x0 = (long)MathF.Floor((east - radius) / 10f), x1 = (long)MathF.Ceiling((east + radius) / 10f);
        long y0 = (long)MathF.Floor((north - radius) / 10f), y1 = (long)MathF.Ceiling((north + radius) / 10f);
        for (long y = y0; y <= y1; y++)
            for (long x = x0; x <= x1; x++)
            {
                float dx = x * 10f - east, dy = y * 10f - north, dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist >= radius || !seen.Add((x, y))) continue;
                if (HeightOf(boards, x, y) is float h) result.Add((x, y, h, dist));
            }
        return result;
    }

    /// <summary>All logical vertices inside an axis-aligned world rectangle (metres).</summary>
    public static List<(long X, long Y, float Height)> Box(List<Board> boards, float east0, float north0, float east1, float north1)
    {
        var result = new List<(long, long, float)>();
        long x0 = (long)MathF.Ceiling(MathF.Min(east0, east1) / 10f), x1 = (long)MathF.Floor(MathF.Max(east0, east1) / 10f);
        long y0 = (long)MathF.Ceiling(MathF.Min(north0, north1) / 10f), y1 = (long)MathF.Floor(MathF.Max(north0, north1) / 10f);
        for (long y = y0; y <= y1; y++)
            for (long x = x0; x <= x1; x++)
                if (HeightOf(boards, x, y) is float h) result.Add((x, y, h));
        return result;
    }

    internal static IEnumerable<(long X,long Y,float Height)> LoadedBox04(List<Board> boards,
        long x0,long y0,long x1,long y1)
        => LoadedBoxWithBoards15(boards,x0,y0,x1,y1).Select(point=>(point.X,point.Y,point.Height));

    internal static IEnumerable<(long X,long Y,float Height,Board Board)> LoadedBoxWithBoards15(List<Board> boards,
        long x0,long y0,long x1,long y1)
    {
        var areas=boards.Select(board=>(Board:board,X0:Math.Max(x0,board.X*72L-2),X1:Math.Min(x1,board.X*72L+73),
            Y0:Math.Max(y0,board.Y*72L-2),Y1:Math.Min(y1,board.Y*72L+73)))
            .Where(area=>area.X0<=area.X1&&area.Y0<=area.Y1).ToArray();
        if(areas.Length==0)yield break;
        if(areas.Length==1)
        {
            var only=areas[0];
            for(long y=only.Y0;y<=only.Y1;y++)
                for(long x=only.X0;x<=only.X1;x++)
                    yield return (x,y,only.Board.Height((int)(x-only.Board.X*72L+2),(int)(y-only.Board.Y*72L+2)),only.Board);
            yield break;
        }

        // Source-order precedence changes only at a padded board boundary.
        var yEdges=areas.SelectMany(area=>new[]{area.Y0,area.Y1+1}).Distinct().Order().ToArray();
        for(int yIndex=0;yIndex<yEdges.Length-1;yIndex++)
        {
            long south=yEdges[yIndex];
            var active=areas.Where(area=>south>=area.Y0&&south<=area.Y1).ToArray();
            var xEdges=active.SelectMany(area=>new[]{area.X0,area.X1+1}).Distinct().Order().ToArray();
            var slices=new List<(Board Board,long Start,long End)>();
            for(int xIndex=0;xIndex<xEdges.Length-1;xIndex++)
            {
                long west=xEdges[xIndex];
                var owner=active.FirstOrDefault(area=>west>=area.X0&&west<=area.X1).Board;
                if(owner is not null)slices.Add((owner,west,xEdges[xIndex+1]));
            }
            for(long y=south;y<yEdges[yIndex+1];y++)
                foreach(var (board,start,end) in slices)
                {
                    int py=(int)(y-board.Y*72L+2);
                    for(long x=start;x<end;x++)
                        yield return (x,y,board.Height((int)(x-board.X*72L+2),py),board);
                }
        }
    }

    /// <summary>The board that owns a logical vertex (x/72, y/72), or null.</summary>
    public static Board? Owner(List<Board> boards, long x, long y)
    {
        int bx = (int)Math.Floor(x / 72d), by = (int)Math.Floor(y / 72d);
        foreach (var board in boards) if (board.X == bx && board.Y == by) return board;
        return null;
    }

    /// <summary>Water cells (20 m, 36x36 per board) of one board: (x, y) -> height.</summary>
    public static Dictionary<(short X, short Y), float> Water(byte[] b, Board board)
    {
        var result = new Dictionary<(short, short), float>();
        for (int i = 0; i < board.WaterCount; i++)
        {
            int p = board.WaterOffset + 4 + i * 8;
            result[(BitConverter.ToInt16(b, p), BitConverter.ToInt16(b, p + 2))] = BitConverter.ToSingle(b, p + 4);
        }
        return result;
    }

    /// <summary>Set/remove many water cells in one pass (null height = remove). Key: (boardX, boardY, cellX, cellY).</summary>
    public static byte[] SetWater(byte[] source, IReadOnlyDictionary<(int BX, int BY, short X, short Y), float?> cells)
    {
        if (cells.Count == 0) return source;
        var boards = Read(source);
        using var output = new MemoryStream(source.Length + 4096);
        int firstStart = boards.Count > 0 ? boards[0].Start : source.Length;
        output.Write(source, 0, firstStart);
        var starts = new int[boards.Count]; var trailers = new int[boards.Count]; bool changed = false;
        var edits = System.Linq.Enumerable.ToLookup(cells, pair => (pair.Key.BX, pair.Key.BY));
        Span<byte> word = stackalloc byte[4];
        Span<byte> cell = stackalloc byte[8];
        for (int i = 0; i < boards.Count; i++)
        {
            var board = boards[i];
            int end = i + 1 < boards.Count ? boards[i + 1].Start : source.Length;
            starts[i] = checked((int)output.Position);
            if (!edits.Contains((board.X, board.Y)))
            {
                trailers[i] = starts[i] + board.Trailer - board.Start;
                output.Write(source, board.Start, end - board.Start);
                continue;
            }

            var rows = new List<(short X, short Y, uint Bits)>(board.WaterCount);
            var firstIndex = new Dictionary<(short X, short Y), int>(board.WaterCount);
            for (int w = 0; w < board.WaterCount; w++)
            {
                int p = board.WaterOffset + 4 + w * 8;
                short x = BitConverter.ToInt16(source, p), y = BitConverter.ToInt16(source, p + 2);
                firstIndex.TryAdd((x, y), w);
                rows.Add((x, y, BitConverter.ToUInt32(source, p + 4)));
            }
            var removed = new HashSet<int>();
            foreach (var pair in edits[(board.X, board.Y)])
            {
                if (pair.Key.X < 0 || pair.Key.Y < 0 || pair.Key.X >= 36 || pair.Key.Y >= 36) continue;
                int index = firstIndex.GetValueOrDefault((pair.Key.X, pair.Key.Y), -1);
                if (pair.Value is float h)
                {
                    if (!float.IsFinite(h)) throw new ArgumentException("Nonfinite water height.");
                    var row = (pair.Key.X, pair.Key.Y, BitConverter.SingleToUInt32Bits(h));
                    if (index < 0) { rows.Add(row); changed = true; }
                    else if (rows[index] != row) { rows[index] = row; changed = true; }
                }
                else if (index >= 0) { removed.Add(index); changed = true; }
            }
            output.Write(source, board.Start, board.WaterOffset - board.Start);
            BitConverter.TryWriteBytes(word, (uint)(rows.Count - removed.Count)); output.Write(word);
            for (int row = 0; row < rows.Count; row++)
            {
                if (removed.Contains(row)) continue;
                var r = rows[row];
                BitConverter.TryWriteBytes(cell.Slice(0, 2), r.X); BitConverter.TryWriteBytes(cell.Slice(2, 2), r.Y);
                BitConverter.TryWriteBytes(cell.Slice(4, 4), r.Bits); output.Write(cell);
            }
            int afterWater = board.WaterOffset + 4 + board.WaterCount * 8;
            output.Write(source, afterWater, board.Trailer - afterWater);
            trailers[i] = checked((int)output.Position);
            output.Write(source, board.Trailer, end - board.Trailer);
        }
        if (!changed) return source;
        byte[] result = output.ToArray();
        for (int i = 0; i < boards.Count; i++)
        {
            BitConverter.TryWriteBytes(result.AsSpan(boards[i].Descriptor + 12, 4), (uint)starts[i]);
            BitConverter.TryWriteBytes(result.AsSpan(boards[i].Descriptor + 16, 4), (uint)trailers[i]);
        }
        return result;
    }

    /// <summary>The per-board 8192-byte block is the original 64x64 minimap tile (BGR565, row 0 = north edge,
    /// 11.25 m per pixel): the Map and the Surveyor Mini Map draw it. Replace it in place (same size).</summary>
    public static byte[] SetMinimap(byte[] source, int boardX, int boardY, ReadOnlySpan<ushort> pixels64)
    {
        if (pixels64.Length != 64 * 64) throw new ArgumentException("Minimap tile must be 64x64.");
        foreach (var board in Read(source))
        {
            if (board.X != boardX || board.Y != boardY) continue;
            byte[] result = (byte[])source.Clone();
            for (int i = 0; i < 64 * 64; i++) BitConverter.TryWriteBytes(result.AsSpan(board.Trailer + i * 2, 2), pixels64[i]);
            return result;
        }
        return source;
    }

    /// <summary>Decode one board's minimap tile to RGBA8 (64x64, row 0 = north).</summary>
    public static byte[] MinimapRgba(byte[] source, Board board) => MinimapRgba06(source, board.Trailer);

    internal static byte[] MinimapRgba06(byte[] source, int trailer)
    {
        var rgba = new byte[64 * 64 * 4];
        for (int i = 0; i < 64 * 64; i++)
        {
            ushort v = BitConverter.ToUInt16(source, trailer + i * 2);
            rgba[i * 4] = (byte)((v & 31) * 255 / 31); rgba[i * 4 + 1] = (byte)(((v >> 5) & 63) * 255 / 63);
            rgba[i * 4 + 2] = (byte)(((v >> 11) & 31) * 255 / 31); rgba[i * 4 + 3] = 255;
        }
        return rgba;
    }

    public static ushort Bgr565(float r, float g, float b)
        => (ushort)((int)Math.Clamp(r * 31f + .5f, 0, 31) | ((int)Math.Clamp(g * 63f + .5f, 0, 63) << 5) | ((int)Math.Clamp(b * 31f + .5f, 0, 31) << 11));
}
#endif
