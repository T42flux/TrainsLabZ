namespace TrainzLab.Engine;

/// <summary>Recovered manager 0x58015c..0x580358 mode/control/hold policy.
/// The driver selects DesiredMode separately. Mode/member receivers and the
/// Android powf service retain explicit owners; this is not a complete manager.</summary>
public sealed class NativeManagerControlAdmission(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public uint Mode { get=>state.Mode; set=>state.Mode=value; }
    public uint Dynamic { get=>state.DynamicMode; set=>state.DynamicMode=value; }
    public float Demand { get=>state.Demand; set=>state.Demand=value; }
    public float TrainHandle { get=>state.TrainHandle; set=>state.TrainHandle=value; }
    public uint ControlType { get=>state.ControlType; set=>state.ControlType=value; }
    public byte ForceEnabled { get=>state.ForceEnabled; set=>state.ForceEnabled=value; }
    public float GraceTimer { get=>state.GraceTimer; set=>state.GraceTimer=value; }
    public byte GraceEnabled { get=>state.GraceEnabled; set=>state.GraceEnabled=value; }
    public byte Hold { get=>state.Hold; set=>state.Hold=value; }
    public byte Stop { get=>state.Stop; set=>state.Stop=value; }

    public void UpdateMode(uint desired,Action<uint> receiver)
    {
        if(Mode!=desired)
        {
            if(desired==2)
            {
                Dynamic=0;
                TrainHandle=Demand<.1f?2f:0f;
            }
            else
            {
                if(Dynamic==2)Demand=0;
                Dynamic=0;
            }
        }
        // The main manager calls the owner even when its mode was unchanged.
        receiver(desired);
        Mode=desired;
    }

    public void UpdateControl(float dt,Action<byte> enableMemberFlag,
        Func<float,float,float> power)
    {
        byte requested=ForceEnabled;
        switch(ControlType)
        {
            case 1:case 4:requested=0;break;
            case 2:case 5:requested=1;break;
            case 3:
                // ARM HI after VCMP also admits unordered values.
                if(GraceTimer>0 || float.IsNaN(GraceTimer))GraceTimer-=dt;
                else requested=GraceEnabled;
                break;
        }
        if(requested!=ForceEnabled)
        {
            ForceEnabled=requested;
            if(requested!=0)enableMemberFlag(1);
        }
        if(Hold!=0)
        {
            if(Stop!=0){Hold=0;Demand=0;}
            else Demand*=power(.5f,dt);
        }
    }
}
