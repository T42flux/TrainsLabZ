using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>build97-fix1: one installed ground texture a blank route may paint with (template manifest
/// ground.availablePalette97f1: KUID, catalogue texture, material and the exact GND palette key words).</summary>
public sealed record BlankGroundTexture97f1(string Kuid, string Texture, int MaterialId, uint Content, uint Packed);

/// <summary>build97-fix1 blank New Route ground for Driver. A route made from the blank template owns ALL of its ground:
/// its baseboards (added/removed in the Surveyor), heights, paint and water come from the player's own GND, so the
/// route's terrain (73 x 73 vertices per 720 m board, 10 m tiles), ground layers (palette = the textures it uses),
/// water cells and native height grids are built from that file, before the existing edited-domain conversions run
/// (they then see the same ground as their original and convert track, objects and trains as usual).</summary>
public static class BlankRouteGround97f1
{
    public sealed record Result(TerrainData Terrain, GroundData Ground, WaterData? Water, AuthoredTerrainData Authored);
    private static readonly Dictionary<string, Vector3> TextureAverage = new(StringComparer.Ordinal);

    public static IReadOnlyList<BlankGroundTexture97f1>? Available(string assetsDir, string mapId)
    {
        string path = Path.Combine(assetsDir, "maps", mapId, "manifest.json"); if (!File.Exists(path)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        if (!doc.RootElement.TryGetProperty("ground", out var g) || !g.TryGetProperty("availablePalette97f1", out var a)) return null;
        return a.EnumerateArray().Select(e => new BlankGroundTexture97f1(e.GetProperty("kuid").GetString()!, e.GetProperty("texture").GetString()!,
            e.GetProperty("materialId").GetInt32(), e.GetProperty("content").GetUInt32(), e.GetProperty("packed").GetUInt32())).ToArray();
    }

    private static Vector3 Average(SceneAssets assets, string texture)
    {
        lock (TextureAverage)
        {
            if (TextureAverage.TryGetValue(texture, out var known)) return known;
            var image = assets.Textures[texture]; double r = 0, g = 0, b = 0; int n = image.Rgba.Length / 4;
            for (int i = 0; i < n; i++) { r += image.Rgba[i * 4]; g += image.Rgba[i * 4 + 1]; b += image.Rgba[i * 4 + 2]; }
            var value = n == 0 ? new Vector3(.43f) : new Vector3((float)(r / n / 255), (float)(g / n / 255), (float)(b / n / 255));
            TextureAverage[texture] = value; return value;
        }
    }

    public static Result Build(SceneAssets assets, byte[] gndBytes)
    {
        var available = Available(assets.AssetsDir, assets.MapId) ?? throw new InvalidDataException("Blank route ground textures are not installed.");
        var byKey = new Dictionary<(int User, uint Content), BlankGroundTexture97f1>();
        foreach (var a in available) { var k = new SurveyorNativeKuid(a.Content, a.Packed); byKey.TryAdd((k.User, k.Content), a); }
        var grid = available.FirstOrDefault(a => a.Kuid == "-1:6270") ?? available[0];
        var ground = new SurveyorNativeGround(gndBytes);
        var sections = ground.Sections;
        if (sections.Count == 0) throw new InvalidDataException("A route needs at least one baseboard.");
        const int G = 73, P = 76;
        var vertices = new float[sections.Count * G * G * TerrainData.VertexStrideFloats];
        var indices = new uint[sections.Count * 72 * 72 * 6];
        var infos = new List<SectionInfo>(sections.Count);
        var palette = new List<string>(); var materials = new List<int>(); var paletteAt = new Dictionary<string, int>(StringComparer.Ordinal);
        int PaletteIndex(BlankGroundTexture97f1 t)
        {
            if (!paletteAt.TryGetValue(t.Texture, out int i)) { i = palette.Count; palette.Add(t.Texture); materials.Add(t.MaterialId); paletteAt[t.Texture] = i; }
            return i;
        }
        var layers = new GroundLayer[sections.Count * G * G][]; var dominant = new ushort[layers.Length];
        var authored = new MemoryStream(); var writer = new BinaryWriter(authored);
        writer.Write("NTH1"u8); writer.Write(1u); writer.Write(SHA256.HashData(gndBytes));
        writer.Write(Convert.FromHexString(assets.AuthoredRoute?.Sha256 ?? throw new InvalidDataException("Blank route ground needs its route track identity.")));
        writer.Write((uint)sections.Count);
        var water = new List<WaterCell>();
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (int s = 0; s < sections.Count; s++)
        {
            var section = sections[s]; var keys = ground.PaletteAt(section.X, section.Y);
            var heights = new float[P * P];
            writer.Write((uint)(ushort)(short)section.X | ((uint)(ushort)(short)section.Y << 16));
            for (int y = 0; y < P; y++)
                for (int x = 0; x < P; x++)
                {
                    uint bits = ground.VertexAt(section.X, section.Y, x, y).HeightBits; float h = BitConverter.UInt32BitsToSingle(bits);
                    if (!float.IsFinite(h)) throw new InvalidDataException("Nonfinite baseboard height.");
                    heights[y * P + x] = h; writer.Write(bits);
                }
            float sectionLow = float.PositiveInfinity, sectionHigh = float.NegativeInfinity; int start = s * G * G;
            for (int ly = 0; ly < G; ly++)
                for (int lx = 0; lx < G; lx++)
                {
                    int px = lx + 2, py = ly + 2; float h = heights[py * P + px];
                    var normal = Vector3.Normalize(new Vector3(heights[py * P + px - 1] - heights[py * P + px + 1], 20, heights[(py + 1) * P + px] - heights[(py - 1) * P + px]));
                    var row = new List<GroundLayer>(3); var colour = Vector3.Zero; float weights = 0; int strongest = -1, best = -1;
                    foreach (var m in ground.VertexAt(section.X, section.Y, px, py).Materials)
                    {
                        var key = m.Slot < keys.Count ? keys[m.Slot] : null;
                        var texture = grid;
                        if (key is { } k)
                        {
                            if (assets.LocalAddons98.Ground.TryGetValue(k, out var found) ||
                                byKey.TryGetValue((k.User, k.Content), out found))
                                texture = found;
                            else if (k.User > 0)
                                throw new InvalidDataException("Saved ground texture is unavailable: " + k);
                        }
                        int index = PaletteIndex(texture); row.Add(new GroundLayer { TextureIndex = (ushort)index, Weight = m.Weight, Rotation = m.Rotation });
                        colour += Average(assets, texture.Texture) * m.Weight; weights += m.Weight;
                        if (m.Weight > best) { best = m.Weight; strongest = index; }
                    }
                    if (row.Count == 0) { int index = PaletteIndex(grid); row.Add(new GroundLayer { TextureIndex = (ushort)index, Weight = 255 }); colour = Average(assets, grid.Texture) * 255; weights = 255; strongest = index; }
                    int v = start + ly * G + lx, o = v * TerrainData.VertexStrideFloats; var c = colour / MathF.Max(1, weights);
                    vertices[o] = section.X * 720f + lx * 10f; vertices[o + 1] = h; vertices[o + 2] = -(section.Y * 720f + ly * 10f);
                    vertices[o + 3] = normal.X; vertices[o + 4] = normal.Y; vertices[o + 5] = normal.Z; vertices[o + 6] = c.X; vertices[o + 7] = c.Y; vertices[o + 8] = c.Z;
                    layers[v] = row.ToArray(); dominant[v] = (ushort)strongest;
                    sectionLow = MathF.Min(sectionLow, h); sectionHigh = MathF.Max(sectionHigh, h);
                }
            int ip = s * 72 * 72 * 6;
            for (int ty = 0; ty < 72; ty++)
                for (int tx = 0; tx < 72; tx++)
                {
                    uint k = (uint)(start + ty * G + tx);
                    indices[ip++] = k + 74; indices[ip++] = k + 73; indices[ip++] = k; indices[ip++] = k + 1; indices[ip++] = k + 74; indices[ip++] = k;
                }
            infos.Add(new SectionInfo { H = section.X, V = section.Y, WorldX = section.X * 720f, WorldY = section.Y * 720f, VertexStart = start, VertexCount = G * G,
                IndexStart = s * 72 * 72 * 6, HeightMin = sectionLow, HeightMax = sectionHigh });
            low = MathF.Min(low, sectionLow); high = MathF.Max(high, sectionHigh);
            foreach (var cell in ground.WaterAt(section.X, section.Y))
            {
                float h = BitConverter.UInt32BitsToSingle(cell.HeightBits);
                if (cell.X < 0 || cell.X >= 36 || cell.Y < 0 || cell.Y >= 36 || !float.IsFinite(h)) throw new InvalidDataException("Invalid baseboard water cell.");
                water.Add(new WaterCell(section.X, section.Y, cell.X, cell.Y, h));
            }
        }
        writer.Flush(); byte[] raw = authored.ToArray();
        string hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
        var terrain = new TerrainData { Vertices = vertices, Indices = indices, Sections = infos, HeightMin = low, HeightMax = high };
        var groundData = new GroundData { Palette = palette, PaletteMaterials = materials.ToArray(), Indices = dominant, Layers = layers, NoTextureIndex = 65535 };
        return new(terrain, groundData, Water(assets, water), AuthoredTerrainData.Read(raw, hash(raw), hash(gndBytes), assets.AuthoredRoute!.Sha256));
    }

    /// <summary>The template's water look (water.json colour/settings/opacity) on the player's own water cells.</summary>
    private static WaterData? Water(SceneAssets assets, List<WaterCell> cells)
    {
        if (cells.Count == 0) return new WaterData { Cells = [] };
        string dir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "water.json"))); var root = doc.RootElement; var s = root.GetProperty("settings");
        float[] V(JsonElement e, string key) => e.GetProperty(key).EnumerateArray().Select(v => v.GetSingle()).ToArray();
        var color = V(root, "color"); var scroll = V(s, "scroll"); var scale = V(s, "uvScale");
        string file = Path.Combine(dir, root.GetProperty("opacityFile").GetString()!);
        var image = ImageResult.FromMemory(File.ReadAllBytes(file), ColorComponents.RedGreenBlueAlpha);
        return new WaterData { Cells = cells.ToArray(), Color = new(color[0], color[1], color[2], color[3]), OpacityAmount = s.GetProperty("opacityAmount").GetSingle(),
            Scroll = new(scroll[0], scroll[1]), UvScale = new(scale[0], scale[1]), Period = s.GetProperty("period").GetSingle(), WorldSize = s.GetProperty("worldSize").GetSingle(),
            Frequency = s.GetProperty("frequency").GetSingle(), Speed = s.GetProperty("speed").GetSingle(), Octaves = (int)s.GetProperty("octaves").GetSingle(),
            NormalScale = s.GetProperty("normalScale").GetSingle(), Opacity = new TextureImage { Path = file, Width = image.Width, Height = image.Height, Rgba = image.Data, HasAlpha = true } };
    }
}

