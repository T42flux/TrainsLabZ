#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Native
{
    public sealed partial class SurveyorNativeGround
    {
        internal string MaterialSourceHash98() => NativeBytes.Hash(_bytes);

        // Scene weights use only the 73x73 visible core of each 76x76 original
        // section. First compare whole unchanged vertex streams, then rows,
        // ignoring height words when identifying any remaining weight edits.
        internal bool TryGetPaintAtlasChanges98(SurveyorNativeGround previous, IReadOnlyList<SectionInfo> sections,
            Scene.SurveyorPaintAtlasRect98[] changes)
        {
            if (_sections.Count != sections.Count || previous._sections.Count != sections.Count) return false;
            const int size = GroundWeightAtlas922.FieldSize;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                if (!_bySector.TryGetValue((section.H, section.V), out var current) ||
                    !previous._bySector.TryGetValue((section.H, section.V), out var old)) return false;
                if (current.Slots.Count != old.Slots.Count ||
                    !current.Slots.Select(slot => slot.Key).SequenceEqual(old.Slots.Select(slot => slot.Key)))
                {
                    // A native board can remap local slots without changing
                    // GPU texture membership. Recompute that field in full;
                    // TryMapPaintAtlas98 independently validates GPU slot order.
                    changes[i] = new(0, 0, size, size);
                    continue;
                }

                int currentStart = current.Vertices[0].Offset, oldStart = old.Vertices[0].Offset;
                if (_bytes.AsSpan(currentStart, current.Trailer - currentStart).SequenceEqual(
                    previous._bytes.AsSpan(oldStart, old.Trailer - oldStart))) continue;

                for (int y = 0; y < size; y++)
                {
                    int first = (y + 2) * 76 + 2;
                    int end = first + size;
                    int a = current.Vertices[first].Offset, b = old.Vertices[first].Offset;
                    if (_bytes.AsSpan(a, current.Vertices[end].Offset - a).SequenceEqual(
                        previous._bytes.AsSpan(b, old.Vertices[end].Offset - b))) continue;
                    for (int x = 0; x < size; x++)
                    {
                        var currentVertex = current.Vertices[first + x];
                        var oldVertex = old.Vertices[first + x];
                        bool compact = _bytes[currentVertex.Offset] is 0xfd or 0xfe;
                        int skip = compact ? 1 : 0;
                        int length = compact ? 2 : currentVertex.MaterialCount * 3;
                        if (compact != (previous._bytes[oldVertex.Offset] is 0xfd or 0xfe) ||
                            currentVertex.MaterialCount != oldVertex.MaterialCount ||
                            !_bytes.AsSpan(currentVertex.Offset + skip, length).SequenceEqual(
                                previous._bytes.AsSpan(oldVertex.Offset + skip, length)))
                            changes[i] = changes[i].Include(x, y);
                    }
                }
            }
            return true;
        }

        internal void ReadPaintAtlasWeights98(int boardX, int boardY, int x, int y,
            ReadOnlySpan<int> slots, Span<float> weights)
        {
            var vertex = Find(boardX, boardY).Vertices[(y + 2) * 76 + x + 2];
            weights.Clear();
            if (_bytes[vertex.Offset] is 0xfd or 0xfe)
            {
                weights[slots[_bytes[vertex.Offset + 1]]] = 255f;
                return;
            }
            for (int n = 0; n < vertex.MaterialCount; n++)
            {
                int offset = vertex.Offset + n * 3;
                weights[slots[_bytes[offset]]] += _bytes[offset + 1];
            }
        }

        internal void ReadPaintLayers98(int boardX, int boardY, int x, int y, ReadOnlySpan<int> slots, Span<byte> packed)
        {
            var vertex = Find(boardX, boardY).Vertices[(y + 2) * 76 + x + 2];
            packed.Clear();
            if (_bytes[vertex.Offset] is 0xfd or 0xfe)
            {
                GroundPaintLayers98.WriteLayer(packed, slots[_bytes[vertex.Offset + 1]], 255, _bytes[vertex.Offset + 2]);
                return;
            }
            if (vertex.MaterialCount > GroundPaintLayers98.Slots)
                throw new InvalidDataException("A terrain vertex has more than three original material slots.");
            for (int i = 0; i < vertex.MaterialCount; i++)
            {
                int offset = vertex.Offset + i * 3;
                GroundPaintLayers98.WriteLayer(packed.Slice(i * 4, 4), slots[_bytes[offset]],
                    _bytes[offset + 1], _bytes[offset + 2]);
            }
        }

        // Visit slots in the same visible vertex and material order as Build.
        // Shared resources in unused palette slots do not occupy GPU layers.
        internal bool VisitPaintAtlasSlots98(int boardX, int boardY, Func<int, bool> visit)
        {
            var section = Find(boardX, boardY);
            for (int y = 2; y < 75; y++)
            for (int x = 2; x < 75; x++)
            {
                var vertex = section.Vertices[y * 76 + x];
                if (_bytes[vertex.Offset] is 0xfd or 0xfe)
                {
                    if (!visit(_bytes[vertex.Offset + 1])) return false;
                }
                else
                {
                    for (int n = 0; n < vertex.MaterialCount; n++)
                        if (!visit(_bytes[vertex.Offset + n * 3])) return false;
                }
            }
            return true;
        }

        // The blank-route catalogue is ordered by first use in the visible
        // core. Check that exact sequence, including membership, before
        // writing any in-place patch against its current GPU slot numbers.
        internal bool MatchesPaintAtlasPalette98(IReadOnlyList<SectionInfo> sections, int[][] slots,
            int paletteCount, bool matchesUnusedDefault)
        {
            var seen = new bool[paletteCount];
            int next = 0;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = Find(sections[i].H, sections[i].V);
                for (int y = 2; y < 75; y++)
                for (int x = 2; x < 75; x++)
                {
                    var vertex = section.Vertices[y * 76 + x];
                    if (_bytes[vertex.Offset] is 0xfd or 0xfe)
                    {
                        if (!Admit(slots[i][_bytes[vertex.Offset + 1]])) return false;
                    }
                    else
                        for (int n = 0; n < vertex.MaterialCount; n++)
                            if (!Admit(slots[i][_bytes[vertex.Offset + n * 3]])) return false;
                }
            }
            return next == paletteCount || (next == 0 && matchesUnusedDefault);

            bool Admit(int index)
            {
                if (index < 0) return false;
                if (seen[index]) return true;
                if (index != next) return false;
                seen[index] = true;
                next++;
                return true;
            }
        }
    }
}

