namespace TrainzLab.Engine;

/// <summary>Read-only script-owner reference gates 0x1a8e40/0x1a8e80.
/// Logical references represent interned peer-string identity comparisons.
/// Owner.References is the source string's+8 nonempty test (a length, not a
/// refcount); Owner.Type is its first byte+18 ('$'=24). Wrapper.References
/// and Retired are the actual client+4/+c state. Allocation/replication and
/// compiled child services are separate owners.</summary>
public sealed class NativeScriptOwnerReference
{
    public sealed class Owner { public uint References;public byte Type; }
    public sealed class Wrapper
    { public uint References;public byte Retired;public Owner? CurrentOwner; }
    public Wrapper? Wrapped { get; set; }
    public Owner? ObservedOwner { get; set; }
    public bool IsLive()=>Wrapped is { } w&&ObservedOwner is { } o&&o.References!=0&&ReferenceEquals(w.CurrentOwner,o);
    public byte ExpiredAdmission()
    {
        if(Wrapped is not { } w||w.References==0)return 1;
        if(ObservedOwner is {References: not 0} o&&o.Type!=0x24)return 0;
        return w.Retired;
    }
}

/// <summary>Driver mode selection in 0x580124..0x58015c and manual DCC
/// brake stores at 0x580d00. The returned mode is a request to the separately
/// recovered physics-mode owner. No AI command queue is synthesized here.</summary>
public static class NativeManagerDriverPolicy
{
    public static uint? DesiredMode(NativeScriptOwnerReference owner,
        byte driverMode,uint controlType,byte hold,byte forceEnabled)
    {
        if(!owner.IsLive()&&owner.ExpiredAdmission()==0)return null;
        if(driverMode==0||controlType is 2 or 4||hold!=0||forceEnabled!=0)return 1;
        return 2;
    }
    public sealed class ManualBrakes(NativeManagerState? sharedState=null)
    {
        private readonly NativeManagerState state=sharedState??new();
        public float AuxiliaryInput { get=>state.AuxiliaryInput; set=>state.AuxiliaryInput=value; } // +0xb0
        public float TrainHandle { get=>state.TrainHandle; set=>state.TrainHandle=value; } // +0xa4
        public uint TrainMode { get=>state.TrainMode; set=>state.TrainMode=value; } // +0xc0
        public uint AuxiliaryMode { get=>state.AuxiliaryMode; set=>state.AuxiliaryMode=value; } // +0xbc
        public uint DynamicMode { get=>state.DynamicMode; set=>state.DynamicMode=value; } // +0xac
        public bool Update(NativeScriptOwnerReference owner,uint controlType,
            byte forceEnabled,float demand)
        {
            if(!owner.IsLive()||controlType is not (1 or 3)||(controlType==3&&forceEnabled==1))return false;
            AuxiliaryInput=0;AuxiliaryMode=2;
            if(demand>.1f){TrainHandle=0;TrainMode=0;DynamicMode=0;}
            else {TrainHandle=2;TrainMode=2;DynamicMode=2;}
            return true;
        }
    }
}
