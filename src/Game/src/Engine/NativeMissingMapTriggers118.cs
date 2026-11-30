using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The four original Outback Trigger records omitted by the mesh-based
/// script export. Population5 admits their actual MOTrackside identity, saved
/// rail coordinate and20m serialized range; populations1..4 stay unchanged.</summary>
public static class NativeMissingMapTriggers118
{
    public sealed record Binding(TracksideObject Object,string Name,uint RecordId,float Inner,float Outer);
    private static readonly (int Offset,uint Id)[] SourceRows=[(42173,702),(42485,714),(42614,716),(42743,718)];
    public static IReadOnlyList<Binding> Load(string directory,AuthoredRouteData route,
        NativeObsSceneProjection93? edited=null)
    {
        if(Path.GetFileName(Path.TrimEndingDirectorySeparator(directory))==NativeRouteContent111.Rosworth)return RosworthMissingTriggers922.Load(directory,route);
        if(Path.GetFileName(Path.TrimEndingDirectorySeparator(directory))!="outback-australia")return [];
        var pins=new Dictionary<string,string>{
            ["source_attachments.json"]="a3f2e80988fbdbb92bd62f0827c64796afc13e4dfc89c52f32d540605910e800",
            ["source_scenery.json"]="13b7b94160871bbf898d4af7914290d425c49936152648f6de80548e39c39961",
            ["trackside_scripts.json"]="9ec0761b9d0a35d924824d5d12ad5f9c3d4a5be49c4a57552e940036be44217d",
            ["authored_route.trk"]="f1791b8095fe2857e5d9c3cc6b7c198299fda181146e9d0b1222f1f4dd11a0e3"};
        var bytes=new Dictionary<string,byte[]>();
        foreach(var pin in pins)
        {
            var raw=File.ReadAllBytes(Path.Combine(directory,pin.Key));
            if(!Convert.ToHexString(SHA256.HashData(raw)).Equals(pin.Value,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original missing Trigger source changed: "+pin.Key);
            bytes.Add(pin.Key,raw);
        }
        using var attachments=JsonDocument.Parse(bytes["source_attachments.json"]);using var scenery=JsonDocument.Parse(bytes["source_scenery.json"]);
        using var exported=JsonDocument.Parse(bytes["trackside_scripts.json"]);
        var rows=attachments.RootElement.GetProperty("instances").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var result=new List<Binding>();
        foreach(var key in SourceRows)
        {
            var row=rows[key.Offset];var record=records[key.Offset];
            if(row.GetProperty("tag").GetString()!="2Ost"||row.GetProperty("kuid").GetString()!="-1:6132"||record.GetProperty("recordId").GetUInt32()!=key.Id||record.GetProperty("kuid").GetString()!="-1:6132")throw new InvalidDataException("Missing Trigger is not its exact original2Ost record.");
            uint originalHandle=row.GetProperty("resolvedHandle").GetUInt32();
            float originalDistance=row.GetProperty("resolvedDistance").GetSingle();
            bool forward=row.GetProperty("resolvedForward").GetBoolean();
            if(exported.RootElement.GetProperty("objects").EnumerateArray().Any(r=>r.GetProperty("asset").GetProperty("kuid").GetString()=="-1:6132"&&r.TryGetProperty("host",out var h)&&h.TryGetProperty("source_handle",out var sh)&&sh.GetUInt32()==originalHandle&&h.GetProperty("source_distance").GetSingle()==originalDistance))throw new InvalidDataException("Missing Trigger duplicates an exported actor.");
            var coordinate=new NativeTrackCoordinate(checked((int)originalHandle),originalDistance,forward);
            float[] position=row.GetProperty("resolvedPosition").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            float yaw=row.GetProperty("yaw").GetSingle();
            // Original window words independently recovered from the pinned OBS.
            float inner=0,outer=BitConverter.UInt32BitsToSingle(1101004800);
            if(edited is not null)
            {
                var nativeKey=new NativeDomainKey93("route/mapfile.obs",key.Id);
                if(!edited.Actors.TryGetValue(nativeKey,out var projected)||projected.Actor.Tag!=0x74734f32||
                    NativeDomainBytes93.Kuid(projected.Actor.Resource)!="-1:6132")
                    throw new InvalidDataException("Edited world lost its original missing Trigger identity: "+key.Id);
                coordinate=projected.ResolvedCoordinate??projected.Actor.Coordinate??
                    throw new InvalidDataException("Edited Trigger has no saved native rail: "+key.Id);
                position=[projected.RenderPosition.X,projected.RenderPosition.Y,projected.RenderPosition.Z];
                yaw=projected.RenderYawDegrees;
                if(projected.Actor.HasPrimaryWindow)
                {
                    inner=BitConverter.UInt32BitsToSingle(projected.Actor.InnerBits);
                    outer=BitConverter.UInt32BitsToSingle(projected.Actor.OuterBits);
                }
            }
            if(coordinate.Edge<0||!route.Links.ContainsKey((uint)coordinate.Edge)||
                !float.IsFinite(coordinate.Distance)||coordinate.Distance<0||
                !float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<0)
                throw new InvalidDataException("Original missing Trigger has no valid source rail or range: "+key.Id);
            string name=row.GetProperty("name").GetString()!;string id="source-trigger:"+key.Id;
            var actor=new TracksideObject{Id=id,Kind="trigger",Class="Trigger",AssetKuid="-1:6132",AssetUsername=row.GetProperty("assetName").GetString()!,Coordinate=coordinate,Facing=coordinate.Flipped?1:-1,SourceDistance=coordinate.Distance,WorldPosition=position,Yaw=yaw,NativeSlots=Array.Empty<string>(),EntryPoints=new Dictionary<string,string>()};
            result.Add(new(actor,name,key.Id,inner,outer));
        }
        return result;
    }
    public static bool TryName(NativeMapNameSource names,string key,out NativeMapNameRecord record)
    {
        const string prefix="route:source-trigger:";
        if(key.StartsWith(prefix,StringComparison.Ordinal)&&uint.TryParse(key[prefix.Length..],out uint id)&&(SourceRows.Any(r=>r.Id==id)||RosworthMissingTriggers922.Owns(names,id))&&names.Records.TryGetValue(id,out record)&&record.Family==NativeMapNameFamily.Trackside&&(record.NameFlags&0x4000)!=0)return true;
        record=default;return false;
    }
}
