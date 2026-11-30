using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Inert during ordinary play. The call site is AFTER the genuine owner
    // applies/ACKs committed effects, before the next ShellUpdate close commit.
    private Action? scenarioLifecycleAcceptanceCloseObserver83;
    private void ObserveScenarioLifecycleAcceptanceClose83()
    {
        if(scenarioLifecycleAcceptanceCloseObserver83 is not{}observe||
           _sim?.WorldDriverView.ScenarioCloseRequested83!=true)return;
        scenarioLifecycleAcceptanceCloseObserver83=null;
        observe();
    }

    private void BuildScenarioLifecycleAcceptance83(string mode,Action<string> capture)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck("lifecycle83 "+name,ok,detail);
        void Require(string name,bool ok,string? detail=null)
        {Check(name,ok,detail);if(!ok)throw new InvalidDataException(name+": "+detail);}
        if(mode is not("warm"or"cold"))throw new InvalidDataException("Unknown lifecycle acceptance mode.");
        string directory=Path.Combine(_options.StateDir??throw new InvalidDataException("Lifecycle acceptance needs isolated --state-dir."),"session-lifecycle83");
        Directory.CreateDirectory(directory);
        string input=Path.Combine(directory,"midfade.json");
        string? inputHash=null,oldContext=null;
        uint[]? savedWords=null;
        ulong savedAck=0,routerSequence=0,overlaySequence=0;
        double sourceDue=0,pausedClock=0,pausedSourceClock=0;
        uint pausedNativeFrame=0;
        float pausedRemaining=0;
        TrainSim? savedWorld=null;
        NativeWorldDriverView? savedView=null;
        GslHost? savedHost=null;
        bool observedClose=false;
        var observations=new List<object>();
        static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void Evidence(string phase,object row)
        {
            observations.Add(new{phase,row});
            File.WriteAllText(Path.Combine(directory,mode+"-observations.json"),JsonSerializer.Serialize(new
            {
                schema="actual-window-scenario-lifecycle83/1",mode,dllSha256=Hash(typeof(Scene).Assembly.Location),
                sourceSha256="0391d8e069a2ab59a7f75604502326610e9f6d5365335d8136225dcf299397a7",observations,
                qualification="Actual Game owners/save/load/render/clock/close with explicitly declared PRIVATE EndScenario fade inputs. Unchanged original Pause owns delayed source Quit. No authored mission, award, original-device raster or audio parity is claimed."
            },new JsonSerializerOptions{WriteIndented=true}));
        }
        JsonElement Inspect()=>_gslHost!.ScenarioLifecycleAcceptance83("inspect");
        void ReadEndpoint(JsonElement result)
        {
            Require("private source endpoint started",result.GetProperty("started").GetBoolean()&&result.GetProperty("flags").GetInt32()==14);
            Require("exact original compiled source",result.GetProperty("sourceSha256").GetString()=="0391d8e069a2ab59a7f75604502326610e9f6d5365335d8136225dcf299397a7");
            Require("declared two second private fade",result.GetProperty("fade").GetSingle()==2f);
            routerSequence=result.GetProperty("routerSequence").GetUInt64();
            overlaySequence=result.GetProperty("overlaySequence").GetUInt64();
            sourceDue=result.GetProperty("due").GetDouble();
            var pending=result.GetProperty("pending");
            Require("original delayed source0 destination0 Quit pending",pending.GetArrayLength()==1&&pending[0].GetProperty("routerSequence").GetUInt64()==routerSequence&&
                pending[0].GetProperty("due").GetDouble()==sourceDue&&pending[0].GetProperty("sourceZero").GetBoolean()&&pending[0].GetProperty("destinationZero").GetBoolean());
        }
        void ReadSavedWords()
        {
            var doc=SnapshotStore.Load(input,out string error)??throw new InvalidDataException(error);
            using var checkpoint=JsonDocument.Parse(doc.VmStatics??throw new InvalidDataException("No source checkpoint."));
            (savedAck,savedWords)=ScenarioLifecycleCheckpointWords83(checkpoint.RootElement);
            Require("savefile contains all nine midfade raw words",savedWords.Length==9&&BitConverter.UInt32BitsToSingle(savedWords[8])>0&&BitConverter.UInt32BitsToSingle(savedWords[8])<2f);
            Evidence("ordinary midfade save",new{path=input,sha256=Hash(input),doc.SimClock,appliedSequence=savedAck,words=savedWords});
        }
        void RestoreOrdinaryMidfade()
        {
            var beforeWorld=_sim!;var beforeView=beforeWorld.WorldDriverView;
            string beforeContext=_gslHost!.ScenarioLifecycle83State!.Context;
            _browserSaveOverride=input;try{LoadShellSession();}finally{_browserSaveOverride=null;}
            Require("ordinary load replaces actual world and view",!ReferenceEquals(beforeWorld,_sim)&&_sim is not null&&!ReferenceEquals(beforeView,_sim.WorldDriverView),_shellMessage);
            Require("new native session owns restored world",_nativeSession is{Suspended:false}&&ReferenceEquals(_nativeSession.World,_sim));
            Require("cold transport context renewed",_gslHost!.ScenarioLifecycle83State is{}page&&page.Context!=beforeContext);
            Require("nine saved words restored before another render",_sim!.WorldDriverView.ScenarioLifecycle83.Overlay.CaptureWords().SequenceEqual(savedWords!));
            Require("saved owner acknowledgement restored",_gslHost.ScenarioLifecycle83Applied==savedAck&&savedAck==overlaySequence);
            Require("new owner has no replayed close",!_sim.WorldDriverView.ScenarioCloseRequested83&&_sim.WorldDriverView.ScenarioCloseRequests83==0);
            Require("ordinary input remains byte exact",Hash(input)==inputHash);
            savedWorld=_sim;savedView=_sim.WorldDriverView;savedHost=_gslHost;oldContext=savedHost.ScenarioLifecycle83State!.Context;
            Evidence("ordinary load before next render",new{worldReplaced=true,viewReplaced=true,context=oldContext,words=savedView.ScenarioLifecycle83.Overlay.CaptureWords(),applied=savedHost.ScenarioLifecycle83Applied});
        }
        Step("load actual Australia original profile",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId=="447264-100006")));
        Step("wait actual original world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("pause actual owners and prepare isolated source receiver",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;PauseShell("private original EndScenario owner diagnostic");
            Require("actual authoritative normal world",_sim is not null&&_nativeSession is{Suspended:false}&&ReferenceEquals(_nativeSession.World,_sim)&&_gslHost is{Available:true});
            Require("settle existing source work",_gslHost!.SynchronizeFrame(_clock,new SimGslState{Sim=_sim!},out string? error),error);
            ProcessGsl();
            using var before=JsonDocument.Parse(_gslHost.CaptureSessionRuntime());
            string authored=before.RootElement.GetProperty("ruleStates").GetRawText();
            _gslHost.ScenarioLifecycleAcceptance83("prepare");
            if(mode=="warm")ReadEndpoint(_gslHost.ScenarioLifecycleAcceptance83("begin",2f));
            using var after=JsonDocument.Parse(_gslHost.CaptureSessionRuntime());
            Require("diagnostic leaves every authored rule field unchanged",authored==after.RootElement.GetProperty("ruleStates").GetRawText());
            ProcessGsl();
            if(mode=="cold")
            {
                Require("retained warm input exists",File.Exists(input),input);
                inputHash=Hash(input);ReadSavedWords();
                // Source metadata comes from the save on ordinary load. Do not
                // call Pause/begin again in this fresh-process cold scenario.
                var doc=SnapshotStore.Load(input,out string loadError)??throw new InvalidDataException(loadError);
                using var checkpoint=JsonDocument.Parse(doc.VmStatics!);
                overlaySequence=ScenarioLifecycleCheckpointDiagnostic83(checkpoint.RootElement,"diagnostic_overlay_sequence").GetUInt64();
                RestoreOrdinaryMidfade();ReadEndpoint(Inspect());
            }
            Evidence("private endpoint prepared",new{mode,authoredRuleFieldsUnchanged=true,explicitFade=mode=="warm"?2f:(float?)null,sourcePauseInvoked=mode=="warm"});
        });
        if(mode=="warm")
        {
            Step("wait actual render reaches midfade",done:()=>_sim!.WorldDriverView.ScenarioLifecycle83.Overlay.Remaining is >0f and <2f);
            Step("ordinary actual midfade save and same-process load",()=>
            {
                var words=_sim!.WorldDriverView.ScenarioLifecycle83.Overlay.CaptureWords();
                _browserSaveOverride=input;try{Require("ordinary midfade save accepted",SaveShellSession(),_shellMessage);}finally{_browserSaveOverride=null;}
                inputHash=Hash(input);ReadSavedWords();
                Require("savefile matches actual view all nine words",words.SequenceEqual(savedWords!));
                RestoreOrdinaryMidfade();ReadEndpoint(Inspect());
            });
        }
        Step("record actual paused source and native clocks",()=>
        {
            Require("restored shell is paused",_shellState==ShellStateKind.Paused);
            var state=Inspect();pausedClock=_clock;pausedSourceClock=state.GetProperty("clockAfter").GetDouble();pausedNativeFrame=_nativeSession!.FrameCount.Value;
            pausedRemaining=savedView!.ScenarioLifecycle83.Overlay.Remaining;
            Require("restored actual midfade remains active",pausedRemaining>0f&&pausedRemaining<2f);
        });
        Step("wait paused actual graphics progresses",done:()=>savedView!.ScenarioLifecycle83.Overlay.Remaining<pausedRemaining);
        Step("verify independent paused graphics progression",()=>
        {
            var state=Inspect();ReadEndpoint(state);
            Require("paused source and simulation clocks exact",_clock==pausedClock&&state.GetProperty("clockAfter").GetDouble()==pausedSourceClock);
            Require("paused native physics frame unchanged",_nativeSession!.FrameCount.Value==pausedNativeFrame);
            Require("actual UI fade progressed during pause",savedView!.ScenarioLifecycle83.Overlay.Remaining<pausedRemaining&&!savedView.ScenarioCloseRequested83);
            Evidence("paused actual render",new{pausedClock,pausedSourceClock,pausedNativeFrame,remainingBefore=pausedRemaining,remainingAfter=savedView.ScenarioLifecycle83.Overlay.Remaining});
        });
        Step("wait paused actual fade reaches opaque endpoint",done:()=>savedView!.ScenarioLifecycle83.Overlay.Remaining==0f);
        Step("verify original rendered overlay endpoint",()=>
        {
            Require("actual HUD has opaque black target",savedView!.ScenarioLifecycle83.Overlay is{Remaining:0f,Alpha:1f,Red:0f,Green:0f,Blue:0f,NativePaintVisible:true});
            Require("graphics alone does not consume source timer",!savedView.ScenarioCloseRequested83&&_clock==pausedClock&&Inspect().GetProperty("clockAfter").GetDouble()==pausedSourceClock);
        });
        capture("lifecycle83-"+mode+"-paused-source-fade");
        Step("arm post-owner close observation and resume ordinary clock",()=>
        {
            scenarioLifecycleAcceptanceCloseObserver83=()=>
            {
                observedClose=true;
                var page=savedHost!.ScenarioLifecycle83State??throw new InvalidDataException("No committed source close page.");
                var effect=page.Effects.LastOrDefault(e=>e.Kind=="quit"&&e.RouterSequence==routerSequence)
                    ??throw new InvalidDataException("No genuine due original source Quit.");
                Require("actual world alive at close acceptance",ReferenceEquals(_sim,savedWorld)&&ReferenceEquals(_gslHost,savedHost)&&savedView!.Present&&_nativeSession is{Suspended:false});
                Require("accepted close and local ACK share actual owner",savedView!.ScenarioCloseRequested83&&savedView.ScenarioCloseRequests83==1&&savedHost.ScenarioLifecycle83Applied==effect.Seq);
                Require("actual permission receiver accepted close",scenarioQuitResult83==NativeSourceScenarioQuitResult83.CloseRequested);
                Require("ordinary source clock owns due Quit",effect.RouterSequence==routerSequence&&effect.SourceClock>=sourceDue&&page.Clock>=sourceDue&&effect.NativeWorldIdentity==savedWorld!.SourceTrackGraph!.WorldIdentity&&effect.NativeBaseHandled==false);
                string beforeHash=Hash(input);bool saved;
                _browserSaveOverride=input;try{saved=SaveShellSession();}finally{_browserSaveOverride=null;}
                Require("close-pending ordinary save refuses",!saved,_shellMessage);
                Require("refused close-pending save preserves existing bytes",Hash(input)==beforeHash&&beforeHash==inputHash);
                Evidence("genuine owner close accepted before safe Shell transition",new{routerSequence,sourceDue,effectSourceClock=effect.SourceClock,sourceClock=page.Clock,quitEffectSequence=effect.Seq,
                    localApplied=savedHost.ScenarioLifecycle83Applied,lastSourceCommittedAck=page.EffectAck,closeRequests=savedView.ScenarioCloseRequests83,
                    present=savedView.Present,worldAlive=true,saveAccepted=saved,saveHash=Hash(input),words=savedView.ScenarioLifecycle83.Overlay.CaptureWords()});
            };
            ResumeShell("ordinary clock dispatches original delayed Quit");
        });
        Step("wait real safe Shell menu transition",done:()=>_shellState==ShellStateKind.MainMenu,max:4800);
        Step("verify retired world and once-only close",()=>
        {
            Require("post-owner close observer ran",observedClose);
            Require("safe Shell retired actual world",_sim is null&&_scene is null&&_nativeSession is null&&_gslHost is null);
            Require("exactly one retained old view close",savedView!.ScenarioCloseRequested83&&savedView.ScenarioCloseRequests83==1);
            Require("midfade input still unchanged after menu",Hash(input)==inputHash);
            Evidence("safe Shell menu boundary",new{state=_shellState.ToString(),observedClose,oldViewCloseRequests=savedView.ScenarioCloseRequests83,liveWorld=_sim is not null,liveHost=_gslHost is not null,inputSha256=Hash(input)});
        });
        capture("lifecycle83-"+mode+"-same-window-menu");
        Step("same Game window handles original Routes action",()=>ShellSyntheticClick("main-routes"));
        Step("wait same Game window Routes",done:()=>_shellState==ShellStateKind.Routes);
        Step("verify process remained interactive after session close",()=>
        {
            Require("same window still dispatches menu action",_shellState==ShellStateKind.Routes&&_sim is null);
            Evidence("same-window interactive Routes",new{state=_shellState.ToString(),sessionCloseWasNotProcessQuit=true,inputSha256=Hash(input)});
        });
    }

    private static JsonElement ScenarioLifecycleCheckpointData83(JsonElement checkpoint,string key)
    {
        var nodes=checkpoint.GetProperty("nodes");
        var rows=nodes.EnumerateArray().Where(n=>n.TryGetProperty("hostKey",out var k)&&k.ValueKind==JsonValueKind.String&&k.GetString()==key).ToArray();
        if(rows.Length!=1)throw new InvalidDataException("Expected one saved lifecycle root: "+key);
        return nodes[rows[0].GetProperty("fields").GetProperty("data").GetProperty("ref").GetInt32()];
    }
    private static JsonElement ScenarioLifecycleCheckpointItem83(JsonElement dictionary,string key)
    {
        var rows=dictionary.GetProperty("items").EnumerateArray().Where(r=>r[0].ValueKind==JsonValueKind.String&&r[0].GetString()==key).ToArray();
        if(rows.Length!=1)throw new InvalidDataException("Expected one saved lifecycle field: "+key);
        return rows[0][1];
    }
    private static JsonElement ScenarioLifecycleCheckpointDiagnostic83(JsonElement checkpoint,string key)
        =>ScenarioLifecycleCheckpointItem83(ScenarioLifecycleCheckpointData83(checkpoint,"diagnostic-scenario-endpoint83"),key);
    private static (ulong Applied,uint[] Words) ScenarioLifecycleCheckpointWords83(JsonElement checkpoint)
    {
        var nodes=checkpoint.GetProperty("nodes");
        var data=ScenarioLifecycleCheckpointData83(checkpoint,"source-scenario-lifecycle83");
        var native=nodes[ScenarioLifecycleCheckpointItem83(data,"nativeOverlay").GetProperty("ref").GetInt32()];
        ulong applied=ScenarioLifecycleCheckpointItem83(native,"appliedSequence").GetUInt64();
        var words=nodes[ScenarioLifecycleCheckpointItem83(native,"words").GetProperty("ref").GetInt32()].GetProperty("items").EnumerateArray().Select(w=>w.GetUInt32()).ToArray();
        return(applied,words);
    }
}