namespace TrainzLab.Engine.Surveyor.CoreOperations18
{
    public sealed partial class SurveyorGroundTextures18
    {
        internal bool TryMapPaintAtlas98(SurveyorNativeGround ground, IReadOnlyList<SectionInfo> sections,
            IReadOnlyList<string> palette, IReadOnlyList<int> materials, out int[][] slots)
        {
            slots = new int[sections.Count][];
            var original = _assets.Ground!;
            if (_available97f1 is null)
                return TryMapInstalledPaintAtlas98(ground, sections, original, palette, materials, slots);

            var dynamicIndices = palette.Select((path, index) => (path, index))
                .ToDictionary(row => row.path, row => row.index, StringComparer.Ordinal);
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                var keys = ground.PaletteAt(section.H, section.V);
                slots[i] = new int[keys.Count];
                for (int slot = 0; slot < keys.Count; slot++)
                {
                    int index = -1;
                    if (keys[slot] is { } key)
                    {
                        if (TexturePath94(key) is not { } path || !dynamicIndices.TryGetValue(path, out index))
                            index = -1;
                    }
                    slots[i][slot] = index;
                }
            }
            return ground.MatchesPaintAtlasPalette98(sections, slots, palette.Count,
                palette.Count == 1 && palette[0] == original.Palette[0]);
        }

