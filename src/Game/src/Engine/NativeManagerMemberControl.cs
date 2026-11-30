namespace TrainzLab.Engine;

/// <summary>Manager member-flag publication 0x56a388, raw pulse timer
/// 0x580450..0x580484 and vehicle specification-mask receiver 0x51fc20.
/// Membership iteration and loaded specification setters keep their owners.</summary>
public sealed class NativeManagerMemberControl(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public byte Flag { get=>state.MemberFlag; set=>state.MemberFlag=value; } // +190
    public byte Pulse { get=>state.Pulse; set=>state.Pulse=value; } // +193
    public float PulseRemaining { get=>state.PulseRemaining; set=>state.PulseRemaining=value; } // +194

    public void SetFlag(uint requested,IReadOnlyList<uint> members,Action<uint,byte> receiver)
    {
        // Compare before byte truncation; native input r1 is a full word.
        if(Flag==requested)return;
        Flag=unchecked((byte)requested);
        for(int i=0;i<members.Count;i++)receiver(members[i],Flag);
    }
    public void TickPulse(float dt)
    {
        // Native BLE also clears the pulse for an unordered input timer.
        if(!(PulseRemaining>0)){Pulse=0;return;}
        float remaining=PulseRemaining-dt;
        PulseRemaining=remaining<=0?0:remaining;
    }
    public static void PublishMask(uint mask,Func<Action<uint,uint>?> first,
        Func<Action<uint,uint>?> second)
    {
        first()?.Invoke(0,mask&1);
        // The second owner is reloaded after the first callback.
        second()?.Invoke(0,(mask>>1)&1);
    }
}
