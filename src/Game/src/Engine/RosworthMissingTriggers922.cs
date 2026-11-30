using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class RosworthMissingTriggers922
{
    private static readonly uint[] Records=[84,124,344,438,474,478,483,487,1096,1112,1113,1114,1133,1141,1142,1145,1146,1147,1152,1154,1158,1159,1164,1170,1172,1196,1199,1204,1206,6869,6870];
    internal static bool Owns(NativeMapNameSource names,uint id)=>names.SourceHashes.GetValueOrDefault("source_attachments.json")=="9e9bb032aab15a5aa897affbed5e1e856f6b5ea9c5829f7c8ea0c3217a68675e"&&Records.Contains(id);
    internal static IReadOnlyList<NativeMissingMapTriggers118.Binding> Load(string directory,AuthoredRouteData route)
    {
        var names=NativeMapNameSource.Load(directory);
        if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(directory,"authored_route.trk")))).Equals("5ac3cca4d5917f1b8482c45967d76bbae09d436f187c708a82b88356adf4941e",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Rosworth Trigger topology differs.");
        using var attachments=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_attachments.json")));
        using var scene=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_scenery.json")));
        using var exported=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"trackside_scripts.json")));
        var source=scene.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var result=new List<NativeMissingMapTriggers118.Binding>();
        foreach(var row in attachments.RootElement.GetProperty("instances").EnumerateArray().Where(r=>r.GetProperty("kuid").GetString()=="-1:6132"))
        {
            int offset=row.GetProperty("recordOffset").GetInt32();var record=source[offset];uint id=record.GetProperty("recordId").GetUInt32();
            if(!Owns(names,id)||record.GetProperty("kuid").GetString()!="-1:6132"||row.GetProperty("tag").GetString()!="2Ost"||!row.GetProperty("legacy").GetBoolean())throw new InvalidDataException("Rosworth missing Trigger is not its source primary.");
            uint handle=row.GetProperty("resolvedHandle").GetUInt32();float distance=row.GetProperty("resolvedDistance").GetSingle();bool forward=row.GetProperty("resolvedForward").GetBoolean();
            if(!route.Links.ContainsKey(handle)||!float.IsFinite(distance)||distance<0||exported.RootElement.GetProperty("objects").EnumerateArray().Any(r=>r.TryGetProperty("sourceRecordId",out var e)&&e.GetUInt32()==id))throw new InvalidDataException("Rosworth Trigger source coordinate/unique export differs.");
            var words=row.GetProperty("legacyRangeWords");if(words.GetArrayLength()!=2||words[0].GetUInt32()!=0||words[1].GetUInt32()!=1101004800)throw new InvalidDataException("Rosworth Trigger original serialized ranges differ.");
            var actor=new TracksideObject{Id="source-trigger:"+id,Kind="trigger",Class="Trigger",AssetKuid="-1:6132",AssetUsername=row.GetProperty("assetName").GetString()!,Coordinate=new(checked((int)handle),distance,forward),Facing=forward?1:-1,SourceDistance=distance,WorldPosition=row.GetProperty("resolvedPosition").EnumerateArray().Select(v=>v.GetSingle()).ToArray(),Yaw=row.GetProperty("yaw").GetSingle(),NativeSlots=[],EntryPoints=new Dictionary<string,string>()};
            result.Add(new(actor,names.Records[id].Name,id,BitConverter.UInt32BitsToSingle(words[0].GetUInt32()),BitConverter.UInt32BitsToSingle(words[1].GetUInt32())));
        }
        if(!result.Select(r=>r.RecordId).Order().SequenceEqual(Records.Order()))throw new InvalidDataException("Rosworth Trigger source primary coverage incomplete.");
        return result.AsReadOnly();
    }
}