public sealed partial class SceneAssets
{
    private GroundData? _ground97f1;
    private WaterData? _water97f1;
    private bool _blankRouteGround97f1;
    /// <summary>True when this scene's ground was rebuilt from a blank route's own GND (build97-fix1).</summary>
    public bool BlankRouteGround97f1 => _blankRouteGround97f1;
    private byte[]? _gnd97f1;
    internal SceneAssets WithBlankRouteGround97f1(byte[] gnd)
    {
        var built = TrainzLab.Assets.BlankRouteGround97f1.Build(this, gnd);
        var view = (SceneAssets)MemberwiseClone();
        view.originalTerrainHeight93 = built.Terrain; view._ground97f1 = built.Ground; view._water97f1 = built.Water;
        view.originalAuthoredTerrainHeight93 = built.Authored; view._blankRouteGround97f1 = true; view._gnd97f1 = (byte[])gnd.Clone();
        return view;
    }
    /// <summary>The Map's board colours for a blank route: each board's original 64 x 64 minimap tile from its GND
    /// (row 0 = north edge there; the Map raster runs south to north).</summary>
    internal TrainzLab.Engine.NativeMapTerrainSource? BlankRouteMap97f1()
    {
        if (_gnd97f1 is not { } gnd) return null;
        var ground = new SurveyorNativeGround(gnd); var boards = new List<TrainzLab.Engine.NativeMapTerrainSource.Board>();
        foreach (var s in ground.Sections)
        {
            byte[] tile = ground.TrailerAt(s.X, s.Y); var rgb = new byte[64 * 64 * 3];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    ushort v = BitConverter.ToUInt16(tile, (y * 64 + x) * 2); int o = ((63 - y) * 64 + x) * 3;
                    rgb[o] = (byte)((v & 31) * 255 / 31); rgb[o + 1] = (byte)(((v >> 5) & 63) * 255 / 63); rgb[o + 2] = (byte)(((v >> 11) & 31) * 255 / 31);
                }
            boards.Add(new(s.X, s.Y, Convert.ToHexString(SHA256.HashData(rgb)).ToLowerInvariant(), rgb));
        }
        return TrainzLab.Engine.NativeMapTerrainSource.FromBoards97f1(boards, Convert.ToHexString(SHA256.HashData(gnd)).ToLowerInvariant());
    }
}
