using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal sealed class IndustryParticles922
{
    private sealed class Emitter
    {
        internal required int Index;internal required Vector3 Position,Direction,Acceleration,Cone;
        internal required Vector4 Color;internal required float[] Start,Period,Rate,Velocity,Lifetime,Minimum,Maximum;
        internal required string Mode;internal bool Enabled;internal float Credit,MinRate,MaxRate;
    }
    private sealed class Particle
    {
        internal Vector3 Position,Velocity,Acceleration;internal Vector4 Color;internal float Age,Life,Minimum,Maximum,Angle,Spin;
    }
    private readonly Dictionary<int,Emitter> emitters=[];
    private readonly List<Particle> particles=[];
    private readonly NativeOriginalRandom random;
    internal IndustryParticles922(NativeIndustrySource83.Industry source,NativeOriginalRandom random)
    {
        this.random=random;
        static float[] Values(JsonElement o,string name,float[] fallback)
        {if(!o.TryGetProperty(name,out var v))return fallback;return v.ValueKind==JsonValueKind.Array?v.EnumerateArray().Select(n=>n.GetSingle()).ToArray():[v.GetSingle()];}
        foreach(var property in source.Config.EnumerateObject())
        {
            if(!property.Name.StartsWith("smoke",StringComparison.Ordinal)||!int.TryParse(property.Name[5..],out int index)||property.Value.ValueKind!=JsonValueKind.Object)continue;
            var cfg=property.Value;string name=cfg.GetProperty("attachment").GetString()!;var a=source.Attachments.Values.Single(v=>v.Name.rsplit922()==name);double c=Math.Cos(source.Rotation),s=Math.Sin(source.Rotation);
            Vector3 Rotate(float x,float y,float z)=>new((float)(x*c-y*s),z,-(float)(x*s+y*c));
            var position=source.Position;Vector3 origin=new(position.X,position.Z,-position.Y);origin+=Rotate(a.Position[0],a.Position[1],a.Position[2]);
            var direction=Rotate(a.Orientation[3],a.Orientation[4],a.Orientation[5]);if(direction.LengthSquared==0)throw new InvalidDataException("Source industry emitter has a degenerate attachment.");direction.Normalize();
            var color=Values(cfg,"color",[255,255,255,255]);var accel=Values(cfg,"accel",[0,0,0]);
            // The two original lumber dust emitters encode `accel 0`, i.e.
            // no acceleration. Retain that exact zero, not another emitter's
            // acceleration or an arbitrary scalar-to-vector extrapolation.
            if(accel.Length==1&&accel[0]==0)accel=[0,0,0];
            var cone=Values(cfg,"conesize",[.2f,.2f,1]);if(color.Length!=4||accel.Length!=3||cone.Length is <1 or >3)throw new InvalidDataException("Invalid original industry PFX vectors: "+source.Kuid+"/"+property.Name);
            var emitter=new Emitter{Index=index,Position=origin,Direction=direction,Acceleration=new(accel[0],accel[2],-accel[1]),Cone=new(cone[0],cone.Length>1?cone[1]:cone[0],cone.Length>2?cone[2]:1),Color=new(color[0]/255,color[1]/255,color[2]/255,color[3]/255),Mode=cfg.GetProperty("mode").GetString()!,Start=Values(cfg,"start",[0]),Period=Values(cfg,"period",[-1]),Rate=Values(cfg,"rate",[0]),Velocity=Values(cfg,"velocity",[0]),Lifetime=Values(cfg,"lifetime",[1]),Minimum=Values(cfg,"minsize",[.1f]),Maximum=Values(cfg,"maxsize",[1]),Enabled=Values(cfg,"enabled",[1])[0]!=0,MinRate=Values(cfg,"minrate",[0])[0],MaxRate=Values(cfg,"maxrate",[20])[0]};
            if(emitter.Mode is not("time" or "timeofday"))throw new InvalidDataException("Untranslated source industry emitter mode: "+emitter.Mode);
            if(emitter.Start.Concat(emitter.Period).Concat(emitter.Rate).Concat(emitter.Velocity).Concat(emitter.Lifetime).Concat(emitter.Minimum).Concat(emitter.Maximum).Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Nonfinite original industry PFX parameters.");emitters.Add(index,emitter);
        }
    }
    internal void Command(string payload)
    {
        for(int at=0;at<payload.Length;)
        {
            char sign=payload[at++];if(sign is not('+' or '-'))throw new InvalidDataException("Invalid original PFX enable message.");int start=at;while(at<payload.Length&&char.IsDigit(payload[at]))at++;if(start==at||!int.TryParse(payload[start..at],out int index))throw new InvalidDataException("Invalid original PFX emitter index.");
            // Original numbered-emitter setter is a no-op for an absent slot.
            if(emitters.TryGetValue(index,out var emitter))emitter.Enabled=sign=='+';
        }
    }
    private static float At(float[] values,int window)=>values[Math.Min(window,values.Length-1)];
    internal void Tick(float dt,double clock,double day)
    {
        if(!float.IsFinite(dt)||dt<0||!double.IsFinite(clock)||!double.IsFinite(day))throw new InvalidDataException("Invalid industry PFX clock.");
        foreach(var p in particles){p.Age+=dt;p.Position+=(p.Velocity+p.Acceleration*(.5f*dt))*dt;p.Velocity+=p.Acceleration*dt;p.Angle+=p.Spin*dt;}
        particles.RemoveAll(p=>p.Age>=p.Life);
        foreach(var e in emitters.Values)
        {
            if(!e.Enabled){e.Credit=0;continue;}double phase=e.Mode=="timeofday"?day-Math.Floor(day):clock;int window=-1;
            for(int i=0;i<e.Start.Length;i++){double distance=phase-e.Start[i];if(distance<0&&e.Mode=="timeofday")distance+=1;float period=At(e.Period,i);if(distance>=0&&(period<0||distance<period))window=i;}
            if(window<0)continue;float rate=At(e.Rate,window)*random.Range(.8f,1.2f);rate=Math.Min(rate,e.MaxRate);float total=rate>e.MinRate?e.Credit+dt*rate:0;int count=(int)total;e.Credit=total-count;
            for(int i=0;i<count;i++)
            {
                float speedRandom=random.Range(.9f,1.1f),sizeRandom=random.Range(.9f,1.1f);float life=(2-speedRandom)*At(e.Lifetime,window);if(life<=0)throw new InvalidDataException("Nonpositive industry particle lifetime.");
                Vector3 right=Vector3.Cross(e.Direction,Vector3.UnitY);if(right.LengthSquared<1e-8f)right=Vector3.UnitX;else right.Normalize();Vector3 up=Vector3.Normalize(Vector3.Cross(right,e.Direction));Vector3 direction=e.Direction*e.Cone.Z+right*random.Range(-e.Cone.X,e.Cone.X)+up*random.Range(-e.Cone.Y,e.Cone.Y);direction.Normalize();
                particles.Add(new(){Position=e.Position,Velocity=direction*(speedRandom*At(e.Velocity,window)),Acceleration=e.Acceleration,Life=life,Minimum=sizeRandom*At(e.Minimum,window),Maximum=(2-speedRandom)*At(e.Maximum,window),Color=e.Color,Angle=random.Range(0,MathF.Tau),Spin=random.Range(-1,1)});
            }
        }
    }
    internal IEnumerable<EngineSmokeParticle> Draw()=>particles.Select(p=>new EngineSmokeParticle(p.Position,p.Minimum+(p.Maximum-p.Minimum)*(p.Age/p.Life),p.Color,p.Angle));
}
