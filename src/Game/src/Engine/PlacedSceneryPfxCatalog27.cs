#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Actual MapObject smokeN definitions plus exact original ATCH frames.
/// Native config bytes, full wire keys and converter/source mesh fingerprints
/// are explicit inputs. No TrainVehicle constructor or name/position matching.</summary>
public sealed class PlacedSceneryPfxCatalog27
{
    public sealed record Emitter(int ScriptIndex,string Attachment,string Mode,Vector3 Offset,Vector3 Direction,Matrix4 LocalFrame,
        Vector4 Color,Vector3 Acceleration,Vector3 Cone,float MinimumRate,float MaximumRate,float[] Start,float[] Period,float[] Rate,
        float[] Velocity,float[] Lifetime,float[] Minimum,float[] Maximum,bool Enabled);
    public sealed record Resource(SurveyorNativeKuid Key,string ConfigSha256,IReadOnlyList<Emitter> Emitters);
    private readonly Dictionary<SurveyorNativeKuid,Resource> _resources=new();
    public IReadOnlyDictionary<SurveyorNativeKuid,Resource> Resources=>_resources;
    public string TexturePath {get;}
    internal IReadOnlyDictionary<SurveyorNativeKuid,Resource>? ImportedResources98 { get; init; }
    internal string? ImportedTexture98 { get; init; }
    internal IReadOnlyDictionary<uint, TrainzLab.Assets.PreparedRouteScenerySmoke98>? PreparedRouteSmoke98 { get; init; }
    private static SurveyorNativeConfig Soup(byte[] raw)
    {
        byte[] envelope=new byte[checked(raw.Length+16)];"ACS$"u8.CopyTo(envelope);NativeBytes.U32(envelope,4,1);NativeBytes.U32(envelope,12,(uint)raw.Length);raw.CopyTo(envelope,16);return new(envelope);
    }
    private static float[] Values(SurveyorNativeConfig config,string name)
    {
        var field=config.Fields.Single(f=>f.Name==name);
        if(field.Kind is not (1 or 2)||field.Value.Length==0||field.Value.Length%4!=0)throw new InvalidDataException("Invalid original PFX numeric array: "+name);
        var values=new float[field.Value.Length/4];for(int i=0;i<values.Length;i++){values[i]=field.Kind==2?NativeBytes.F32(field.Value,i*4):NativeBytes.I32(field.Value,i*4);NativeBytes.Finite(values[i]);}return values;
    }
    private static Vector3 Render(float x,float y,float z)=>new(x,z,-y);
    public PlacedSceneryPfxCatalog27(byte[] authoredCatalog,string expectedCatalogSha256,string verifiedTexturePath,byte[] actualTexture,Func<string,byte[]> originalConfig)
    {
        if(NativeBytes.Hash(authoredCatalog)!=expectedCatalogSha256)throw new InvalidDataException("Placed PFX catalog provenance mismatch.");
        using var doc=JsonDocument.Parse(authoredCatalog);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-placed-scenery-pfx/27"||NativeBytes.Hash(actualTexture)!=root.GetProperty("texture").GetProperty("sha256").GetString())throw new InvalidDataException("Original PFX texture/schema mismatch.");
        TexturePath=verifiedTexturePath;
        foreach(var asset in root.GetProperty("assets").EnumerateArray())
        {
            var key=new SurveyorNativeKuid(asset.GetProperty("content").GetUInt32(),asset.GetProperty("packedUser").GetUInt32());
            string path=asset.GetProperty("config").GetString()!;if(path.StartsWith('/')||path.Contains(':')||path.Split('/').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Unsafe original config path.");
            byte[] raw=originalConfig(path);string hash=asset.GetProperty("configSha256").GetString()!;if(NativeBytes.Hash(raw)!=hash)throw new InvalidDataException("Original placed PFX config hash changed.");
            var config=new SurveyorNativeConfig(raw);var uid=config.Fields.Single(f=>f.Name=="kuid");
            var originalKey=uid.Kind==1&&uid.Value.Length==4?new SurveyorNativeKuid(NativeBytes.U32(uid.Value,0),uint.MaxValue):config.ReadKuid("kuid");
            if(originalKey!=key||config.ReadText("kind")!="scenery")throw new InvalidDataException("Original placed PFX resource identity/class changed.");
            var result=new List<Emitter>();var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in asset.GetProperty("emitters").EnumerateArray())
            {
                string name=row.GetProperty("field").GetString()!;int index=row.GetProperty("scriptIndex").GetInt32();if(name!="smoke"+index||index<0||!seen.Add(name))throw new InvalidDataException("Invalid native numbered emitter identity.");
                var field=config.Fields.Single(f=>f.Name==name);if(field.Kind!=0)throw new InvalidDataException("Original smoke definition is not a soup.");var parameters=Soup(field.Value);
                string attachment=parameters.ReadText("attachment"),mode=parameters.ReadText("mode");if(attachment!=row.GetProperty("attachment").GetString()||mode is not ("timeofday" or "time"))throw new NotSupportedException("Unestablished original placed PFX mode/attachment.");
                float[] Bits(string property)=>row.GetProperty(property).EnumerateArray().Select(v=>BitConverter.UInt32BitsToSingle(v.GetUInt32())).ToArray();
                var position=Bits("positionBits");var orientation=Bits("orientationBits");if(position.Length!=3||orientation.Length!=9||position.Concat(orientation).Any(f=>!float.IsFinite(f)))throw new InvalidDataException("Invalid authored attachment frame.");
                if(row.GetProperty("meshSources").GetArrayLength()==0)throw new InvalidDataException("No original attachment mesh provenance.");
                var direction=Render(orientation[3],orientation[4],orientation[5]);if(direction.LengthSquared<1e-12f)throw new InvalidDataException("Degenerate original emitter direction.");direction.Normalize();
                var offset=Render(position[0],position[1],position[2]);
                var x=Render(orientation[0],orientation[1],orientation[2]);var y=Render(orientation[6],orientation[7],orientation[8]);var z=-Render(orientation[3],orientation[4],orientation[5]);
                var localFrame=new Matrix4(new Vector4(x,0),new Vector4(y,0),new Vector4(z,0),new Vector4(offset,1));
                var color=Values(parameters,"color");var accel=Values(parameters,"accel");var starts=Values(parameters,"start");var periods=Values(parameters,"period");
                if(color.Length!=4||accel.Length!=3||starts.Any(f=>f<0||mode=="timeofday"&&f>=1)||!starts.SequenceEqual(starts.OrderBy(f=>f))||periods.Any(f=>mode=="timeofday"?f<=0||f>1:f<=0&&f!=-1)||periods.Length!=1&&periods.Length!=starts.Length)throw new InvalidDataException("Invalid original placed PFX schedule/vector extent.");
                float[] Positive(string fieldName,bool zero=false){var values=Values(parameters,fieldName);if(values.Any(v=>zero?v<0:v<=0)||values.Length!=1&&values.Length!=starts.Length)throw new InvalidDataException("Invalid original PFX values: "+fieldName);return values;}
                bool enabled=!parameters.Fields.Any(f=>f.Name=="enabled")||Values(parameters,"enabled").Single()!=0;
                // Native27389c defaults: conesize(.2,.2,1), maxrate20/minrate0,
                // enable-steam-physics0; ordinary accel is wind magnitude + Z.
                float Scalar(string key,float fallback)=>parameters.Fields.Any(f=>f.Name==key)?Values(parameters,key).Single():fallback;
                var cone=new Vector3(.2f,.2f,1);if(parameters.Fields.Any(f=>f.Name=="conesize")){var c=Values(parameters,"conesize");cone=c.Length switch{1=>new(c[0],c[0],1),2=>new(c[0],c[1],1),3=>new(c[0],c[1],c[2]),_=>throw new InvalidDataException("Invalid original conesize.")};}
                if(Scalar("enable-steam-physics",0)!=0||parameters.Fields.Any(f=>f.Name is "direction" or "endcolor"))throw new NotSupportedException("Non-default steam physics/direction/endcolor requires its source-lifted branch.");
                result.Add(new(index,attachment,mode,offset,direction,localFrame,new(Math.Clamp(color[0]/255,0,1),Math.Clamp(color[1]/255,0,1),Math.Clamp(color[2]/255,0,1),Math.Clamp(color[3]/255,0,1)),new(accel[0],accel[1],accel[2]),cone,Scalar("minrate",0),Scalar("maxrate",20),starts,periods,Positive("rate",true),Positive("velocity",true),Positive("lifetime"),Positive("minsize"),Positive("maxsize"),enabled));
            }
            foreach(var field in config.Fields)
                if((field.Name.StartsWith("smoke",StringComparison.Ordinal)&&int.TryParse(field.Name[5..],out _))&&!seen.Contains(field.Name)||field.Name=="effects")throw new NotSupportedException("Unowned original effect definition must not be dropped: "+field.Name);
            _resources.Add(key,new(key,hash,result.AsReadOnly()));
        }
    }
    public static int ActiveWindow(Emitter emitter,double nativeDayFraction)
    {
        if (!double.IsFinite(nativeDayFraction)) throw new ArgumentOutOfRangeException(nameof(nativeDayFraction));
        // ANG1 0x275d28 folds the biased clock and then picks the newest
        // start. A period crossing one does not create another segment.
        float phase = Math.Max(0, (float)nativeDayFraction);
        if (emitter.Mode == "timeofday" && phase > 1f) phase %= 1f;
        for (int i = emitter.Start.Length - 1; i >= 0; i--)
        {
            float start = emitter.Start[i];
            if (phase < start) continue;
            float period = At(emitter.Period, i);
            return period < 0 || phase < start + period ? i : -1;
        }
        return -1;
    }
    public static float At(float[] values,int window)=>values[Math.Min(window,values.Length-1)];
}
#endif
