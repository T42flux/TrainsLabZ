using System.Text.Json;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Assets;

public readonly record struct WaterCell(int BoardH, int BoardV, int H, int V, float Height)
{
    public Vector3 Origin => new(BoardH * 720f + H * 20f, Height, -(BoardV * 720f + V * 20f));
}

/// <summary>Source coverage stays independent of terrain and rail fitting.</summary>
public sealed class WaterData
{
    public required WaterCell[] Cells { get; init; }
    public Vector4 Color { get; init; }
    public float OpacityAmount { get; init; }
    public Vector2 Scroll { get; init; }
    public Vector2 UvScale { get; init; } = Vector2.One;
    public float Period { get; init; }
    public float WorldSize { get; init; }
    public float Frequency { get; init; }
    public float Speed { get; init; }
    public int Octaves { get; init; }
    public float NormalScale { get; init; }
    public TextureImage? Opacity { get; init; }
    public string? SourceKuid97f11 { get; init; }

    public static WaterData? Load(string mapDir, JsonElement manifest)
    {
        if (!manifest.TryGetProperty("water",out var contract)) return null;
        if (contract.GetProperty("schema").GetString() != "source-water/1")
            throw new InvalidDataException("Unsupported water contract");
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(mapDir,contract.GetProperty("file").GetString()!)));
        var root=doc.RootElement;
        if (root.GetProperty("schema").GetString() != "source-water/1" ||
            root.GetProperty("tileMetres").GetSingle() != 20 || root.GetProperty("boardMetres").GetSingle() != 720 ||
            root.GetProperty("sourceSha256").GetString() != contract.GetProperty("sourceSha256").GetString())
            throw new InvalidDataException("Invalid source water geometry contract");
        var cells = root.GetProperty("cells").EnumerateArray().Select(c=>new WaterCell(
            c.GetProperty("boardH").GetInt32(),c.GetProperty("boardV").GetInt32(),
            c.GetProperty("h").GetInt32(),c.GetProperty("v").GetInt32(),c.GetProperty("height").GetSingle())).ToArray();
        if(cells.Length != root.GetProperty("cellCount").GetInt32() || cells.Length != contract.GetProperty("cellCount").GetInt32() ||
            cells.Any(c=>c.H<0 || c.H>=36 || c.V<0 || c.V>=36 || !float.IsFinite(c.Height)) ||
            cells.Select(c=>(c.BoardH,c.BoardV,c.H,c.V)).Distinct().Count() != cells.Length)
            throw new InvalidDataException("Invalid, missing or duplicate source water cells");
        string? sourceKuid = root.TryGetProperty("kuid", out var kuid) && kuid.ValueKind == JsonValueKind.Array && kuid.GetArrayLength() >= 2
            ? $"{kuid[0].GetInt32()}:{kuid[1].GetInt32()}" : null;
        // Dry authored routes can still define the material for newly drawn water.
        if(cells.Length==0 && (!root.TryGetProperty("settings",out _) || !root.TryGetProperty("opacityFile",out _)))
            return new WaterData {Cells=cells,SourceKuid97f11=sourceKuid};
        float[] Values(JsonElement r,string key,int count)
        {
            var a=r.GetProperty(key).EnumerateArray().Select(v=>v.GetSingle()).ToArray();
            if(a.Length!=count || a.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid water "+key);
            return a;
        }
        float Scalar(JsonElement r,string key)
        {
            float v=r.GetProperty(key).GetSingle();
            if(!float.IsFinite(v))throw new InvalidDataException("Invalid water "+key);
            return v;
        }
        var color=Values(root,"color",4);
        var s=root.GetProperty("settings");var scroll=Values(s,"scroll",2);var scale=Values(s,"uvScale",2);
        float period=Scalar(s,"period"),world=Scalar(s,"worldSize"),octaves=Scalar(s,"octaves"),opacity=Scalar(s,"opacityAmount");
        if(period<=0 || world<=0 || octaves<1 || octaves>8 || octaves!=MathF.Floor(octaves) || opacity<0 || opacity>1 ||
            color.Any(v=>v<0||v>1) || Scalar(s,"maxAmplitude")!=0)
            throw new InvalidDataException("Unsupported source water settings");
        string file=Path.Combine(mapDir,root.GetProperty("opacityFile").GetString()!);
        var image=ImageResult.FromMemory(File.ReadAllBytes(file),ColorComponents.RedGreenBlueAlpha);
        return new WaterData {Cells=cells,SourceKuid97f11=sourceKuid,Color=new(color[0],color[1],color[2],color[3]),OpacityAmount=opacity,
            Scroll=new(scroll[0],scroll[1]),UvScale=new(scale[0],scale[1]),Period=period,WorldSize=world,
            Frequency=Scalar(s,"frequency"),Speed=Scalar(s,"speed"),Octaves=(int)octaves,NormalScale=Scalar(s,"normalScale"),
            Opacity=new TextureImage {Path=file,Width=image.Width,Height=image.Height,Rgba=image.Data,HasAlpha=true}};
    }

    public static (float[] Vertices,uint[] Indices) Geometry(IEnumerable<WaterCell> cells)
    {
        var verts=new List<float>();var indices=new List<uint>();
        foreach(var c in cells)
        {
            uint b=(uint)(verts.Count/8);var p=c.Origin;
            foreach(var offset in new[]{Vector2.Zero,new Vector2(20,0),new Vector2(0,-20),new Vector2(20,-20)})
                verts.AddRange(new[]{p.X+offset.X,p.Y,p.Z+offset.Y,0f,1f,0f,(p.X+offset.X)/20,-(p.Z+offset.Y)/20});
            indices.AddRange(new[]{b+3,b+2,b,b+1,b+3,b});
        }
        return (verts.ToArray(),indices.ToArray());
    }
}
