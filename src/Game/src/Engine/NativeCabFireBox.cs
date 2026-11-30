using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original277ea8/278e80/27891c FireBox material and atlas clocks.
/// Resource admission is supplied by the actual desktop cab, not a saved ready
/// bit. This does not emulate original970248 resource task ownership.</summary>
public sealed class NativeCabFireBox
{
    public sealed record Snapshot(float ColorPhase,int FlameFrame,float FlamePhase,int CoalFrame,
        bool BrightFirst,bool HasFrame,float[] Color,float[] Glow,float[]? CoalUv=null);
    public bool ResourcesAdmitted {get;private set;}
    public float ColorPhase {get;private set;}
    public int FlameFrame {get;private set;}
    public float FlamePhase {get;private set;}
    public int CoalFrame {get;private set;}
    public bool BrightFirst {get;private set;}
    public bool HasFrame {get;private set;}
    public Vector4 Color {get;private set;}=Vector4.One;
    public Vector4 Glow {get;private set;}=new(1,1,1,.15f);
    public long Updates {get;private set;}
    private float[]? coalUv;
    public IReadOnlyList<float>? CoalUv=>coalUv;
    public long CoalUvRevision {get;private set;}
    public void BindCoalUv(IReadOnlyList<float> originalUv)
    {
        if(originalUv.Count==0||originalUv.Count%2!=0||!originalUv.All(float.IsFinite))
            throw new InvalidDataException("Original coal UV channel is invalid.");
        if(coalUv is null)
        {
            coalUv=originalUv.ToArray();
            // Legacy development snapshots had only the atlas frame. Derive
            // that state from the authored channel; current saves retain the
            // exact incremental float words instead.
            if(CoalFrame!=0)for(int i=0;i<coalUv.Length;i+=2)coalUv[i]+=CoalFrame*.125f;
        }
        else if(coalUv.Length!=originalUv.Count)throw new InvalidDataException("Saved coal UV channel differs from the original mesh.");
    }
    public void AdmitResources()=>ResourcesAdmitted=true;
    public void ReleaseResources()=>ResourcesAdmitted=false;
    public void Advance(float dt,float life,float piston)
    {
        if(!ResourcesAdmitted)return;
        if(!float.IsFinite(dt)||dt<0||!float.IsFinite(life)||!float.IsFinite(piston))
            throw new InvalidDataException("Non-finite original FireBox frame input.");
        float phaseStep=dt*2.25f;ColorPhase+=phaseStep;
        if(ColorPhase>=1){BrightFirst=!BrightFirst;ColorPhase=0;}
        float dim=BitConverter.Int32BitsToSingle(0x3f666666);
        float a=BrightFirst?1:dim,b=BrightFirst?dim:1;
        float before=1-ColorPhase;
        float rgb=ColorPhase*b;rgb+=before*a;rgb*=life;
        float alpha=ColorPhase*1;alpha+=before*1;alpha*=life;
        // Actual captured libm target0x2f313a8 is cosf (not sinf).
        float modulation=NativeBodyTrig.Cos(piston)*.5f;modulation*=.3f;
        rgb+=modulation*rgb;alpha+=modulation*alpha;
        Color=new(rgb,rgb,rgb,alpha);Glow=new(rgb,rgb,rgb,modulation);
        float coal=life*8;int nextCoal=coal>=7?7:coal>0?(int)coal:0;
        if(coalUv is not null&&nextCoal!=CoalFrame)
        {
            float delta=(nextCoal-CoalFrame)*.125f;
            for(int i=0;i<coalUv.Length;i+=2)coalUv[i]+=delta;
            CoalUvRevision++;
        }
        CoalFrame=nextCoal;
        float flameStep=dt*10;FlamePhase+=flameStep;
        if(FlamePhase>1){FlameFrame=(FlameFrame+(int)FlamePhase)&7;FlamePhase=0;}
        HasFrame=true;Updates++;
    }
    /// <summary>278030 writes whole original four-vertex flame quad groups.
    /// Coal2787dc preserves its authored channel and adds the frame delta;
    /// the glow initializer leaves its authored UVs unchanged.</summary>
    public static void WriteQuadUv(float[] vertices,int frame)
    {
        const int stride=8;
        if(frame<0||frame>7||vertices.Length==0||vertices.Length%(stride*4)!=0)
            throw new InvalidDataException("FireBox source primitive is not an atlas quad mesh.");
        float column=frame*.125f;
        for(int first=0;first<vertices.Length;first+=stride*4)
        {
            float right=column+.125f;
            vertices[first+6]=right;vertices[first+7]=0;
            vertices[first+stride+6]=column;vertices[first+stride+7]=0;
            vertices[first+stride*2+6]=right;vertices[first+stride*2+7]=1;
            vertices[first+stride*3+6]=column;vertices[first+stride*3+7]=1;
            column=right;if(right+.125f>1)column=0;
        }
    }
    public Snapshot Capture()=>new(ColorPhase,FlameFrame,FlamePhase,CoalFrame,BrightFirst,HasFrame,
        [Color.X,Color.Y,Color.Z,Color.W],[Glow.X,Glow.Y,Glow.Z,Glow.W],coalUv?.ToArray());
    public static void Validate(Snapshot saved)
    {
        if(!float.IsFinite(saved.ColorPhase)||saved.ColorPhase<0||saved.ColorPhase>=1||
            !float.IsFinite(saved.FlamePhase)||saved.FlamePhase<0||saved.FlamePhase>1||
            saved.FlameFrame<0||saved.FlameFrame>7||saved.CoalFrame<0||saved.CoalFrame>7||
            saved.Color is not {Length:4}||saved.Glow is not {Length:4}||
            !saved.Color.Concat(saved.Glow).All(float.IsFinite)||
            saved.CoalUv is {} uv&&(uv.Length==0||uv.Length%2!=0||uv.Length>1000000||!uv.All(float.IsFinite)))
            throw new InvalidDataException("Invalid original FireBox frame continuation.");
    }
    public void Restore(Snapshot saved)
    {
        Validate(saved);ColorPhase=saved.ColorPhase;FlameFrame=saved.FlameFrame;
        FlamePhase=saved.FlamePhase;CoalFrame=saved.CoalFrame;BrightFirst=saved.BrightFirst;
        HasFrame=saved.HasFrame;Color=new(saved.Color[0],saved.Color[1],saved.Color[2],saved.Color[3]);
        Glow=new(saved.Glow[0],saved.Glow[1],saved.Glow[2],saved.Glow[3]);
        coalUv=saved.CoalUv?.ToArray();
        CoalUvRevision++;
        // A fresh process must reacquire actual GPU resources.
        ResourcesAdmitted=false;
    }
}
