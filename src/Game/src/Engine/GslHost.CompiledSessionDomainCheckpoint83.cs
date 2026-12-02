using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record DirectVehiclePhysicsOverride83(string Vehicle,float Expansion,float CouplingVelocity);

public sealed partial class GslHost
{
    private sealed record BrowserSaved83(SourceSessionBrowser83 View,string? Checkpoint,DirectTimedBrowser83? Timed=null);
    private sealed record CleanupSaved83(uint Vehicle,double Due);
    private sealed record DisplayedSaved83(string DisplayName,string VariableName);
    private sealed record SessionDomainSaved83(string? HtmlSourceSha256,BrowserSaved83[] Browsers,string[] Completions,
        string[] Sequence,string[] SequenceAssets,int PageIndex,int HighestVisited,int? SequenceId,int NextId,bool ScrollEnabled,
        Dictionary<string,int> PageFlags,Dictionary<string,double> CleanupDelays,CleanupSaved83[] CleanupPending,
        SourceConsistController83? Consists,DisplayedSaved83[] Variables,DirectVehiclePhysicsOverride83[] Physics,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ObjectiveSaved98? ObjectiveState=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        NavigationSet98[]? NavigationSets=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        DeferredSessionJunctionSaved98[]? DeferredJunctions=null);
    private sealed record SessionDomainLive83(SessionDomainSaved83 Saved,Dictionary<int,DirectBrowser83> Browsers,
        HashSet<string> Completions,Dictionary<string,int> Flags,Dictionary<string,double> CleanupDelays,
        List<(uint Vehicle,double Due)> CleanupPending,List<(string DisplayName,string VariableName)> Variables,
        Dictionary<string,DirectVehiclePhysicsOverride83> Physics,Dictionary<TrainVehicle,VehiclePhysicsSpec> Specs,List<SessionObjective98> Objectives,Dictionary<string,NavigationSet98> NavigationSets,
        Dictionary<uint,DeferredSessionJunctionLive98> DeferredJunctions);

    private static VehiclePhysicsSpec CopyAuthoredVehicleSpec83(VehiclePhysicsSpec source,float expansion,float velocity)=>
        new(){Name=source.Name,Traincar=source.Traincar,EngineKuid=source.EngineKuid,MassKg=source.MassKg,Powered=source.Powered,
            OriginalDccDisabledByte=source.OriginalDccDisabledByte,OriginalRealEngineByte=source.OriginalRealEngineByte,
            DisableExtraTrackSounds=source.DisableExtraTrackSounds,Engine=source.Engine,Source=source.Source,
            AuthoredMaxTractiveEffortN=source.AuthoredMaxTractiveEffortN,MaxCompressionStressN=source.MaxCompressionStressN,
            MaxExpansionStressN=expansion,MaxCoupleSpeedMps=velocity,MaxCouplerGap=source.MaxCouplerGap};

    private SessionDomainSaved83 CaptureSessionDomain83()=>new(DirectBrowserSourceSha25683,
        directBrowsers83.Values.Select(x=>new BrowserSaved83(x.View,x.Checkpoint,x.Timed)).ToArray(),directBrowserCompletions83.ToArray(),
        directBrowserSequence83.ToArray(),directBrowserSequenceAssets83.ToArray(),directBrowserPageIndex83,directBrowserHighestVisited83,
        directBrowserSequenceId83,directBrowserNextId83,directBrowserSequenceScrollEnabled83,new(directBrowserPageFlags83,StringComparer.Ordinal),
        new(directCleanupDelays83,StringComparer.Ordinal),directCleanupPending83.Select(x=>new CleanupSaved83(x.Vehicle,x.Due)).ToArray(),
        DirectConsistController83,directDisplayedVariables83.Select(x=>new DisplayedSaved83(x.DisplayName,x.VariableName)).ToArray(),directPhysicsOverrides83.Values.ToArray(),
        ObjectiveButtonAvailable98 ? new ObjectiveSaved98(ObjectiveListProperties98()) : null,CaptureNavigationSets98(),
        CaptureDeferredSessionJunctions98());

    private DeferredSessionJunctionSaved98[]? CaptureDeferredSessionJunctions98()
        // Restore reads back published host sections before binding the candidate world.
        =>directDeferredJunctions20261104.Count==0?null:
            directDeferredJunctions20261104.Values.Select(held=>held.Saved).ToArray();

