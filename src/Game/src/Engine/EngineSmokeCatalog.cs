using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original config values and mesh attachments. Particle integration,
/// rate interpolation and the legacy-rate adapter are desktop policy, separate
/// from a claim of original particle scheduling or raster equivalence.</summary>
public sealed class EngineSmokeCatalog
{
    public sealed record Emitter(string Id,string Kind,string Mode,Vector3 Offset,Vector3 Direction,
        Vector4 Color,Vector3 Acceleration,float[] Starts,float[] Rate,float[] Velocity,float[] Life,
        float[] MinSize,float[] MaxSize,float Period,float Spread,float AnimationDistance,
        int ScriptIndex=-1,bool InitiallyEnabled=true,float MaxRate=20f,float MinRate=0f,
        float InheritVelocity=0f,Vector4? EndColor=null,Vector3? ConeSize=null,float WindGain=0f)
    {
        internal EngineFileSmoke98? FileSmoke98 { get; init; }
        internal Matrix3 FileAttachment98 { get; init; }
    }
    internal EngineFileSmoke98? FileSmoke98 { get; }
    private readonly Dictionary<string,IReadOnlyList<Emitter>> _vehicles=new(StringComparer.Ordinal);
    public string TexturePath {get;}
    public string? SteamTexturePath {get;}
    public IReadOnlyDictionary<string,IReadOnlyList<Emitter>> Vehicles=>_vehicles;
    public EngineSmokeCatalog(string assetsDir)
    {
        string folder=Path.Combine(assetsDir,"effects");
        // Active development uses assets/local for newly imported local data;
        // published payloads may place it directly beneath their asset root.
        // Resolve only these explicit layouts, never create a compatibility
        // junction or silently borrow data from an unrelated repository.
        if(!File.Exists(Path.Combine(folder,"engine-smoke.json")))
            folder=Path.Combine(assetsDir,"local","effects");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder,"engine-smoke.json")));
        var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-source-engine-smoke/1")throw new InvalidDataException("Unknown source smoke catalog.");
        TexturePath=Path.Combine(folder,root.GetProperty("texture").GetProperty("path").GetString()!);
        if(!File.Exists(TexturePath))throw new InvalidDataException("Original smoke texture is absent.");
        string steam = Path.Combine(folder, "original-steam.png");
        SteamTexturePath = File.Exists(steam) ? steam : null;
        FileSmoke98 = EngineFileSmoke98.Read(folder);
        if (FileSmoke98 is not null && SteamTexturePath is null)
            throw new InvalidDataException("File-backed steam sprite is absent.");
        bool fileAdmitted = false;
        static float[] Values(JsonElement p,string key,float fallback)
        {
            if(!p.TryGetProperty(key,out var v))return new[]{fallback};
            float[] values=v.ValueKind==JsonValueKind.Array?v.EnumerateArray().Select(x=>x.GetSingle()).ToArray():
                new[]{v.ValueKind==JsonValueKind.String?float.Parse(v.GetString()!,System.Globalization.CultureInfo.InvariantCulture):v.GetSingle()};
            if(values.Length==0||values.Any(f=>!float.IsFinite(f)))throw new InvalidDataException("Invalid smoke parameter "+key);
            return values;
        }
        static Vector3 ToRender(float x,float y,float z)=>new(x,z,-y);
        foreach(var row in root.GetProperty("vehicles").EnumerateArray())
        {
            string vehicle = row.GetProperty("kuid").GetString()!;
            var emitters=new List<Emitter>();
            float animationDistance=row.TryGetProperty("animationDistance",out var ad)&&ad.ValueKind==JsonValueKind.Number?ad.GetSingle():0;
            foreach(var e in row.GetProperty("emitters").EnumerateArray())
            {
                string kind=e.GetProperty("kind").GetString()!;var p=e.GetProperty("parameters");
                var attachment=e.GetProperty("attachment");var xyz=attachment.GetProperty("positionTrainz");
                var orient=attachment.GetProperty("orientationTrainz");
                var direction=ToRender(orient[3].GetSingle(),orient[4].GetSingle(),orient[5].GetSingle());
                if(direction.LengthSquared<.000001f)throw new InvalidDataException("Source smoke attachment has no direction.");
                direction.Normalize();
                Vector3 offset=ToRender(xyz[0].GetSingle(),xyz[1].GetSingle(),xyz[2].GetSingle());
                if(kind=="legacy-adapter")
                {
                    // fix6: values of the ORIGINAL engine's TrainCar exhaust emitter (libtrainz_ang1gs FUN_005da12c,
                    // decoded 6 Nov 2026; artifacts/fix6-render-20261106/native). Two keyframes keyed by train speed,
                    // 0 and smoke_fastspeed: colour (shade,shade,shade) at alpha shade fading to 0; size 0.25 m growing
                    // to lifetime*0.6+0.25 m; velocity smoke_height+1 at rest and 1.5 m/s at speed; emission interval
                    // 0.2 s at rest and 0.1 s at speed (5 and 10 per second); randomness smoke_random*0.3; no
                    // acceleration. Original defaults: shade .4, random 2, slowlife 2, fastlife .5, height 0, fastspeed 15.
                    float shade=Values(p,"smoke_shade",.4f)[0],slow=Values(p,"smoke_slowlife",2)[0],fast=Values(p,"smoke_fastlife",.5f)[0];
                    float speed=Values(p,"smoke_fastspeed",15)[0],random=Values(p,"smoke_random",2)[0];
                    float height=Values(p,"smoke_height",0)[0];
                    // The exhaust attachments of these diesels are un-rotated position markers (identity orientation,
                    // so their Y axis lies along the locomotive); the original traincar smoke rises vertically at
                    // smoke_height+1 m/s, so its direction is the vehicle's up axis, not the attachment's Y axis.
                    // Authored (Big Boy, unloaders) attachments are rotated so Y points where the steam goes; unchanged.
                    emitters.Add(new(e.GetProperty("id").GetString()!,kind,"speed",offset,Vector3.UnitY,
                        new(shade,shade,shade,Math.Clamp(shade,0,1)),Vector3.Zero,new[]{0f,MathF.Max(.001f,speed)},
                        new[]{5f,10f},new[]{height+1f,1.5f},new[]{slow,fast},new[]{.25f},new[]{slow*.6f+.25f,fast*.6f+.25f},0,random*.3f,animationDistance,WindGain:.1f));
                }
                else
                {
                    float[] c=Values(p,"color",255);Vector4 color=c.Length>=4?new(c[0]/255,c[1]/255,c[2]/255,c[3]/255):Vector4.One;
                    Vector4? endColor = null;
                    if (p.TryGetProperty("endcolor", out _))
                    {
                        float[] end = Values(p, "endcolor", 0);
                        if (end.Length != 4) throw new InvalidDataException("Invalid smoke endcolor.");
                        endColor = new Vector4(end[0], end[1], end[2], end[3]) / 255f;
                    }
                    Vector3 coneSize = new(.2f, .2f, 1f);
                    if (p.TryGetProperty("conesize", out _))
                    {
                        float[] cone = Values(p, "conesize", 0);
                        if (cone.Length != 3) throw new InvalidDataException("Invalid smoke conesize.");
                        coneSize = new(cone[0], cone[1], cone[2]);
                    }
                    // The original stores only vertical acceleration and a scalar response to wind.
                    float[] a = Values(p, "accel", 0);
                    float lift = a.Length >= 3 ? a[2] : a[0];
                    float windGain = a.Length switch
                    {
                        2 => MathF.Abs(a[1]),
                        3 => MathF.Sqrt(a[0] * a[0] + a[1] * a[1]),
                        _ => 0f,
                    };
                    Vector3 acceleration = Vector3.UnitY * lift;
                    string mode=p.TryGetProperty("mode",out var m)?m.GetString()??"time":"time";
                    var definition = new Emitter(e.GetProperty("id").GetString()!,kind,mode,offset,direction,color,acceleration,
                        Values(p,"start",0),Values(p,"rate",1),Values(p,"velocity",1),Values(p,"lifetime",1),
                        Values(p,"minsize",.1f),Values(p,"maxsize",1),Values(p,"period",-1)[0],.15f,animationDistance,
                        e.GetProperty("id").GetString() is{}id&&id.StartsWith("smoke",StringComparison.Ordinal)&&int.TryParse(id[5..],out int index)?index:-1,
                        Values(p,"enabled",1)[0]!=0, Values(p,"maxrate",20)[0], Values(p,"minrate",0)[0],
                        Values(p,"inherit-velocity",0)[0], endColor, coneSize, windGain);
                    if (FileSmoke98 is { } file && vehicle == file.Kuid && definition.Id == file.Emitter)
                    {
                        if (fileAdmitted || mode != "custom" || attachment.GetProperty("name").GetString() != file.Attachment ||
                            p.GetProperty("file").GetString() != file.File || definition.InheritVelocity != file.InheritVelocity ||
                            row.GetProperty("source").GetProperty("configSha256").GetString() != file.ConfigSha256)
                            throw new InvalidDataException("File-backed steam identity differs from its source emitter.");
                        var x = ToRender(orient[0].GetSingle(), orient[1].GetSingle(), orient[2].GetSingle());
                        var y = ToRender(orient[3].GetSingle(), orient[4].GetSingle(), orient[5].GetSingle());
                        var z = ToRender(orient[6].GetSingle(), orient[7].GetSingle(), orient[8].GetSingle());
                        definition = definition with { FileSmoke98 = file, FileAttachment98 = new Matrix3(x, y, z) };
                        fileAdmitted = true;
                    }
                    emitters.Add(definition);
                }
            }
            _vehicles.Add(vehicle,emitters);
        }
        if (FileSmoke98 is not null && !fileAdmitted)
            throw new InvalidDataException("File-backed steam has no installed source emitter.");
    }
    public static float Sample(float[] starts,float[] values,float x)
    {
        if(values.Length==1||starts.Length==1)return values[0];
        int n=Math.Min(starts.Length,values.Length);if(x<=starts[0])return values[0];
        for(int i=1;i<n;i++)if(x<=starts[i])
            return values[i-1]+(values[i]-values[i-1])*Math.Clamp((x-starts[i-1])/MathF.Max(.000001f,starts[i]-starts[i-1]),0,1);
        return values[n-1];
    }
}
