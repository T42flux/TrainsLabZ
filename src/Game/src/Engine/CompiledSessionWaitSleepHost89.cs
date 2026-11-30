namespace TrainzLab.Engine;

public sealed record CompiledWaitSleepRequest89(string SessionId,int RuleIndex,string LibrarySha256,
    long Sequence,float Duration,double CreatedClock,double DueClock);

public interface ICompiledSessionWaitSleepHost89
{
    bool HasNativeWaitSleep89 {get;}
    void BeginNativeWaitSleep89(CompiledWaitSleepRequest89 request);
}

public sealed partial class CompiledSessionHostServices83 : ICompiledSessionWaitSleepHost89
{
    public Action<CompiledWaitSleepRequest89>? NativeWaitSleepBegin89 {get;set;}
    public bool HasNativeWaitSleep89=>NativeWaitSleepBegin89 is not null;
    public void BeginNativeWaitSleep89(CompiledWaitSleepRequest89 request)=>
        (NativeWaitSleepBegin89??throw new InvalidOperationException("Original Wait has no native Sleep owner."))(request);
}
