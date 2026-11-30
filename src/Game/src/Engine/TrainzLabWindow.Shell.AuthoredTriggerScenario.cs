using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildAuthoredTriggerScenario()=>BuildAuthoredTriggerAcceptance(false);
    private void BuildAuthoredTriggerColdRestoreScenario()=>BuildAuthoredTriggerAcceptance(true);
    private void BuildAuthoredTriggerAcceptance(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        foreach(var source in new[]{("outback-australia","447264-100006",new[]{47}),
            ("british-midlands","447264-100004",new[]{111,113}),
            ("usa-city-and-country","447264-100002",new[]{45,47,49}),
            ("usa-city-and-country","61119-100001",new[]{206})})
        {
            string map=source.Item1,id=source.Item2;int[] rules=source.Item3;
            double checkedAt=-1,resumeAt=0;JsonElement? latest=null;string? savedWindows=null,savedRouter=null;ulong savedSequence=0;
            JsonElement Runtime()
            {
                using var doc=JsonDocument.Parse(_gslHost!.CaptureSessionRuntime());
                return doc.RootElement.Clone();
            }
            bool Activated(JsonElement runtime)=>rules.All(index=>runtime.GetProperty("ruleStates").EnumerateArray().Any(rule=>
                rule.GetProperty("index").GetInt32()==index&&rule.GetProperty("className").GetString()=="TriggerCheckRule"&&
                rule.GetProperty("fields").TryGetProperty("m_isActivated",out var active)&&active.GetInt32()==1));
            ulong EventSequence(JsonElement runtime)=>runtime.GetProperty(savedRouter is null?"nativeTriggerSequence":"nativePostedSequence").GetUInt64();
            void SaveRuntime(string phase,JsonElement runtime)=>File.WriteAllText(Path.Combine(_options.StateDir??".",
                "authored-triggers-"+id+"-"+phase+".json"),runtime.GetRawText());
            Step("load original authored trigger world "+id,()=>BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==id)));
            Step("wait for original authored trigger world "+id,done:()=>_shellState==ShellStateKind.Driver,max:4800);
            Step(cold?"restore original trigger continuation "+id:"start original objective roots "+id,()=>
            {
                PauseShell("authored trigger acceptance");
                _browserSaveOverride=Path.Combine(_options.StateDir??".","authored-trigger-saves",id+".json");
                var host=_gslHost??throw new InvalidDataException("No original source trigger receiver graph.");
                if(cold)
                {
                    var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                    var expected=doc.Native?.World.TrackTriggers??throw new InvalidDataException("No saved native trigger continuation.");
                    savedWindows=JsonSerializer.Serialize(expected);
                    savedRouter=doc.Native!.World.SourceScriptRouter is{} savedSource?JsonSerializer.Serialize(savedSource):null;
                    savedSequence=doc.Native.World.SourceScriptRouter?.Sequence??expected.Sequence;
                    var old=_sim;LoadShellSession();
                    RecordShellCheck("fresh process installs saved authored trigger world "+id,!ReferenceEquals(old,_sim),_shellMessage);
                    if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                    latest=Runtime();SaveRuntime("cold-restored",latest.Value);
                    RecordShellCheck("fresh process retains exact native trigger windows and delivery watermark "+id,
                        JsonSerializer.Serialize(_nativeSession!.TrackTriggers!.Capture())==savedWindows&&
                        (savedRouter is null||JsonSerializer.Serialize(_sim!.SourcePostedRouter!.Capture())==savedRouter),null);
                    RecordShellCheck("fresh process restores actual original TriggerCheckRule activation "+id,Activated(latest.Value),null);
                    RecordShellCheck("fresh process restores acknowledged source event sequence "+id,
                        EventSequence(latest.Value)==savedSequence,null);
                }
                else
                {
                    if(!host.SynchronizeFrame(_clock,new SimGslState{Sim=_sim!},out string? error))throw new InvalidDataException(error);
                    var started=host.StartRegisteredSession();
                    if(!started.Success||!started.LifecycleStarted)throw new InvalidDataException(started.Error);
                    latest=Runtime();SaveRuntime("before",latest.Value);
                    RecordShellCheck("source objective roots started on exact selected population "+id,
                        host.CurrentSession is{LifecycleStarted:true} profile&&profile.Id==id&&_scene!.Assets.AuthoredSession!.Id==id,null);
                    RecordShellCheck("original trigger conditions begin inactive "+id,!Activated(latest.Value),null);
                }
                ResumeShell("native authored trigger dispatch");resumeAt=_clock;
            });
            Step("wait for actual route-scanned source trigger activation "+id,done:()=>
            {
                if(_clock-resumeAt<2||_clock-checkedAt<.25)return false;
                checkedAt=_clock;latest=Runtime();
                return Activated(latest.Value)&&_nativeSession!.TrackTriggers is{Pending.Count:0}&&
                    (_sim!.SourcePostedRouter is null||_sim.SourcePostedRouter.Pending.Count==0);
            },max:3600);
            Step("prove ordinary native/source trigger save boundary "+id,()=>
            {
                PauseShell("source trigger ordinary save acceptance");
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                var windows=doc.Native?.World.TrackTriggers??throw new InvalidDataException("Native trigger windows were omitted from the save.");
                savedWindows=JsonSerializer.Serialize(windows);
                savedRouter=doc.Native!.World.SourceScriptRouter is{} sourceRouter?JsonSerializer.Serialize(sourceRouter):null;
                savedSequence=doc.Native.World.SourceScriptRouter?.Sequence??windows.Sequence;
                latest=Runtime();SaveRuntime(cold?"cold-continued":"saved",latest.Value);
                RecordShellCheck("actual route scanner feeds original profile windows "+id,_nativeSession!.TrackTriggers!.Observations>0,null);
                RecordShellCheck("original event pairs activate authored TriggerCheckRule children "+id,Activated(latest.Value),null);
                RecordShellCheck("ordinary save has acknowledged all original native events "+id,
                    savedSequence>0&&windows.Pending.Length==0&&
                    (doc.Native.World.SourceScriptRouter is{} savedPosted
                        ?savedPosted.Acknowledged==savedSequence&&savedPosted.Pending.Count==0
                        :windows.Acknowledged==savedSequence)&&EventSequence(latest.Value)==savedSequence,null);
                using(var checkpoint=JsonDocument.Parse(doc.VmStatics!))
                    RecordShellCheck("trigger save joins the current source and native clocks "+id,
                        Math.Abs(checkpoint.RootElement.GetProperty("clock").GetDouble()-doc.SimClock)<1e-8,null);
                if(!cold)
                {
                    var old=_sim;LoadShellSession();
                    RecordShellCheck("ordinary load replaces actual trigger world "+id,!ReferenceEquals(old,_sim),_shellMessage);
                    if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                    latest=Runtime();SaveRuntime("warm-restored",latest.Value);
                    RecordShellCheck("ordinary load preserves exact native window and event continuation "+id,
                        JsonSerializer.Serialize(_nativeSession!.TrackTriggers!.Capture())==savedWindows&&
                        (savedRouter is null||JsonSerializer.Serialize(_sim!.SourcePostedRouter!.Capture())==savedRouter),null);
                    RecordShellCheck("ordinary load preserves original activated objective receivers "+id,Activated(latest.Value),null);
                    RecordShellCheck("ordinary load preserves source event deduplication sequence "+id,
                        EventSequence(latest.Value)==savedSequence,null);
                }
                RecordShellCheck("normal authored trigger channel has no source errors or refusals "+id,
                    _gslHost!.Available&&_gslHost.NativeDriverCallsRefused==0&&_gslHost.VmErrors.Count==0,string.Join(";",_gslHost.VmErrors));
                _browserSaveOverride=null;
            });
        }
    }
}
