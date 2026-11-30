namespace TrainzLab.Engine;

internal sealed record NativeWaitSleepState89(string SessionId,int RuleIndex,string LibrarySha256,uint Actor,long Sequence,
    int ResumePc,float Duration,uint StartNativeFrame,double StartNativeClock,double DueNativeClock,double CreatedClock,double DueClock);

public sealed partial class GslHost
{
    private Dictionary<string,NativeWaitSleepState89> directWaitSleeps89=new(StringComparer.Ordinal);
    private const string NativeWaitLibrary89="a5f797e3cc2a643631f7223f62e7eeeb624ac3c520ccb41b90f778ad2b6fee9c";
    private void BeginNativeWaitSleep89(CompiledWaitSleepRequest89 request)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Original Wait Sleep has no actual native world.");
        if(world.NativeWorld is null||world.FrameCountOwner is null)throw new InvalidOperationException("Original Wait Sleep has no admitted native timeline.");
        if(compiledSessions83?.Catalog.SessionMap.TryGetValue(request.SessionId,out var session)!=true||session.Rule(request.RuleIndex)is not{}rule||
            rule.ScriptClass!="Wait"||rule.LibrarySha256!=NativeWaitLibrary89||request.LibrarySha256!=NativeWaitLibrary89||request.Sequence<=0||
            !float.IsFinite(request.Duration)||request.Duration<=0||!double.IsFinite(request.CreatedClock)||request.CreatedClock<0||
            request.DueClock!=request.CreatedClock+(double)request.Duration)
            throw new InvalidDataException("Original Wait native Sleep has a foreign source/frame/duration.");
        string key=ConditionKey83(request.SessionId,request.RuleIndex);
        if(directWaitSleeps89.ContainsKey(key))throw new InvalidOperationException("Original Wait cannot own concurrent sleeping threads.");
        double nativeClock=world.FrameTime.Seconds;
        if(!double.IsFinite(nativeClock)||nativeClock<0||!double.IsFinite(nativeClock+request.Duration))throw new InvalidDataException("Original Wait has an invalid native clock.");
        uint actor=AdmitDirectRuleActor83(request.SessionId,request.RuleIndex,"Wait");
        directWaitSleeps89.Add(key,new(request.SessionId,request.RuleIndex,request.LibrarySha256,actor,request.Sequence,112,
            request.Duration,world.FrameCountOwner.Value,nativeClock,nativeClock+request.Duration,request.CreatedClock,request.DueClock));
    }
    private void TickNativeWaitSleeps89()
    {
        if(directWaitSleeps89.Count==0||compiledSessions83 is not{}runtime)return;
        var world=NativeServiceWorld??throw new InvalidOperationException("Original Wait sleeping owner lost its native world.");
        if(world.FrameCountOwner is null||world.NativeWorld is null)throw new InvalidOperationException("Original Wait lost its native timeline.");
        uint frame=world.FrameCountOwner.Value;double clock=world.FrameTime.Seconds;
        foreach(var pair in directWaitSleeps89.ToArray())
        {
            var saved=pair.Value;if(!runtime.NativeWaitSessionActive89(saved.SessionId))continue;
            try
            {
                if(!double.IsFinite(clock)||clock<saved.StartNativeClock)throw new InvalidDataException("Original Wait native clock moved backwards.");
                // Positive Sleep yields at least one actual native frame, even
                // if a tiny positive float rounds its double deadline to now.
                // Class Pause/Reset do not cancel this source method lifetime.
                if(frame==saved.StartNativeFrame||clock<saved.DueNativeClock)continue;
                string actorKey="session:"+saved.SessionId+":rule:"+saved.RuleIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if(!directRuleActors83.TryGetValue(actorKey,out var actor)||actor.Identity!=saved.Actor||actor.ClassName!="Wait"||actor.LibrarySha256!=saved.LibrarySha256)
                    throw new InvalidDataException("Original Wait native Sleep lost its live canonical rule actor.");
                runtime.ValidateNativeWaitWake89(saved.SessionId,saved.RuleIndex,saved.Sequence);
                // Sleep has returned before UpdateChildren executes. Retire the
                // sleeping owner first so a callback fault cannot resurrect it.
                directWaitSleeps89.Remove(pair.Key);
                runtime.ResumeNativeWaitSleep89(saved.SessionId,saved.RuleIndex,saved.Sequence);
            }
            catch(Exception error)when(error is not OutOfMemoryException and not StackOverflowException)
            {runtime.FaultNativeWaitSleep89(saved.SessionId,saved.RuleIndex,error);}
        }
    }
    private Dictionary<string,NativeWaitSleepState89>? PrepareNativeWaitSleeps89(Dictionary<string,NativeWaitSleepState89>? saved,TrainSim world)
    {
        if(saved is null)return null;
        if(saved.Count>4096)throw new InvalidDataException("Original Wait sleeping inventory exceeds its source bounds.");
        uint ceiling=world.IdentityPool?.Ceiling??throw new InvalidDataException("Original Wait candidate has no native identity pool.");
        var candidateOwners=RequestRestoreNativeOwners24(world);
        if(candidateOwners is null&&world.FrameCountOwner is null)throw new InvalidDataException("Original Wait candidate has no native timeline.");
        double clock=candidateOwners?.NativeClock??world.FrameTime.Seconds;
        foreach(var pair in saved)
        {
            var v=pair.Value;
            if(v is null||pair.Key!=ConditionKey83(v.SessionId,v.RuleIndex)||v.LibrarySha256!=NativeWaitLibrary89||v.ResumePc!=112||v.Actor is 0 or uint.MaxValue||v.Actor>=ceiling||
                v.Sequence<=0||!float.IsFinite(v.Duration)||v.Duration<=0||!double.IsFinite(v.StartNativeClock)||v.StartNativeClock<0||v.StartNativeClock>clock||
                !double.IsFinite(v.DueNativeClock)||v.DueNativeClock!=v.StartNativeClock+(double)v.Duration||
                !double.IsFinite(v.CreatedClock)||v.CreatedClock<0||!double.IsFinite(v.DueClock)||v.DueClock!=v.CreatedClock+(double)v.Duration||
                compiledSessions83?.Catalog.SessionMap.TryGetValue(v.SessionId,out var session)!=true||session.Rule(v.RuleIndex)is not{}rule||rule.ScriptClass!="Wait"||rule.LibrarySha256!=v.LibrarySha256)
                throw new InvalidDataException("Original Wait candidate lost its exact source/native Sleep ownership.");
        }
        return new(saved,StringComparer.Ordinal);
    }
    private void ValidateWaitSleepCheckpoint89(string checkpoint)=>WaitSleepCheckpointLinks89.Validate(
        compiledSessions83?.Catalog??throw new InvalidOperationException("No original Wait source catalogue."),InProcessCheckpoint83.ReadVerifiedDocument(checkpoint));
}
