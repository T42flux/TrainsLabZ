using System.Security.Cryptography;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Exact existing native SetWater domain. Heights, materials, board
/// population/order and every opaque byte must survive a codec replay unchanged.</summary>
public sealed class UserWaterConversion93
{
    private readonly byte[] originalGround,currentGround;
    private readonly WaterCell[] originalCells,cells;
    private WaterData? sourceStyle;
    private UserWaterSceneConsumer93? consumer;
    public string MapId {get;}
    public string AssetsRoot {get;}
    public string OriginalGroundSha256 {get;}
    public string CurrentGroundSha256 {get;}
    public IReadOnlyList<WaterCell> Cells=>Array.AsReadOnly(cells);
    public IReadOnlyList<WaterCell> OriginalCells=>Array.AsReadOnly(originalCells);
    private UserWaterConversion93(string root,string map,byte[] original,byte[] current,WaterCell[] oldCells,WaterCell[] nextCells)
    {AssetsRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));MapId=map;originalGround=(byte[])original.Clone();currentGround=(byte[])current.Clone();originalCells=oldCells;cells=nextCells;OriginalGroundSha256=Hash(original);CurrentGroundSha256=Hash(current);}
    public static UserWaterConversion93 Prepare(string sceneRoot,string map,byte[] original,byte[] current)
    {
        var old=new SurveyorNativeGround(original);var next=new SurveyorNativeGround(current);var replay=new SurveyorNativeGround(original);
        if(!old.Sections.Select(s=>(s.X,s.Y)).SequenceEqual(next.Sections.Select(s=>(s.X,s.Y))))throw new NotSupportedException("Water conversion cannot add/drop/reorder native boards.");
        WaterCell[] Read(SurveyorNativeGround ground)=>ground.Sections.SelectMany(s=>ground.WaterAt(s.X,s.Y).Select(w=>new WaterCell(s.X,s.Y,w.X,w.Y,BitConverter.UInt32BitsToSingle(w.HeightBits)))).ToArray();
        var before=Read(old);var after=Read(next);
        foreach(var section in old.Sections)
        {
            var a=old.WaterAt(section.X,section.Y).ToDictionary(w=>(w.X,w.Y));var b=next.WaterAt(section.X,section.Y).ToDictionary(w=>(w.X,w.Y));
            foreach(var pair in a)
            {
                b.TryGetValue(pair.Key,out var target);
                if(target is null||target.HeightBits!=pair.Value.HeightBits)
                    replay.SetWater(section.X,section.Y,pair.Key.X,pair.Key.Y,target is null?null:BitConverter.UInt32BitsToSingle(target.HeightBits));
            }
            foreach(var target in next.WaterAt(section.X,section.Y))if(!a.ContainsKey((target.X,target.Y)))
                replay.SetWater(section.X,section.Y,target.X,target.Y,BitConverter.UInt32BitsToSingle(target.HeightBits));
        }
        if(!replay.Encode().AsSpan().SequenceEqual(current)||original.AsSpan().SequenceEqual(current))
            throw new NotSupportedException("Current ground is not a nonempty exact native water-only edit; terrain/material/opaque changes cannot be discarded.");
        return new(sceneRoot,map,original,current,before,after);
    }
    public void RequireCurrentNative(IReadOnlyDictionary<string,byte[]> native)
    {if(!native.TryGetValue("route/mapfile.gnd",out var ground)||!ground.AsSpan().SequenceEqual(currentGround))throw new InvalidDataException("Water plan and saved native ground differ.");}
    public void BindActualSource(SceneAssets actual)
    {
        if(actual.MapId!=MapId||!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(actual.AssetsDir)),AssetsRoot,StringComparison.OrdinalIgnoreCase)||actual.Water is not{}water)
            throw new InvalidDataException("Water conversion belongs to another actual source world.");
        if(water.Opacity is null||water.Period<=0||water.WorldSize<=0)throw new NotSupportedException("Water creation requires its real original colour/opacity/wave resource owner; no default water material is synthesized.");
        static string Key(WaterCell c)=>$"{c.BoardH}/{c.BoardV}/{c.H}/{c.V}/{BitConverter.SingleToUInt32Bits(c.Height)}";
        if(!water.Cells.Select(Key).Order(StringComparer.Ordinal).SequenceEqual(originalCells.Select(Key).Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Actual rendered water population differs from the verified original native source.");
        if(sourceStyle is not null&&!ReferenceEquals(sourceStyle,water))throw new InvalidOperationException("Water plan was already bound to another source owner.");sourceStyle=water;
    }
    internal WaterData RequireStyle(Scene actual)
    {if(sourceStyle is null||!ReferenceEquals(sourceStyle,actual.Assets.Water)||actual.Assets.MapId!=MapId||actual.WaterOpacity is null)throw new InvalidOperationException("Bind the real source water/material owner before GPU conversion.");return sourceStyle;}
    public UserWaterSceneConsumer93 Consume(Scene actual)
    {
        if(consumer is not null)throw new InvalidOperationException("Water source plan is single-consumption; reopen a fresh plan for restore.");
        _=RequireStyle(actual);var adopted=UserWaterSceneConsumer93.Adopt(this,actual);consumer=adopted;return adopted;
    }
    public void RequireConsumed(Scene actual)
    {if(consumer is null)throw new InvalidOperationException("Edited native water has no actual Scene consumer; Driver activation refused.");consumer.RequireCurrent(actual);}
    public void RequireConsumed()
    {if(consumer is null)throw new InvalidOperationException("Edited native water lacks an actual consumed Scene owner.");consumer.RequireCurrent();}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
