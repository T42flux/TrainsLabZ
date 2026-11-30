using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    const string NativeWaitSleepPrefix89="authored-wait-sleep89/1:";
    private static long? NativeWaitSleepingSequence89(CompiledSessionRuleInstance83 rule)
    {
        if(rule.ClassName!="Wait"||rule.TryGetLocal(12)is not{Kind:SnapshotLocal83.KindString} local||local.StringValue is not{}tag||!tag.StartsWith(NativeWaitSleepPrefix89,StringComparison.Ordinal))return null;
        string rest=tag[NativeWaitSleepPrefix89.Length..];
        if(rest.StartsWith("finished:",StringComparison.Ordinal))return null;
        if(!rest.StartsWith("sleep:",StringComparison.Ordinal)||!long.TryParse(rest.AsSpan(6),NumberStyles.None,CultureInfo.InvariantCulture,out long sequence)||sequence<=0)
            throw new InvalidDataException("Original Wait has malformed native Sleep provenance.");
        return sequence;
    }
    private static void MarkNativeWaitSleep89(CompiledSessionRuleInstance83 rule,long sequence,bool sleeping)=>rule.SetLocal(12,new()
    {Kind=SnapshotLocal83.KindString,StringValue=NativeWaitSleepPrefix89+(sleeping?"sleep:":"finished:")+sequence.ToString(CultureInfo.InvariantCulture)});

    private bool TryBeginNativeWaitTime89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,JsonElement properties,double clock)
    {
        // Absent service means an old/component owner retains its existing path;
        // a bound real host that lacks its world must FAULT, not fabricate Sleep.
        if(_host is not ICompiledSessionWaitSleepHost89{HasNativeWaitSleep89:true} native)return false;
        if(KnownDirectWaitPause89(rule)==0)return false;
        if(NativeWaitSleepingSequence89(rule)is not null)return true;
        int time=checked((int)CompiledSessionProperties83.Number(properties,"time"));
        int variation=checked((int)CompiledSessionProperties83.Number(properties,"variation"));
        if(variation<0)throw new InvalidDataException("Negative original Wait variation.");
        // Original WaitTime sets sleeping BEFORE the single shared Math.Rand,
        // including variation0, and does i2f/fadd in binary32 before clamping.
        DirectLocal83(rule,7,1);DirectWaitAwaitsTouch89(rule,false);
        if(!TypedHost83.TryAuthoredRandomRange((float)-variation,(float)variation,out float offset))
            throw new InvalidDataException("Original Wait has no source RNG producer.");
        float duration=offset+(float)time;
        if(!float.IsFinite(duration))throw new InvalidDataException("Original Wait returned a non-finite duration.");
        duration=Math.Max(0f,duration);
        if(duration==0)
        {
            // WaitTime skips Sleep entirely at offsets89-112. Execute its actual
            // UpdateChildren(null) body now; do not invent a one-tick zero Sleep.
            CompleteWaitTimeSource89(session,rule,clock);return true;
        }
        SetDirectTime83(rule,clock,duration,DirectTime83);
        long sequence=rule.Wait!.Sequence;
        if(!CompiledAuthoredClassContracts83.TryGet("Wait",out var contract))throw new InvalidDataException("Original Wait class contract is absent.");
        native.BeginNativeWaitSleep89(new(session.Id,rule.RuleIndex,contract.LibrarySha256,sequence,duration,clock,rule.Wait.DueClockSeconds!.Value));
        MarkNativeWaitSleep89(rule,sequence,true);return true;
    }
    private CompiledSessionRuleInstance83 NativeWaitRule89(string id,int index)
    {
        if(!_sessions.TryGetValue(id,out var s)||!s.Rules.TryGetValue(DirectRuleId83(id,index),out var r)||r.ClassName!="Wait")
            throw new InvalidDataException("Native Wait Sleep lost its current rule receiver.");
        return r;
    }
    internal bool NativeWaitSessionActive89(string id)=>_sessions.TryGetValue(id,out var s)&&s.State==CompiledSessionState83.Active;
    internal void ValidateNativeWaitWake89(string id,int index,long sequence)
    {
        var rule=NativeWaitRule89(id,index);
        if(NativeWaitSleepingSequence89(rule)!=sequence||rule.Pc!=DirectTime83||rule.Wait is not{Kind:CompiledSessionWaitKind83.Time} wait||wait.Sequence!=sequence||DirectLocal83(rule,7)==0)
            throw new InvalidDataException("Original Wait native Sleep and source frame no longer share a lifetime.");
    }
    internal void ResumeNativeWaitSleep89(string id,int index,long sequence)
    {
        ValidateNativeWaitWake89(id,index,sequence);var r=NativeWaitRule89(id,index);
        MarkNativeWaitSleep89(r,sequence,false);r.Wait=null;Wakes++;WaitRetirements++;
        CompleteWaitTimeSource89(_sessions[id],r,_host.ClockSeconds);
    }
    private void CompleteWaitTimeSource89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,double clock)
    {
        // Original source continuation112 clears sleeping, sets finished and
        // directly calls UpdateChildren(null). This is NOT a synthetic Touch.
        DirectLocal83(rule,7,0);rule.ClockSeconds=clock;rule.Wait=null;
        rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;
        bool paused=KnownDirectWaitPause89(rule)==2;DirectWaitAwaitsTouch89(rule,paused);
        if(!paused)DispatchDirectTouch89(session,rule);
    }
    internal void FaultNativeWaitSleep89(string id,int index,Exception error)
    {var r=NativeWaitRule89(id,index);FaultRule(_sessions[id],r,"M5-WAIT-SLEEP-SOURCE",error.ToString());}
}
