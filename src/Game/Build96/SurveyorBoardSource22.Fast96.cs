#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend22;

/// <summary>build96 (plan 4.1: Surveyor edits rebuild only the touched boards): the CPU terrain snapshot is
/// assembled from per-board blocks; a board whose 76x76 heights and donor did not change reuses its previous
/// vertex block. Heights are read once with the one-pass GND reader instead of ~5 VertexAt calls per vertex
/// (each of which searched every board). Output is identical to the previous builder.</summary>
public sealed partial class SurveyorBoardSource22
{
    private sealed record Block96(string Donor, float[] Heights, float[] Vertices, float Low, float High);
    private readonly Dictionary<(int X, int Y), Block96> _blocks96 = new();
    public int LastRebuiltBoards96 { get; private set; }

    private SurveyorTerrainSnapshot Build(SurveyorNativeGround ground, SurveyorBoardCheckpoint22 state)
    {
        Validate(ground, state);
        var sections = new List<SectionInfo>();
        var boards = new Dictionary<uint, NativeTerrainBoard>();
        var water = new List<SurveyorTerrainWaterPacket>();
        var blocks = new List<float[]>();
        int vertexCount = 0, indexCount = 0, rebuilt = 0;
        var used = new HashSet<(int, int)>();
        foreach (var section in ground.Sections)
        {
            string donorId = state.Mapping[(section.X, section.Y)];
            var donor = _donors[donorId];
            float[] heights = ground.BoardHeights08(section.X, section.Y);
            if (heights.Any(h => !float.IsFinite(h))) throw new InvalidDataException("Nonfinite current native board.");
            used.Add((section.X, section.Y));
            Block96 block;
            if (_blocks96.TryGetValue((section.X, section.Y), out var cached) && cached.Donor == donorId && cached.Heights.AsSpan().SequenceEqual(heights))
                block = cached;
            else
            {
                rebuilt++;
                float[] v = new float[donor.Vertices.Length];
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                for (int i = 0; i < donor.Vertices.Length; i += 9)
                {
                    Array.Copy(donor.Vertices, i, v, i, 9);
                    int x = (int)MathF.Round((v[i] - donor.X * 720f) / 10) + 2, y = (int)MathF.Round((-v[i + 2] - donor.Y * 720f) / 10) + 2;
                    v[i] += (section.X - donor.X) * 720f; v[i + 2] -= (section.Y - donor.Y) * 720f; v[i + 1] = heights[y * 76 + x];
                    bool dirty = BitConverter.SingleToUInt32Bits(heights[y * 76 + x - 1]) != donor.Heights[y * 76 + x - 1] ||
                                 BitConverter.SingleToUInt32Bits(heights[y * 76 + x + 1]) != donor.Heights[y * 76 + x + 1] ||
                                 BitConverter.SingleToUInt32Bits(heights[(y - 1) * 76 + x]) != donor.Heights[(y - 1) * 76 + x] ||
                                 BitConverter.SingleToUInt32Bits(heights[(y + 1) * 76 + x]) != donor.Heights[(y + 1) * 76 + x];
                    if (dirty)
                    {
                        var normal = Vector3.Normalize(new Vector3(heights[y * 76 + x - 1] - heights[y * 76 + x + 1], 20, heights[(y + 1) * 76 + x] - heights[(y - 1) * 76 + x]));
                        v[i + 3] = normal.X; v[i + 4] = normal.Y; v[i + 5] = normal.Z;
                    }
                    low = MathF.Min(low, v[i + 1]); high = MathF.Max(high, v[i + 1]);
                }
                block = new Block96(donorId, (float[])heights.Clone(), v, low, high);
                _blocks96[(section.X, section.Y)] = block;
            }
            int start = vertexCount / 9;
            sections.Add(new() { H = section.X, V = section.Y, WorldX = donor.WorldX + (section.X - donor.X) * 720f, WorldY = donor.WorldY + (section.Y - donor.Y) * 720f,
                VertexStart = start, VertexCount = 73 * 73, IndexStart = indexCount, HeightMin = block.Low, HeightMax = block.High });
            blocks.Add(block.Vertices); vertexCount += block.Vertices.Length; indexCount += donor.Indices.Length;
            boards.Add((uint)(ushort)(short)section.X | ((uint)(ushort)(short)section.Y << 16), new(heights));
            foreach (var group in ground.WaterAt(section.X, section.Y).GroupBy(c => c.HeightBits))
            {
                float h = BitConverter.UInt32BitsToSingle(group.Key);
                if (!float.IsFinite(h) || group.Any(c => c.X < 0 || c.X >= 36 || c.Y < 0 || c.Y >= 36)) throw new InvalidDataException("Invalid native board water.");
                var cells = group.Select(c => new WaterCell(section.X, section.Y, c.X, c.Y, h)).ToArray(); var geometry = WaterData.Geometry(cells);
                water.Add(new(section.X, section.Y, group.Key, geometry.Vertices, geometry.Indices, new(cells.Average(c => c.Origin.X) + 10, h, cells.Average(c => c.Origin.Z) - 10)));
            }
        }
        foreach (var stale in _blocks96.Keys.Where(k => !used.Contains(k)).ToArray()) _blocks96.Remove(stale);
        LastRebuiltBoards96 = rebuilt;
        if (sections.Count == 0) throw new InvalidDataException("No current native board.");
        var vertices = new float[vertexCount]; var indices = new uint[indexCount];
        int vp = 0, ip = 0;
        for (int s = 0; s < sections.Count; s++)
        {
            Array.Copy(blocks[s], 0, vertices, vp, blocks[s].Length); vp += blocks[s].Length;
            var donor = _donors[state.Mapping[(sections[s].H, sections[s].V)]];
            uint baseVertex = (uint)sections[s].VertexStart;
            foreach (uint index in donor.Indices) indices[ip++] = checked(baseVertex + index);
        }
        var terrain = new TerrainData { Vertices = vertices, Indices = indices, Sections = sections, HeightMin = sections.Min(s => s.HeightMin), HeightMax = sections.Max(s => s.HeightMax) };
        var gpu = new float[terrain.VertexCount * 12];
        for (int s = 0; s < sections.Count; s++)
            for (int i = 0; i < 73 * 73; i++)
            {
                int vertex = sections[s].VertexStart + i, at = vertex * 9; Array.Copy(terrain.Vertices, at, gpu, vertex * 12, 9);
                float x = (terrain.Vertices[at] - sections[s].H * 720f) / 10, y = (-terrain.Vertices[at + 2] - sections[s].V * 720f) / 10;
                gpu[vertex * 12 + 9] = (x + .5f) / 73; gpu[vertex * 12 + 10] = (y + .5f) / 73; gpu[vertex * 12 + 11] = s;
            }
        return new(_context.OriginalGndSha256, state.GroundHash, terrain, gpu, boards, water, ground.Sections.Select(s => (s.X, s.Y)).ToArray());
    }

