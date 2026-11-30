using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private void ValidateStopStartCheckpoint89(string checkpoint)
    {
        var runtime=compiledSessions83??throw new InvalidOperationException("No actual StopStart checkpoint catalogue.");
        StopStartCheckpointLinks89.Validate(runtime.Catalog,InProcessCheckpoint83.ReadVerifiedDocument(checkpoint));
    }
    private bool OwnsNativeStopStart89(string sessionId,int index)=>directConditions83.TryGetValue(ConditionKey83(sessionId,index),out var state)&&state.ClassName=="WaitTrainStopStart"&&state.StopStart is not null;
    private uint NativeStopStartActor89(DirectCondition83 state)
    {
        var key="session:"+state.SessionId+":rule:"+state.RuleIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(!directRuleActors83.TryGetValue(key,out var actor)||actor.ClassName!=state.ClassName||actor.LibrarySha256!=state.LibrarySha256)
            throw new InvalidDataException("Original StopStart has no admitted canonical rule endpoint.");return actor.Identity;
    }
    private GeneratedStopStartCycle89 BindNativeStopStart89(DirectCondition83 state,JsonElement properties,bool start=false)
    {
        var runtime=compiledSessions83??throw new InvalidOperationException("No actual StopStart runtime.");
        uint actor=NativeStopStartActor89(state);var router=NativePostedRouter??throw new InvalidOperationException("No actual StopStart posted router.");
        var filter=SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(properties,"trainfilter/")??properties,"trainfilter/");
        var owner=new GeneratedStopStartCycle89(properties,new(
            ()=>runtime.StopStartPaused89(state.SessionId,state.RuleIndex),()=>runtime.StopStartComplete89(state.SessionId,state.RuleIndex),()=>runtime.StopStartWasComplete89(state.SessionId,state.RuleIndex),
            value=>runtime.SetStopStartComplete89(state.SessionId,state.RuleIndex,value),()=>runtime.ResetStopStartSelf89(state.SessionId,state.RuleIndex),
            ()=>runtime.ResetStopStartChildren89(state.SessionId,state.RuleIndex),()=>runtime.UnpauseStopStartChildren89(state.SessionId,state.RuleIndex),()=>runtime.UpdateStopStartChildren89(state.SessionId,state.RuleIndex),
            ()=>ConditionManagers83().Select(ConditionManagerIdentity83).ToArray(),id=>ConditionManagers83().Any(m=>ConditionManagerIdentity83(m)==id),
            id=>{bool ok=ConditionManagers83().SingleOrDefault(m=>ConditionManagerIdentity83(m)==id)is{}manager&&filter.MatchesTrain(ConditionMembers83(manager));FixTrace20261103.Once($"sf:{state.RuleIndex}:{id}:{ok}",$"stopstart rule {state.RuleIndex}: train {id} filter match={ok}");return ok;},
            (major,minor,seconds)=>{if(!router.Post(actor,actor,major,minor,NativeMessageDelay83.Milliseconds(seconds)))throw new InvalidOperationException("Original StopStart Timer post refused.");},
            (major,minor)=>router.ClearMessages89(actor,major,minor),text=>Console.Error.WriteLine("original-stopstart: "+text)),start);
        if(state.StopStart is{}saved)
        {
            // A parent Pause retires reversible effects through the C# owner.
            // Its generated conditional latch must not continue claiming those
            // undone/paused effects are running. Re-arm bookkeeping only: the
            // original source still requires a NEW matching physical event.
            var session=runtime.Sessions[state.SessionId];var children=session.Entry.Rule(state.RuleIndex)!.Children;
            bool undone=saved.ChildrenRunning!=0&&!runtime.StopStartComplete89(state.SessionId,state.RuleIndex)&&children.Count>0&&children.All(index=>
                session.Rules.Values.SingleOrDefault(r=>r.RuleIndex==index)is{ClassName:"ModifyScoreRule",State:CompiledSessionRuleState83.Ended} child&&
                child.TryGetLocal(2)is{Kind:SnapshotLocal83.KindFloat,FloatValue:0d});
            if(undone)saved=saved with{ChildrenRunning=0};
            owner.Restore(saved);
        }
        return owner;
    }
    private void BeginNativeStopStart89(DirectCondition83 state,JsonElement properties)
    {
        AdmitDirectRuleActor83(state.SessionId,state.RuleIndex,state.ClassName);compiledSessions83!.BindStopStartSource89(state.SessionId,state.RuleIndex);
        var owner=BindNativeStopStart89(state,properties,start:true);
        directConditions83[ConditionKey83(state.SessionId,state.RuleIndex)]=state with{StopStart=owner.Capture(),SniffedManagers=owner.Sniffed.Order().ToArray(),Pending=false,ReadyAfter=0};
    }
    private void ExecuteNativeStopStart89(string sessionId,int index)
    {
        string key=ConditionKey83(sessionId,index);var state=directConditions83[key];if(state.StopStart is null)throw new InvalidOperationException("No exact original StopStart continuation.");
        var properties=JsonSerializer.SerializeToElement(compiledSessions83!.Catalog.SessionMap[sessionId].Rule(index)!.Properties??new());
        var owner=BindNativeStopStart89(state,properties);owner.ExecuteRule();compiledSessions83.SynchronizeStopStartThread89(sessionId,index,owner.Done);
        directConditions83[key]=state with{StopStart=owner.Capture(),SniffedManagers=owner.Sniffed.Order().ToArray()};
    }
    private void TickNativeStopStart89()
    {
        if(compiledSessions83 is not{}runtime)return;var prefix=runtime.StopStartDeliveredPrefix89.ToArray();
        foreach(string key in directConditions83.Where(p=>p.Value.StopStart is not null).Select(p=>p.Key).ToArray())
        {
            var state=directConditions83[key];
            if(!runtime.StopStartAcceptsDelivery89(state.SessionId,state.RuleIndex)){FixTrace20261103.Once($"sna:{key}",$"stopstart rule {state.RuleIndex} not accepting deliveries");continue;}
            try
            {
                var session=runtime.Sessions[state.SessionId];var properties=JsonSerializer.SerializeToElement(session.Entry.Rule(state.RuleIndex)!.Properties??new());
                var owner=BindNativeStopStart89(state,properties);uint actor=NativeStopStartActor89(state);
                foreach(var message in prefix)
                {
                    if(message.Sequence==0||message.Sequence<=state.Cursor)continue;
                    bool consumed=owner.Deliver(message,actor);state=state with{Cursor=message.Sequence};
                    if(consumed){FixTrace20261103.Limited($"sc:{key}",$"stopstart rule {state.RuleIndex} consumed {message} done={owner.Done}");runtime.SynchronizeStopStartThread89(state.SessionId,state.RuleIndex,owner.Done);}
                }
                directConditions83[key]=state with{StopStart=owner.Capture(),SniffedManagers=owner.Sniffed.Order().ToArray(),Pending=false,ReadyAfter=0};
            }
            catch(Exception error)when(error is not OutOfMemoryException and not StackOverflowException)
            {Console.WriteLine($"fix-session: STOPSTART FAULT rule {state.RuleIndex}: {error}");runtime.FaultStopStartSource89(state.SessionId,state.RuleIndex,error);}
        }
    }
}