    private Dictionary<uint,DeferredSessionJunctionLive98> PrepareDeferredSessionJunctions98(
        DeferredSessionJunctionSaved98[]? saved,TrainSim world,bool readLive)
    {
        if(readLive)return new(directDeferredJunctions20261104);
        var pending=new Dictionary<uint,DeferredSessionJunctionLive98>();
        if(saved is null||saved.Length==0)return pending;
        if(saved.Length>65536)throw new InvalidDataException("Deferred session junction inventory exceeds its source bounds.");
        var detached=ActiveInProcessRestoreContext83 is {} candidate
            ?candidate.Document.Native?.World.TrackGraph?.Junctions
                ??throw new InvalidDataException("Deferred session junctions have no saved native graph.")
            :null;
        foreach(var row in saved)
        {
            if(row is null||row.Junction is 0 or uint.MaxValue||string.IsNullOrEmpty(row.SourceKey)||
                row.Knot==uint.MaxValue||row.Direction is <0 or >2)
                throw new InvalidDataException("Invalid deferred session junction checkpoint.");
            var graph=world.SourceTrackGraph;
            bool owned=detached is not null
                ?detached.Any(item=>item.Identity==row.Junction&&item.Source.CanonicalKey==row.SourceKey&&
                    item.Source.Knot==row.Knot&&item.Source.Vertex>=0)
                :graph is not null&&graph.TryJunction(row.Junction,out var junction)&&
                    junction.Source.CanonicalKey==row.SourceKey&&junction.Source.Knot==row.Knot&&junction.Source.Vertex>=0;
            if(!owned||!pending.TryAdd(row.Junction,new(row,world,null)))
                throw new InvalidDataException("Deferred session junction checkpoint lost its native source actor.");
        }
        return pending;
    }