        private bool TryMapInstalledPaintAtlas98(SurveyorNativeGround ground, IReadOnlyList<SectionInfo> sections,
            GroundData original, IReadOnlyList<string> palette, IReadOnlyList<int> materials, int[][] slots)
        {
            int next = original.Palette.Count;
            if (palette.Count < next || materials.Count != palette.Count ||
                original.PaletteMaterials.Length != next) return false;
            for (int i = 0; i < next; i++)
                if (original.Palette[i] != palette[i] || original.PaletteMaterials[i] != materials[i])
                    return false;

            Dictionary<SurveyorNativeKuid, int>? shared = null;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                var keys = ground.PaletteAt(section.H, section.V);
                int[] indices = slots[i] = new int[keys.Count];
                bool needsVisit = false;
                for (int slot = 0; slot < keys.Count; slot++)
                {
                    indices[slot] = -1;
                    if (keys[slot] is not { } key) continue;
                    if (_textures.TryGetValue(key, out int index)) indices[slot] = index;
                    else needsVisit = true;
                }
                if (needsVisit && !ground.VisitPaintAtlasSlots98(section.H, section.V, Admit)) return false;

                bool Admit(int slot)
                {
                    if (indices[slot] >= 0) return true;
                    if (keys[slot] is not { } key || !_sharedTextures98.TryGetValue(key, out var asset)) return false;
                    shared ??= new();
                    if (!shared.TryGetValue(key, out int index))
                    {
                        // Build appends on first use, with separate slots even
                        // when two KUIDs share an image path.
                        if (next >= palette.Count || palette[next] != asset.Texture || materials[next] != asset.MaterialId)
                            return false;
                        index = next++;
                        shared.Add(key, index);
                    }
                    indices[slot] = index;
                    return true;
                }
            }
            return next == palette.Count;
        }
    }
}

namespace TrainzLab.Engine.Surveyor.Backend21
{
    public sealed partial class SurveyorGroundPublication21
    {
        private Scene.SurveyorPaintAtlasLayout98? _atlasLayout98;
        private bool _atlasRequiresRebuild98;

