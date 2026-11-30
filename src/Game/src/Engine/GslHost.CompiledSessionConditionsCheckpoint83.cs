namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record ConditionsSaved83(string CatalogSha256,string? NamesSession,Dictionary<string,string> ObjectNames,Dictionary<string,DirectCondition83> Conditions,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Dictionary<string,NativeWaitSleepState89>? WaitSleeps=null);
    private ConditionsSaved83 CaptureNativeAuthoredConditions83()=>new(compiledSessions83?.Catalog.ContentSha256??"",directConditionNameSession83,
        new(directConditionObjectNames83,StringComparer.Ordinal),directConditions83.ToDictionary(p=>p.Key,p=>p.Value with{
            SniffedManagers=p.Value.SniffedManagers.ToArray(),Trains=p.Value.Trains.ToArray()},StringComparer.Ordinal),
            directWaitSleeps89.Count==0?null:new(directWaitSleeps89,StringComparer.Ordinal));
    private ConditionsSaved83 PrepareNativeAuthoredConditions83(ConditionsSaved83 saved)
    {
        if(saved.CatalogSha256!=compiledSessions83?.Catalog.ContentSha256||saved.Conditions.Count>4096||saved.ObjectNames.Count>65536)
            throw new InvalidDataException("Native authored condition source checkpoint differs.");
        var expected=saved.NamesSession is{}id?ReadNativeConditionObjectNames83(id):new(StringComparer.Ordinal);
        if(expected.Count!=saved.ObjectNames.Count||expected.Any(p=>!saved.ObjectNames.TryGetValue(p.Key,out var value)||value!=p.Value))
            throw new InvalidDataException("Native authored condition profile names differ from original source.");
        var world=RequestRestoreWorld83();uint ceiling=world.IdentityPool?.Ceiling??throw new InvalidOperationException("No condition candidate identity pool.");
        var cars=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members)).Select(c=>c.NativeIdentity).ToHashSet();
        // Split managers use the composition's separate monotone 0x4000 namespace,
        // not IdentityPool. StopStart keeps its original train-list objects even
        // after a merge retires those managers. Admit only identities covered by
        // the ACTUAL candidate's saved allocation cursor, never the old live world.
        uint cloneSerial=ActiveInProcessRestoreContext83?.Document.Native?.World.CloneIdentityBase??0;
        bool Allocated(uint value)=>value is not(0 or uint.MaxValue)&&
            (value<ceiling||value>0x4000u&&(ulong)value<=0x4000UL+cloneSerial);
        foreach(var pair in saved.Conditions)
        {
            var state=pair.Value;
            if(pair.Key!=ConditionKey83(state.SessionId,state.RuleIndex)||state.ActivationSerial<=0||!double.IsFinite(state.ReadyAfter)||state.ReadyAfter<0||
                !float.IsFinite(state.PollInterval)||state.PollInterval<0||!double.IsFinite(state.PollDue)||state.PollDue<0||!IsNativeAuthoredCondition83(state.ClassName)||
                (state.ClassName is "ConsistCheckRule" or "ResourceCheckRule" or MultiResourceRule98.Class?state.PollInterval!=1:state.ClassName=="SpeedingCheck"?state.PollInterval<.9f||state.PollInterval>1.1f:state.PollInterval!=0)||
                !compiledSessions83!.Catalog.SessionMap.TryGetValue(state.SessionId,out var session)||session.Rule(state.RuleIndex)is not{}rule||rule.ScriptClass!=state.ClassName||rule.LibrarySha256!=state.LibrarySha256||
                state.SniffedManagers.Length>65536||state.Trains.Length>65536||state.SniffedManagers.Distinct().Count()!=state.SniffedManagers.Length||state.Trains.Distinct().Count()!=state.Trains.Length||
                state.SniffedManagers.Concat(state.Trains).Any(n=>!Allocated(n)||cars.Contains(n)))
                throw new InvalidDataException("Native authored condition continuation has a foreign source or manager identity.");
            if(state.TriggerSource is{}trigger)ValidateTriggerFrameCandidate90(state,trigger,world);
            if(state.StopStart is{}stop)
            {
                if(state.ClassName!="WaitTrainStopStart"||state.Pending||state.ReadyAfter!=0||!state.SniffedManagers.Order().SequenceEqual(stop.SniffedManagers.Order())||
                    stop.TrainReferences.Any(n=>!Allocated(n)||cars.Contains(n))||(stop.OtherReferences??[]).Any(n=>!Allocated(n)))
                    throw new InvalidDataException("Original StopStart candidate receiver/source references differ.");
                GeneratedStopStartCycle89.ValidateDetached(System.Text.Json.JsonSerializer.SerializeToElement(rule.Properties??new()),stop);
            }
            if(state.GeneratedJunction is{}generated)
            {
                if(state.ClassName!="MultiJunctionAlignCheck"||generated.Ready!=state.Pending)
                    throw new InvalidDataException("Generated junction checkpoint has another condition owner.");
                var properties=System.Text.Json.JsonSerializer.SerializeToElement(rule.Properties??new());
                int? CandidateDirection(string name)
                {
                    var candidateOwners=RequestRestoreNativeOwners24(world);
                    if(candidateOwners is not null)
                    {
                        var keys=RouteObjects.Where(o=>o.Kind.Contains("junction",StringComparison.OrdinalIgnoreCase)&&DirectSessionObjectName83(o.VmKey,o.MapName)==name)
                            .Select(o=>o.VmKey);
                        return candidateOwners.JunctionDirection(keys);
                    }
                    var graph=world.SourceTrackGraph;
                    var matches=RouteObjects.Where(o=>o.Kind.Contains("junction",StringComparison.OrdinalIgnoreCase)&&DirectSessionObjectName83(o.VmKey,o.MapName)==name)
                        .Select(o=>graph is not null&&graph.TryJunction(o.VmKey,out var j)?j:null).Where(j=>j is not null).DistinctBy(j=>j!.Identity).ToArray();
                    return matches.Length==1?matches[0]!.Control.Direction:null;
                }
                _=BindGeneratedJunction83(state,properties,candidateDirection:CandidateDirection);
            }
        }
        return saved with{WaitSleeps=PrepareNativeWaitSleeps89(saved.WaitSleeps,world),ObjectNames=expected,Conditions=saved.Conditions.ToDictionary(p=>p.Key,p=>p.Value with{
            SniffedManagers=p.Value.SniffedManagers.ToArray(),Trains=p.Value.Trains.ToArray()},StringComparer.Ordinal)};
    }
    private void PublishNativeAuthoredConditions83(ConditionsSaved83 saved)
    {directConditionNameSession83=saved.NamesSession;directConditionObjectNames83=saved.ObjectNames;directConditions83=saved.Conditions;directWaitSleeps89=saved.WaitSleeps??new(StringComparer.Ordinal);}
    private void BindNativeAuthoredConditionsCheckpoint83()=>BindCheckpointOwner83<ConditionsSaved83,ConditionsSaved83>(
        "session-conditions","direct-authored-native-conditions83/1",CaptureNativeAuthoredConditions83,PrepareNativeAuthoredConditions83,
        CaptureNativeAuthoredConditions83,PublishNativeAuthoredConditions83);
}
