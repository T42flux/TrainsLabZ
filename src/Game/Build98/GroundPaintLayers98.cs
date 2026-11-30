using System.Buffers.Binary;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original ground material slots and transforms, packed for GPU sampling.</summary>
internal sealed class GroundPaintLayers98 : IDisposable
{
    internal const int Slots = 3;
    internal const int VertexBytes = Slots * 4;
    private const int Fields = Slots + 1;
    private const int Size = GroundWeightAtlas922.FieldSize;

    internal Texture2DArray Texture { get; }
    internal GroundWeightAtlas922 Layout { get; }

    private GroundPaintLayers98(Texture2DArray texture, GroundWeightAtlas922 layout)
    {
        Texture = texture;
        Layout = layout;
    }

    internal static void WriteLayer(Span<byte> target, int palette, byte weight, byte transform)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(target, checked((ushort)palette));
        target[2] = weight;
        target[3] = transform;
    }

    internal static GroundPaintLayers98 Build(GroundData ground, TerrainData terrain)
    {
        var sections = terrain.Sections;
        var boardAt = sections.Select((board, index) => (board, index))
            .ToDictionary(entry => (entry.board.H, entry.board.V), entry => entry.index);
        var layout = GroundWeightAtlas922.Create(checked(sections.Count * Fields));
        var texture = new Texture2DArray(layout.Width, layout.Height, layout.Pages,
            TextureMinFilter.Nearest, TextureMagFilter.Nearest, mipmaps: false, repeat: false);
        try
        {
            byte[]? packed = ground.PackedLayers98;
            if (packed is not null && packed.Length != checked(ground.Indices.Length * VertexBytes))
                throw new InvalidDataException("Ground material slots do not align with the terrain vertices.");
            var layers = packed is null ? ground.Layers : null;
            var field = new byte[Size * Size * 4];
            var page = new byte[layout.Width * layout.Height * 4];
            for (int board = 0; board < sections.Count; board++)
            {
                var section = sections[board];
                if (section.VertexCount != Size * Size)
                    throw new InvalidDataException("The ground paint field requires a complete terrain board.");
                for (int slot = 0; slot < Slots; slot++)
                {
                    for (int local = 0; local < section.VertexCount; local++)
                    {
                        int vertex = section.VertexStart + local;
                        var destination = field.AsSpan(local * 4, 4);
                        if (packed is not null)
                        {
                            packed.AsSpan(vertex * VertexBytes + slot * 4, 4).CopyTo(destination);
                            continue;
                        }
                        var row = layers![vertex];
                        if (row.Length > Slots) throw new InvalidDataException("A terrain vertex has more than three material slots.");
                        destination.Clear();
                        if (slot < row.Length)
                            WriteLayer(destination, row[slot].TextureIndex, row[slot].Weight, row[slot].Rotation);
                    }
                    CommitField(board * Fields + slot);
                }

                Array.Clear(field);
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (boardAt.TryGetValue((section.H + x, section.V + y), out int peer))
                        BinaryPrimitives.WriteInt32LittleEndian(field.AsSpan(((y + 1) * Size + x + 1) * 4, 4), peer + 1);
                CommitField(board * Fields + Slots);
            }
            return new(texture, layout);

            void CommitField(int index)
            {
                layout.CopyField(index, field, page);
                if ((index + 1) % layout.FieldsPerPage != 0 && index + 1 != layout.Fields) return;
                texture.UploadLayer97f11(index / layout.FieldsPerPage, page, transferPixels: true, generateMipmaps: false);
                if (index + 1 != layout.Fields) page = new byte[page.Length];
            }
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    public void Dispose() => Texture.Dispose();

#if TRAINZLAB_SURVEYOR_90S1
    internal void Update(Surveyor.Native.SurveyorNativeGround source, TerrainData terrain, int[][] slots,
        Scene.SurveyorPaintAtlasRect98[] changes)
    {
        var regions = new List<Texture2DArray.PaintAtlasRegion98>();
        Span<byte> vertex = stackalloc byte[VertexBytes];
        for (int board = 0; board < changes.Length; board++)
        {
            var rect = changes[board];
            if (rect.Empty) continue;
            var section = terrain.Sections[board];
            var fields = new byte[Slots][];
            for (int layer = 0; layer < Slots; layer++) fields[layer] = new byte[rect.Width * rect.Height * 4];
            int pixel = 0;
            for (int y = rect.Top; y <= rect.Bottom; y++)
            for (int x = rect.Left; x <= rect.Right; x++)
            {
                source.ReadPaintLayers98(section.H, section.V, x, y, slots[board], vertex);
                for (int layer = 0; layer < Slots; layer++)
                    vertex.Slice(layer * 4, 4).CopyTo(fields[layer].AsSpan(pixel * 4, 4));
                pixel++;
            }
            for (int layer = 0; layer < Slots; layer++)
            {
                int field = board * Fields + layer;
                int tile = field % Layout.FieldsPerPage;
                regions.Add(new(tile % Layout.Columns * Size + rect.Left, tile / Layout.Columns * Size + rect.Top,
                    field / Layout.FieldsPerPage, rect.Width, rect.Height, fields[layer], 0));
            }
        }
        Texture.UploadPaintAtlasRegions98(regions);
    }
#endif
}
