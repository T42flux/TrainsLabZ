using System.Text.Json;

namespace TrainzLab.Engine;

internal sealed record TriggerSourceState90(string SourceSha256,int Version,bool Running,bool Activated,bool ChildrenRunning,
    uint[] Trains,uint[] SniffedActors);
internal sealed record TriggerSourceServices90(Func<bool> Paused,Func<bool> WasComplete,Action<bool> SetComplete,
    Func<uint[]> ResolveSniffs,Func<uint,bool> IsTrain,Func<uint,bool> MatchesTrain,Func<uint,bool> DirectionMatches,
    Func<uint,string?> TriggerName,Action ResetChildren,Action UnpauseChildren,Action PauseChildren,Action UpdateChildren,
    Func<uint,uint,bool>? InitialOccupant=null);

// Direct translation of the retained COMPILED ThreadPollCondition, not a generic
// condition flag. All services bind actual current game/queue/rule owners.
internal sealed class TriggerSourceCycle90
{
    internal const string Library="b5461577e2b574cad99bb2125a3042225bc936120ec9721e23a2cf6bb5362186";
    readonly TriggerSourceServices90 services;
    readonly HashSet<string> triggerNames;
    readonly bool once,waitForChildren,directional;
    bool running,activated,childrenRunning;
    readonly List<uint> trains=[];
    uint[] sniffed=[];
    internal bool Running=>running;
    internal static string[] Names(JsonElement properties)
    {
        var settings=CompiledSessionProperties83.Find(properties,"triggerslist/")??properties;
        var list=CompiledSessionProperties83.Find(settings,"triggerslist/triggerslist");
        if(list is null)return [];
        if(list.Value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Original Trigger name list is not an initialized array.");
        var rows=list.Value.EnumerateObject().ToArray();
        if(rows.Any(r=>!int.TryParse(r.Name,out int i)||i<0))throw new InvalidDataException("Original Trigger list has a nonnumeric source index.");
        return rows.OrderBy(r=>int.Parse(r.Name,System.Globalization.CultureInfo.InvariantCulture)).Select(r=>CompiledSessionProperties83.Scalar(r.Value)).ToArray();
    }
    internal TriggerSourceCycle90(JsonElement properties,TriggerSourceServices90 services,bool start=false)
    {
        this.services=services;var settings=CompiledSessionProperties83.Find(properties,"triggerslist/")??properties;
        triggerNames=Names(properties).ToHashSet(StringComparer.Ordinal);
        once=CompiledSessionProperties83.Flag(settings,"runonlyonce");
        waitForChildren=CompiledSessionProperties83.Flag(settings,"childrulestop");
        directional=CompiledSessionProperties83.Flag(settings,"directionalmode");
        if(start)ExecuteRule();
    }
    internal void ExecuteRule()
    {
        if(running){services.ResetChildren();services.UpdateChildren();return;}
        // Source offsets0-18 clear childrenRunning and train list, but do NOT
        // clear field24 activated. Preserve that distinction on thread restart.
        childrenRunning=false;trains.Clear();sniffed=services.ResolveSniffs();
        if(sniffed.Length>65536||sniffed.Any(n=>n is 0 or uint.MaxValue)||sniffed.Distinct().Count()!=sniffed.Length)
            throw new InvalidDataException("Original Trigger sniff endpoints are invalid or aliased.");
        running=true;
    }
    internal bool Deliver(CompiledRuleEvent83 message,uint actor)
    {
        if(message.Destination==actor&&message.Source==actor&&message.Major=="ConditionalScenarioBehavior"&&message.Minor=="DelayedRestart")
        {ExecuteRule();return true;}
        if(!running||message.Major!="Object"||!sniffed.Contains(message.Source)&&!sniffed.Contains(message.Destination))return false;
        // Both real native envelope directions are sniffed. Source checks Pause/
        // WasComplete BEFORE Trigger/Train casts, even for an ignored minor.
        if(services.Paused()||services.WasComplete()&&once)
        {running=false;sniffed=[];return true;}
        if(!sniffed.Contains(message.Destination))return true;
        string? name=services.TriggerName(message.Destination);
        bool initialLeave=false;
        if(!services.IsTrain(message.Source))
        {
            // fix7: a listed train that no longer exists (absorbed by a coupling inside the trigger) still
            // leaves the list when its window reports Leave. Before, the cast failed, the stale entry kept the
            // rule's children running forever and its ModifyScore was never undone (Local Passenger: the
            // coaches' CS2 +1 survived coupling, so consists_parked never returned to 0 and a later re-entry
            // could not count). Enter for a missing train is still ignored.
            int gone=trains.IndexOf(message.Source);
            if(message.Minor!="Leave"||gone<0||name is null||!triggerNames.Contains(name))return true;
            trains.RemoveAt(gone);
        }
        else
        {
        if(name is null||!triggerNames.Contains(name)||!services.MatchesTrain(message.Source))return true;
        int at=trains.IndexOf(message.Source);
        if(message.Minor=="Enter"&&at<0&&(!directional||services.DirectionMatches(message.Source)))trains.Add(message.Source);
        else if(message.Minor=="Leave"&&at>=0)
        {
            trains.RemoveAt(at);
            initialLeave=services.InitialOccupant?.Invoke(message.Source,message.Destination)==true;
        }
        // fix10: a rule that has never counted a train is not used up by a message that leaves its list empty and
        // unchanged (a Leave or Stopped for a train it never saw enter). A child TriggerCheck started by its parent's
        // Enter misses an Enter the same trigger tick already delivered (Express: the train starts inside both
        // Terminus triggers, so S3 back starts S3 front after S3 front's Enter). The original source then completes
        // the once-only S3 front check on departure and its +17 can never be scored (best score 85, award needs 90).
        else if(at<0&&trains.Count==0&&!activated&&!childrenRunning)return true;
        }
        // Source299-440 runs this after ANY valid matching Object minor, not a
        // guessed Enter-only poll. It does not ResetSelf or clear own completion.
        if(trains.Count>0)
        {
            if(!activated)
            {
                activated=true;
                if(!childrenRunning)
                {childrenRunning=true;services.ResetChildren();services.UnpauseChildren();}
            }
        }
        else
        {
            activated=false;
            if(childrenRunning&&waitForChildren)return true;
            services.PauseChildren();childrenRunning=false;
            // fix10: a train that was already standing in the trigger when the session began did not arrive there.
            // When it leaves, a once-only rule it set off re-arms for a real arrival instead of being used up
            // (Express: the train starts in the Terminus S3 back/S3 front stop triggers; without this the S3 stop
            // bonus can never be scored on the return and the award, 90+, is out of reach).
            if(once&&!initialLeave)services.SetComplete(true);
        }
        return true;
    }
    internal TriggerSourceState90 Capture()=>new(Library,1,running,activated,childrenRunning,trains.ToArray(),sniffed.ToArray());
    internal static void Validate(TriggerSourceState90 state)
    {
        if(state.SourceSha256!=Library||state.Version!=1||state.Trains is null||state.SniffedActors is null||
            state.Trains.Length>65536||state.SniffedActors.Length>65536||state.Trains.Concat(state.SniffedActors).Any(i=>i is 0 or uint.MaxValue)||
            state.Trains.Distinct().Count()!=state.Trains.Length||state.SniffedActors.Distinct().Count()!=state.SniffedActors.Length||
            !state.Running&&state.SniffedActors.Length!=0)
            throw new InvalidDataException("Original Trigger saved source-thread state differs.");
    }
    internal void Restore(TriggerSourceState90 state)
    {
        Validate(state);running=state.Running;activated=state.Activated;childrenRunning=state.ChildrenRunning;
        trains.Clear();trains.AddRange(state.Trains);sniffed=state.SniffedActors.ToArray();
    }
}
