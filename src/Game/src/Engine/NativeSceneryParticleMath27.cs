#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Runtime.CompilerServices;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Source-lifted ordinary/no-steam-physics branches: emission275d28,
/// birth2755f0 and update271f10. Operations round to binary32 at the original
/// boundaries; no vehicle demand multiplier, private xorshift or arbitrary fade.</summary>
public static class NativeSceneryParticleMath27
{
    [MethodImpl(MethodImplOptions.NoInlining)] public static float Add(float a,float b)=>a+b;
    [MethodImpl(MethodImplOptions.NoInlining)] public static float Multiply(float a,float b)=>a*b;
    [MethodImpl(MethodImplOptions.NoInlining)] public static float Divide(float a,float b)=>a/b;
    public static int EmissionCount(ref float credit,float seconds,float authoredRate,float minimum,float maximum,uint originalWord)
    {
        float varied=Multiply(authoredRate,NativeOriginalRandom.RangeWord(originalWord,.8f,1.2f));
        if(varied>maximum)varied=maximum;
        float total=varied>minimum?Add(credit,Multiply(seconds,varied)):0;
        if(!float.IsFinite(total)||total>=2147483648f||total<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        int count=(int)total;credit=Add(total,-(float)count);return count;
    }
    public sealed record Birth(Vector3 Velocity,float Lifetime,float StartSize,float EndSize,float Angle,float Spin);
    public static Birth Create(PlacedSceneryPfxCatalog27.Emitter definition,int window,Matrix4 actualFrame,NativeOriginalRandom originalRandom)
    {
        float speedRandom=originalRandom.Range(.9f,1.1f),sizeRandom=originalRandom.Range(.9f,1.1f);
        float life=Multiply(Add(2,-speedRandom),PlacedSceneryPfxCatalog27.At(definition.Lifetime,window));
        if(life<=0)throw new InvalidDataException("Outside the admitted positive-lifetime source branch.");
        float x=originalRandom.Range(-definition.Cone.X,definition.Cone.X),z=originalRandom.Range(-definition.Cone.Y,definition.Cone.Y);
        // Original emitter local axes are Trainz XYZ; render conversion is X,Z,-Y.
        var direction=Vector3.TransformPosition(new Vector3(x,z,-definition.Cone.Z),actualFrame)-Vector3.TransformPosition(Vector3.Zero,actualFrame);
        // Original summation is native Y²+X²+Z²; render axes are X,Z,-Y.
        float lengthSquared=Add(Add(Multiply(direction.Z,direction.Z),Multiply(direction.X,direction.X)),Multiply(direction.Y,direction.Y));
        float inverse=lengthSquared!=0?Divide(1,MathF.Sqrt(lengthSquared)):0;
        float speed=Multiply(speedRandom,PlacedSceneryPfxCatalog27.At(definition.Velocity,window));
        var velocity=new Vector3(Multiply(Multiply(speed,direction.X),inverse),Multiply(Multiply(speed,inverse),direction.Y),Multiply(Multiply(speed,inverse),direction.Z));
        float angle=originalRandom.Range(0,BitConverter.UInt32BitsToSingle(0x40c8f5c3)),spin=originalRandom.Range(-1,1);
        return new(velocity,life,Multiply(sizeRandom,PlacedSceneryPfxCatalog27.At(definition.Minimum,window)),Multiply(Add(2,-speedRandom),PlacedSceneryPfxCatalog27.At(definition.Maximum,window)),angle,spin);
    }
    public static void Integrate(ref Vector3 position,ref Vector3 velocity,Vector3 emitterAcceleration,Vector3 actualWorldWind,float windScale,float elapsed)
    {
        float windDelta=Multiply(elapsed,windScale);
        float Axis(ref float p,ref float v,float a,float wind)
        {
            float drift=Multiply(windDelta,wind),delta=Add(a,drift);
            float half=Multiply(delta,.5f);p=Add(p,Add(drift,Multiply(Add(v,Multiply(half,elapsed)),elapsed)));
            v=Add(v,Multiply(delta,elapsed));return p;
        }
        float px=position.X,py=position.Y,pz=position.Z,vx=velocity.X,vy=velocity.Y,vz=velocity.Z;
        Axis(ref px,ref vx,emitterAcceleration.X,actualWorldWind.X);Axis(ref py,ref vy,emitterAcceleration.Y,actualWorldWind.Y);Axis(ref pz,ref vz,emitterAcceleration.Z,actualWorldWind.Z);
        position=new(px,py,pz);velocity=new(vx,vy,vz);
    }
}
#endif
