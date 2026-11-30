namespace TrainzLab.Engine;

/// <summary>PC input adapter baseline, separate from original manager stores.
/// An unchanged application mirror must not overwrite a native script/cab write.
/// Retaining the baseline also preserves an input queued just before a save.</summary>
public sealed record NativeDesktopControlInputs
{
    public int Version {get;init;}=1;
    public uint DemandWord {get;init;}
    public uint Reverser {get;init;}
    public uint ControlType {get;init;}
    public uint? DccWord {get;init;}
    public bool Valid()=>Version==1&&Reverser<=2&&ControlType is >=1 and <=4&&
        float.IsFinite(BitConverter.UInt32BitsToSingle(DemandWord))&&
        BitConverter.UInt32BitsToSingle(DemandWord)is >=0 and <=1&&
        (DccWord is not {} dcc||float.IsFinite(BitConverter.UInt32BitsToSingle(dcc)));
    public static NativeDesktopControlInputs Sample(Train train)=>new()
    {
        DemandWord=BitConverter.SingleToUInt32Bits(NativeNormalReadback.AppliedDemand(train)),
        Reverser=train.NativeDccReverser,ControlType=(uint)train.NativeAutopilotMode,
        DccWord=train.VmDccThrottle is float value?BitConverter.SingleToUInt32Bits(value):null,
    };
    /// <summary>A later native write wins over an earlier, not-yet-published PC
    /// input on the SAME axis. Other queued PC axes must remain pending. This
    /// ordering belongs to the PC adapter, not to the original manager layout.</summary>
    public static void AcknowledgeDemand(NativeManagerState state,Train train)
    {
        var current=Sample(train);
        state.DesktopInputs=state.DesktopInputs is {} previous?
            previous with{DemandWord=current.DemandWord}:current;
    }
    public static void AcknowledgeReverser(NativeManagerState state,Train train)
    {
        var current=Sample(train);
        state.DesktopInputs=state.DesktopInputs is {} previous?
            previous with{Reverser=current.Reverser}:current;
    }
    /// <summary>Apply changed PC controls only; all other native stores retain
    /// their actual source owner. This is a desktop admission policy.</summary>
    public static bool Publish(NativeManagerState state,Train train,bool initial=false)
    {
        var next=Sample(train);
        if(!next.Valid())throw new InvalidDataException("Invalid desktop native-control input.");
        var previous=state.DesktopInputs;
        bool demand=initial||previous is null||next.DemandWord!=previous.DemandWord;
        bool reverse=initial||previous is null||next.Reverser!=previous.Reverser;
        bool mode=initial||previous is null||next.ControlType!=previous.ControlType;
        bool dcc=initial||previous is null||next.DccWord!=previous.DccWord;
        if(demand)state.Demand=BitConverter.UInt32BitsToSingle(next.DemandWord);
        if(reverse)state.Reverser=next.Reverser;
        if(mode)state.ControlType=next.ControlType;
        if(dcc&&next.DccWord is not null)state.Hold=0;
        if(demand&&state.Demand>0)train.Physics.StartupParkingBrake=false;
        state.DesktopInputs=next;
        return demand||reverse||mode||dcc;
    }
}