        private bool TryPublishPaintAtlas98(SurveyorNativeGround previous, SurveyorNativeGround current, TerrainData terrain)
        {
            if (_weights is null || _atlasLayout98 is not { } layout || !layout.Matches(terrain) ||
                _scene.GroundWeightAtlasLayout922 is not { } atlas ||
                atlas.Fields != checked(terrain.Sections.Count * _scene.GroundWeightLayers)) return false;

            var changes = new Scene.SurveyorPaintAtlasRect98[terrain.Sections.Count];
            if (!current.TryGetPaintAtlasChanges98(previous, terrain.Sections, changes)) return false;
            if (Array.TrueForAll(changes, rect => rect.Empty)) return true;
            if (!_resources.TryMapPaintAtlas98(current, terrain.Sections, layout.Palette, layout.Materials, out var slots))
                return false;

            var regions = layout.BuildRegions(current, slots, changes, atlas, _scene.GroundWeightLayers);
            // A failed partial GPU upload invalidates its identity. The regular
            // publisher must reconstruct both arrays before reporting it current.
            _atlasRequiresRebuild98 = true;
            _weights.UploadPaintAtlasRegions98(regions);
            _weights.PaintLayers98?.Update(current, terrain, slots, changes);
            _atlasRequiresRebuild98 = false;
            return true;
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class Scene
    {
        internal readonly record struct SurveyorPaintAtlasRect98(int Left, int Top, int Width, int Height)
        {
            internal bool Empty => Width == 0;
            internal int Right => Left + Width - 1;
            internal int Bottom => Top + Height - 1;
            internal SurveyorPaintAtlasRect98 Include(int x, int y)
            {
                if (Empty) return new(x, y, 1, 1);
                int left = Math.Min(Left, x), top = Math.Min(Top, y);
                return new(left, top, Math.Max(Right, x) - left + 1, Math.Max(Bottom, y) - top + 1);
            }
        }

        internal sealed class SurveyorPaintAtlasLayout98
        {
            private const int Size = GroundWeightAtlas922.FieldSize, Last = Size - 1;
            private readonly SectionInfo[] _sections;
            private readonly Dictionary<(int X, int Y), int> _bySector;
            internal readonly string[] Palette;
            internal readonly int[] Materials;
            private readonly record struct BoardTexel(int Board, int X, int Y);

            internal SurveyorPaintAtlasLayout98(TerrainData terrain, GroundData ground)
            {
                _sections = terrain.Sections.ToArray();
                _bySector = _sections.Select((section, index) => (section, index)).
                    ToDictionary(row => (row.section.H, row.section.V), row => row.index);
                Palette = ground.Palette.ToArray();
                Materials = ground.PaletteMaterials.ToArray();
            }

            internal bool Matches(TerrainData terrain)
            {
                if (terrain.Sections.Count != _sections.Length) return false;
                for (int i = 0; i < _sections.Length; i++)
                {
                    var current = terrain.Sections[i];
                    var old = _sections[i];
                    if (current.H != old.H || current.V != old.V ||
                        current.VertexStart != old.VertexStart || current.VertexCount != Size * Size) return false;
                }
                return true;
            }

            internal List<Texture2DArray.PaintAtlasRegion98> BuildRegions(SurveyorNativeGround source, int[][] slots,
                SurveyorPaintAtlasRect98[] dirty, GroundWeightAtlas922 atlas, int layers)
            {
                var affected = (SurveyorPaintAtlasRect98[])dirty.Clone();
                for (int board = 0; board < dirty.Length; board++)
                {
                    var rect = dirty[board];
                    if (rect.Empty) continue;
                    if (rect.Left == 0) Extend(board, -1, 0, Last, rect.Top, Last, rect.Bottom);
                    if (rect.Right == Last) Extend(board, 1, 0, 0, rect.Top, 0, rect.Bottom);
                    if (rect.Top == 0) Extend(board, 0, -1, rect.Left, Last, rect.Right, Last);
                    if (rect.Bottom == Last) Extend(board, 0, 1, rect.Left, 0, rect.Right, 0);
                    if (rect.Left == 0 && rect.Top == 0) Extend(board, -1, -1, Last, Last, Last, Last);
                    if (rect.Right == Last && rect.Top == 0) Extend(board, 1, -1, 0, Last, 0, Last);
                    if (rect.Left == 0 && rect.Bottom == Last) Extend(board, -1, 1, Last, 0, Last, 0);
                    if (rect.Right == Last && rect.Bottom == Last) Extend(board, 1, 1, 0, 0, 0, 0);
                }

                var regions = new List<Texture2DArray.PaintAtlasRegion98>();
                int channels = layers * 4;
                var weights = new float[4 * channels];
                for (int board = 0; board < affected.Length; board++)
                {
                    var rect = affected[board];
                    if (rect.Empty) continue;
                    int fieldBytes = rect.Width * rect.Height * 4;
                    var rgba = new byte[fieldBytes * layers];
                    for (int y = rect.Top; y <= rect.Bottom; y++)
                    for (int x = rect.Left; x <= rect.Right; x++)
                    {
                        int sourceOffset = Sample(board, x, y);
                        int texel = (y - rect.Top) * rect.Width + x - rect.Left;
                        for (int layer = 0; layer < layers; layer++)
                        for (int channel = 0; channel < 4; channel++)
                            rgba[layer * fieldBytes + texel * 4 + channel] =
                                ToWeightByte(weights[sourceOffset + layer * 4 + channel]);
                    }
                    for (int layer = 0; layer < layers; layer++)
                    {
                        int field = board * layers + layer;
                        int tile = field % atlas.FieldsPerPage;
                        regions.Add(new(tile % atlas.Columns * Size + rect.Left, tile / atlas.Columns * Size + rect.Top,
                            field / atlas.FieldsPerPage, rect.Width, rect.Height, rgba, layer * fieldBytes));
                    }
                }
                return regions;

                void Extend(int board, int dx, int dy, int left, int top, int right, int bottom)
                {
                    if (TryPeer(board, dx, dy, out int peer))
                        affected[peer] = affected[peer].Include(left, top).Include(right, bottom);
                }

                int Sample(int board, int x, int y)
                {
                    int dx = x == 0 ? -1 : x == Last ? 1 : 0;
                    int dy = y == 0 ? -1 : y == Last ? 1 : 0;
                    if (dx == 0 && dy == 0)
                    {
                        Read(new(board, x, y), 0);
                        return 0;
                    }

                    Span<BoardTexel> copies = stackalloc BoardTexel[4];
                    copies[0] = new(board, x, y);
                    int count = 1;
                    if (dx != 0 && TryPeer(board, dx, 0, out int horizontal))
                        copies[count++] = new(horizontal, Last - x, y);
                    if (dy != 0 && TryPeer(board, 0, dy, out int vertical))
                        copies[count++] = new(vertical, x, Last - y);
                    if (dx != 0 && dy != 0 && TryPeer(board, dx, dy, out int diagonal))
                        copies[count++] = new(diagonal, Last - x, Last - y);

                    for (int i = 1; i < count; i++)
                    {
                        var insert = copies[i];
                        int j = i;
                        while (j > 0 && insert.Board < copies[j - 1].Board) { copies[j] = copies[j - 1]; j--; }
                        copies[j] = insert;
                    }
                    int own = 0;
                    for (int i = 0; i < count; i++)
                    {
                        Read(copies[i], i);
                        if (copies[i].Board == board) own = i;
                    }
                    // The full publisher processes section order, then east
                    // and south. Distinct world vertices never share a weight.
                    for (int i = 0; i < count; i++)
                    {
                        var copy = copies[i];
                        if (copy.X == Last && TryPeer(copy.Board, 1, 0, out int east))
                            Average(i, east, copies[..count]);
                        if (copy.Y == Last && TryPeer(copy.Board, 0, 1, out int south))
                            Average(i, south, copies[..count]);
                    }
                    return own * channels;
                }

                void Read(BoardTexel texel, int index)
                {
                    var section = _sections[texel.Board];
                    source.ReadPaintAtlasWeights98(section.H, section.V, texel.X, texel.Y, slots[texel.Board],
                        weights.AsSpan(index * channels, channels));
                }

                void Average(int a, int peer, ReadOnlySpan<BoardTexel> copies)
                {
                    for (int b = 0; b < copies.Length; b++)
                        if (copies[b].Board == peer) { AverageGroundVertex(weights, a, weights, b, channels); return; }
                    throw new InvalidOperationException("Paint atlas seam peer is absent.");
                }
            }

            private bool TryPeer(int board, int dx, int dy, out int peer)
            {
                var section = _sections[board];
                return _bySector.TryGetValue((section.H + dx, section.V + dy), out peer);
            }
        }
    }

    public sealed partial class Texture2DArray
    {
        internal readonly record struct PaintAtlasRegion98(int X, int Y, int Layer, int Width, int Height, byte[] Rgba, int Offset);

        // This live editor publication runs on the GL context owner. Arrays
        // are immutable while this method pins and submits their rectangles.
        internal void UploadPaintAtlasRegions98(IReadOnlyList<PaintAtlasRegion98> regions)
        {
            if (_handle == 0 || _mipmaps) throw new InvalidOperationException("Expected the live mipmap-free weight atlas.");
            foreach (var region in regions)
                if (region.X < 0 || region.Y < 0 || region.Width <= 0 || region.Height <= 0 ||
                    region.X + region.Width > Width || region.Y + region.Height > Height ||
                    (uint)region.Layer >= (uint)Layers || region.Offset < 0 ||
                    region.Offset + region.Width * region.Height * 4 > region.Rgba.Length)
                    throw new InvalidDataException("Paint atlas upload exceeds its field.");

            int bound = GL.GetInteger(GetPName.TextureBinding2DArray);
            int unpack = GL.GetInteger(GetPName.UnpackAlignment);
            GL.BindTexture(TextureTarget.Texture2DArray, _handle);
            GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            try
            {
                foreach (var region in regions)
                {
                    var pinned = GCHandle.Alloc(region.Rgba, GCHandleType.Pinned);
                    try
                    {
                        GL.TexSubImage3D(TextureTarget.Texture2DArray, 0, region.X, region.Y, region.Layer,
                            region.Width, region.Height, 1, PixelFormat.Rgba, PixelType.UnsignedByte,
                            IntPtr.Add(pinned.AddrOfPinnedObject(), region.Offset));
                    }
                    finally { pinned.Free(); }
                }
            }
            finally
            {
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, unpack);
                GL.BindTexture(TextureTarget.Texture2DArray, bound);
            }
        }
    }
}
#endif