    /// <summary>build96 Add ground: a new flat board next to the existing ones (donor geometry of an existing
    /// neighbour, own heights/material). Padded copies of neighbouring vertices keep their real heights.</summary>
    public SurveyorBoardEdit22 AddFlat96(SurveyorNativeGround ground, int sourceX, int sourceY, int x, int y, float height, SurveyorNativeKuid? material)
    {
        Owner(); Validate(ground, _active);
        var operations = new SurveyorGroundOperations18(ground.Encode()); operations.ExtendBoard09(sourceX, sourceY, x, y);
        byte[] duplicated = operations.Encode();
        var old = SurveyorGndFast96.Read(ground.Encode());
        var heights = new Dictionary<(long, long), float>();
        for (int py = 0; py < 76; py++)
            for (int px = 0; px < 76; px++)
            {
                long lx = (long)x * 72 + px - 2, ly = (long)y * 72 + py - 2;
                heights[(lx, ly)] = SurveyorGndFast96.HeightOf(old, lx, ly) ?? height;
            }
        byte[] flat = SurveyorGndFast96.SetHeights(duplicated, heights);
        if (material is { } key)
        {
            var paint = new SurveyorGroundOperations18(flat);
            var points = new List<(int, int, int, int)>();
            for (int py = 2; py < 74; py++) for (int px = 2; px < 74; px++)
                {
                    long lx = (long)x * 72 + px - 2, ly = (long)y * 72 + py - 2;
                    if (SurveyorGndFast96.HeightOf(old, lx, ly) is null) points.Add((x, y, px, py));
                }
            paint.SetMaterialsBatch(points, new[] { (key, (byte)255, (byte)0) });
            flat = paint.Encode();
        }
        if (!_active.Mapping.TryGetValue((sourceX, sourceY), out var donor)) throw new InvalidDataException("Copied source board has no actual generation provenance.");
        var map = new Dictionary<(int, int), string>(_active.Mapping) { { (x, y), donor } };
        var state = new SurveyorBoardCheckpoint22(_context, SurveyorBoardConstruction22.Hash(flat), map);
        _ = Build(new(flat), state);
        return new(flat, state);
    }

    /// <summary>Same board membership, new bytes (heights/materials/minimap only).</summary>
    public SurveyorBoardEdit22 Rebytes96(byte[] bytes)
    {
        Owner();
        var state = new SurveyorBoardCheckpoint22(_context, SurveyorBoardConstruction22.Hash(bytes), _active.Mapping);
        _ = Build(new(bytes), state);
        return new(bytes, state);
    }
}
#endif
