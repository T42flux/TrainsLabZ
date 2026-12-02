using System.Text.Json;
using System.Security.Cryptography;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private JsonDocument? industrySounds922;
    private object ApplyIndustryEffect922(JsonElement request)
    {
        int offset=request.GetProperty("industry").GetInt32();var source=_sim?.IndustrySource83?.Industries.Single(i=>i.RecordOffset==offset)
            ??throw new InvalidOperationException("Industry effect has no canonical placed source owner.");
        if(_scene is null||_gslHost is null)throw new InvalidOperationException("Industry effect has no current scene/gameplay owner.");
        _scene.IndustryRuntimeProvider922=key=>_gslHost?.IndustryRuntimeFor922(key);
        string op=request.GetProperty("operation").GetString()!,slot=request.GetProperty("slot").GetString()!;
        string payload=request.TryGetProperty("payload",out var p)?p.GetString()??"":"";
        if(op is "frame" or "loop" or "stop")
        {
            // The typed logical animation owner already performed the operation;
            // the real scene consumes that same owner on its next publication.
            return new{bound=true,offset,slot};
        }
        if(op=="pfx")
        {
            _scene.SetIndustryPfx922(source,payload);return new{applied=true,offset};
        }
        if(op!="sound"&&op!="sound-initialize")throw new InvalidDataException("Unknown original industry effect operation.");
        if (source.NorthbayWaterFilling98)
            return new{played=op=="sound"?ApplyNorthbayTankSound98(source,payload):0,sourceKuid=source.Kuid};
        if(industrySounds922 is null)
        {
            byte[] raw=File.ReadAllBytes(Path.Combine(_scene.Assets.AssetsDir,"catalog/industry-sounds922.json"));
            if(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant()!="56261c51982573b1351557a1509c270648d6fcc9907b966938e9e94c751b5bf7")throw new InvalidDataException("Original industry sound source changed.");
            industrySounds922=JsonDocument.Parse(raw);
        }
        var soundCatalogue=industrySounds922.RootElement.GetProperty("assets");
        // The original USA unloader has no soundscript or animation sound events.
        if (op == "sound-initialize" && IndustryRuntime922.IsUsaCoalUnloader98(source) &&
            !soundCatalogue.TryGetProperty(source.Kuid,out _)) return new{played=0,sourceKuid=source.Kuid};
        var bindings=soundCatalogue.GetProperty(source.HighlandPresentationKuid98??source.Kuid).GetProperty("bindings");
        bool stop=payload.StartsWith('/');string trigger=stop?payload[1..]:payload;int played=0;
        foreach(var binding in bindings.EnumerateArray())
        {
            string? authored=binding.GetProperty("trigger").GetString();if(op=="sound-initialize"?authored is not null:authored!=trigger)continue;
            string key="industry922:"+offset+":"+binding.GetProperty("name").GetString();
            if(stop){_audio?.Stop(key);continue;}
            var position=source.Position;Vector3 world=new(position.X,position.Z,-position.Y);
            string attachment=binding.GetProperty("attachment").GetString()??"";
            if(attachment.Length>0)
            {
                var frame=source.Attachments.Values.Single(a=>a.Name.rsplit922()==attachment);double c=Math.Cos(source.Rotation),s=Math.Sin(source.Rotation);
                world+=new Vector3((float)(frame.Position[0]*c-frame.Position[1]*s),frame.Position[2],-(float)(frame.Position[0]*s+frame.Position[1]*c));
            }
            var distance=binding.GetProperty("distance");float reference=distance[0].GetSingle(),maximum=distance.GetArrayLength()>1?distance[1].GetSingle():900;
            string sound=binding.GetProperty("sounds")[0].GetString()!;bool loop=binding.GetProperty("loop").GetBoolean();
            if(_audio?.Play(sound,world,1,loop,key,referenceDistance:reference,maxDistance:maximum)==true)played++;
        }
        return new{played,sourceKuid=source.Kuid};
    }
}

internal static class IndustryAttachmentNames922
{
    internal static string rsplit922(this string value)=>value[(value.LastIndexOf('/')+1)..];
}