    private SessionDomainLive83 PrepareSessionDomain83(SessionDomainSaved83 saved,bool readLive=false)
    {
        if(saved.HtmlSourceSha256!=DirectBrowserSourceSha25683||saved.NextId<0||saved.Sequence.Length!=saved.SequenceAssets.Length||
            saved.PageIndex<0||saved.HighestVisited<saved.PageIndex||saved.Sequence.Length>0&&saved.PageIndex>=saved.Sequence.Length||
            saved.Browsers.Length>4096||saved.Variables.Length>4096||saved.CleanupPending.Any(x=>x.Vehicle is 0 or uint.MaxValue||!double.IsFinite(x.Due)||x.Due<0)||
            saved.CleanupDelays.Values.Any(x=>!double.IsFinite(x)||x<0)||saved.PageFlags.Values.Any(x=>x<0))
            throw new InvalidDataException("Invalid direct session Browser/domain checkpoint.");
        var browsers=new Dictionary<int,DirectBrowser83>();
        foreach(var browser in saved.Browsers)
        {
            var view=browser.View;
            if (view.Owner=="ObjectiveList" && !readLive) continue;
            if(view.Id<=0||view.Id>saved.NextId||view.Rect.Length!=4||view.Rect[2]<=view.Rect[0]||view.Rect[3]<=view.Rect[1]||view.Buttons.Length!=2||
                !browsers.TryAdd(view.Id,new(){View=view,Checkpoint=browser.Checkpoint,Timed=browser.Timed}))
                throw new InvalidDataException("Invalid original Browser identity or bounds in checkpoint.");
            ValidateDirectTimedBrowser83(browser.Timed,view,browser.Checkpoint);
            // Exact catalogue identity must exist, including source templates.
            if (view.Owner=="ObjectiveList")
            {
                if(view.Asset!=ObjectiveLibrary98 || view.File!=ObjectivePage98 || browser.Checkpoint!=null)
                    throw new InvalidDataException("Invalid objective browser identity.");
            }
            else if (view.Owner == SessionModeRules98.ControlClass) ValidateControlModeBrowser98(view, browser.Checkpoint);
            else if(view.Owner is LegacyHtmlRule98.Class or LegacyHtmlRule98.VideoClass)ValidateLegacyHtmlView98(view,browser.Checkpoint);
            else if(!IsDirectScheduleBrowser83(view)&&!IsTrainInspectorView98(view))_=RenderDirectPage83(view.File,null,view.Asset);
        }
        if(saved.SequenceId is{}sequence&&!browsers.ContainsKey(sequence))throw new InvalidDataException("Missing original sequence Browser identity.");
        for(int i=0;i<saved.Sequence.Length;i++)_=RenderDirectPage83(saved.Sequence[i],null,saved.SequenceAssets[i]);
        if(saved.Consists is{}consists&&DirectConsistController83 is{}liveConsists&&consists.CatalogSha256!=liveConsists.CatalogSha256)
            throw new InvalidDataException("Direct consist catalogue content differs from saved controller.");
        var world=RequestRestoreWorld83();
        var cars=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members)).Distinct().ToArray();
        var specs=new Dictionary<TrainVehicle,VehiclePhysicsSpec>();var physics=new Dictionary<string,DirectVehiclePhysicsOverride83>(StringComparer.Ordinal);
        foreach(var item in saved.Physics)
        {
            if(!float.IsFinite(item.Expansion)||!float.IsFinite(item.CouplingVelocity)||item.Expansion<0||item.CouplingVelocity<0||!physics.TryAdd(item.Vehicle,item))
                throw new InvalidDataException("Invalid source vehicle physics checkpoint override.");
            var matching=cars.Where(c=>c.SourceKey==item.Vehicle).ToArray();
            if(matching.Length!=1)throw new InvalidDataException("Saved vehicle physics override has no canonical vehicle.");
            specs.Add(matching[0],readLive?matching[0].Spec:CopyAuthoredVehicleSpec83(matching[0].Spec,item.Expansion,item.CouplingVelocity));
        }
        return new(saved,browsers,saved.Completions.ToHashSet(StringComparer.Ordinal),new(saved.PageFlags,StringComparer.Ordinal),
            new(saved.CleanupDelays,StringComparer.Ordinal),saved.CleanupPending.Select(x=>(x.Vehicle,x.Due)).ToList(),
            saved.Variables.Select(x=>(x.DisplayName,x.VariableName)).ToList(),physics,specs,PrepareObjectives98(saved.ObjectiveState,readLive),PrepareNavigationSets98(saved.NavigationSets),
            PrepareDeferredSessionJunctions98(saved.DeferredJunctions,world,readLive));
    }
    private void PublishSessionDomain83(SessionDomainLive83 prepared)
    {
        var saved=prepared.Saved;
        _objectives98=prepared.Objectives;
        _navigationSets98=prepared.NavigationSets;
        PublishNavigationContacts98();
        ObjectiveButtonAvailable98=saved.ObjectiveState is not null;
        directBrowsers83=prepared.Browsers;directBrowserCompletions83=prepared.Completions;
        directBrowserSequence83=saved.Sequence;directBrowserSequenceAssets83=saved.SequenceAssets;
        directBrowserPageIndex83=saved.PageIndex;directBrowserHighestVisited83=saved.HighestVisited;
        directBrowserSequenceId83=saved.SequenceId;directBrowserNextId83=saved.NextId;directBrowserPageFlags83=prepared.Flags;directBrowserSequenceScrollEnabled83=saved.ScrollEnabled;
        directCleanupDelays83=prepared.CleanupDelays;directCleanupPending83=prepared.CleanupPending;
        directDeferredJunctions20261104=prepared.DeferredJunctions;
        DirectConsistController83=saved.Consists;directDisplayedVariables83=prepared.Variables;directPhysicsOverrides83=prepared.Physics;
        foreach(var pair in prepared.Specs)pair.Key.Spec=pair.Value;
        PublishDirectSessionBrowsers83();
    }
    private void BindInProcessSessionDomainCheckpoint83()
    {
        // Cold resume has not registered/started a new authored profile. Bind
        // immutable original page providers before checking the saved source
        // identity; never depend on old-timeline Browser state for admission.
        ConfigureDirectSessionBrowser83(Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")));

        BindCheckpointOwner83<SessionDomainSaved83,SessionDomainLive83>(
            "session-domain","direct-authored-session-domain83/1",CaptureSessionDomain83,s=>PrepareSessionDomain83(s),
            ()=>PrepareSessionDomain83(CaptureSessionDomain83(),readLive:true),PublishSessionDomain83);
        BindDirectDriverSetupCheckpoint83();
        BindNativeAuthoredConditionsCheckpoint83();
        BindInProcessTrainSchedulesCheckpoint83();
        BindInProcessMiscCheckpoint83();
        BindInProcessVehicleDetailsCheckpoint83();
    }

    private void ResetCompiledSessionDomain83()
    {
        ResetNorthbayFirstSaveRules98();
        ResetOlderHighlandFirstSaveRules98();
        directBrowsers83=[];directBrowserCompletions83=new(StringComparer.Ordinal);directBrowserSequence83=[];directBrowserSequenceAssets83=[];
        directBrowserPageIndex83=directBrowserHighestVisited83=0;directBrowserSequenceId83=null;directBrowserPageFlags83=new(StringComparer.Ordinal);
        _objectives98=[];ObjectiveButtonAvailable98=false;
        _navigationSets98=new(StringComparer.Ordinal);
        ResetWaybillWindow98();
        PublishNavigationContacts98();
        directCleanupDelays83=new(StringComparer.Ordinal);directCleanupPending83=[];directDisplayedVariables83=[];DirectConsistController83=null;
        directDeferredJunctions20261104.Clear();
        directPhysicsOverrides83=new(StringComparer.Ordinal);
        directDetailsPages83=[];directRuleActors83=new(StringComparer.Ordinal);directDriverSetups83=new(StringComparer.Ordinal);
        directConditions83=new(StringComparer.Ordinal);directConditionObjectNames83=new(StringComparer.Ordinal);directConditionNameSession83=null;
        directSchedulePages83=[];directTrainTimetables83=[];directDriveSchedules83=new(StringComparer.Ordinal);
        PublishDirectSessionBrowsers83();
    }
}
