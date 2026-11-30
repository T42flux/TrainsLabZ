using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Actual Window leaf-consumer gate using unchanged source Tutorial2 rule
    // properties. Whole selected Tutorial2 progression belongs to its own gate.
    private void BuildTutorialFlash111Scenario()
    {
        const string tutorial="61119-100002",profile="447264-100021";
        string directory=_options.StateDir??throw new InvalidDataException("Tutorial flash gate needs isolated state.");
        Directory.CreateDirectory(directory);
        var properties=new Dictionary<int,(string Class,JsonElement Properties)>();
        long paints=0;double started=0,pausedClock=0;ulong pausedFrame=0;int pausedShellFrame=0,observed=0;
        SourceTutorialFlash111.State? held=null;
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=6000)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        void Write(string name,object value)=>File.WriteAllText(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,new JsonSerializerOptions{WriteIndented=true}));
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        void Apply(int index)
        {
            var rule=properties[index];paints=_tutorialFlashPaints111;
            var result=ApplyCompiledPresentation83(new(tutorial,index,rule.Class,"$void@"+rule.Class+"::Pause(bool)",rule.Properties,CompiledSessionEffectKind83.Flash));
            Check("source flash rule"+index+" completes immediately while actual effect owns duration",result.Applied&&result.WaitSeconds==0&&result.AwaitCheckpoint is null&&
                _tutorialFlash111.Operation is{SessionId:tutorial} active&&active.RuleIndex==index);
            Write("tutorial-flash-rule"+index+"-started",_tutorialFlash111.Capture());started=_clock;
        }
        void Visible(int index,string target)
        {
            Step("wait actual painted source flash"+index,done:()=>
            {
                Require(_nativeSession is{Suspended:false},"Actual Window native world suspended.");
                Require(_clock-started<4,"Source flash never painted its actual target: "+target);
                if(_tutorialFlashPaints111<=paints||!_tutorialFlash111.PaintVisible)return false;
                PauseShell("hold actual tutorial flash target for capture");
                Check("source flash"+index+" paints actual target",_tutorialFlashDrawnTarget111==target,_tutorialFlashDrawnTarget111);
                Write("tutorial-flash-rule"+index+"-visible",new{state=_tutorialFlash111.Capture(),target=_tutorialFlashDrawnTarget111,paints=_tutorialFlashPaints111,
                    nativeFrame=_nativeSession!.FrameCount.Value,clock=_clock});return true;
            });
            Capture("tutorial-flash111-rule"+index);
        }
        void Finish(int index)
        {
            Step("resume actual source flash"+index,()=>ResumeShell("continue source flash timer"));
            Step("wait actual source duration expiration"+index,done:()=>
            {
                Require(_clock-started<(index==20?25:5),"Original flash duration failed to retire.");
                if(_tutorialFlash111.Active)return false;
                PauseShell("source flash duration ended");
                Check("source flash"+index+" naturally retires and restores normal draw",!_tutorialFlash111.PaintVisible);
                Write("tutorial-flash-rule"+index+"-ended",_tutorialFlash111.Capture());return true;
            });
        }
        Step("load real selected source world for Tutorial2 Window leaf gate",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            using var source=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,"local","catalog","m5","compiled-sessions.json")));
            var session=source.RootElement.GetProperty("sessions").EnumerateArray().Single(s=>s.GetProperty("sessionId").GetString()==tutorial);
            foreach(int index in new[]{20,67,69,71})
            {
                var rule=session.GetProperty("rules").EnumerateArray().Single(r=>r.GetProperty("ruleIndex").GetInt32()==index);
                properties[index]=(rule.GetProperty("scriptClass").GetString()!,rule.GetProperty("properties").Clone());
            }
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==profile));
        });
        Step("wait actual selected profile DriverSetup",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{}runtime||!runtime.Sessions.TryGetValue(profile,out var session))return false;
            var setup=session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule");return setup.State==CompiledSessionRuleState83.Ended;
        });
        Step("apply actual Tutorial2 speed/time panel rule20",()=>
        {
            PauseShell("source tutorial flash setup");Apply(20);ResumeShell("source panel flash");
        });
        Visible(20,"panel-speed-time-display");
        Step("full ordinary Window save and typed flash adoption while visible",()=>
        {
            _browserSaveOverride=Path.Combine(directory,"tutorial-flash-save.json");
            Require(SaveShellSession(),_shellMessage);held=_tutorialFlash111.Capture();
            var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var full=InProcessCheckpoint83.ReadVerifiedDocument(doc.VmStatics!);
            Check("actual full Window checkpoint includes source flash owner",full.Sections["presentation"].State.TryGetProperty("TutorialFlash",out var flash)&&
                flash.Deserialize<SourceTutorialFlash111.State>()==held);
            _runaroundRestoreAdopted93=()=>{observed++;Check("actual Window adoption retains exact flash phase duration and target",_tutorialFlash111.Capture()==held);};
            var previous=_sim;LoadShellSession();
            Require(_lastShellRestoreSucceeded83&&!ReferenceEquals(previous,_sim),"Real full Window flash restore refused: "+_shellMessage);
            Check("real Window adoption observer runs exactly once",observed==1);
            pausedClock=_clock;pausedFrame=_nativeSession!.FrameCount.Value;pausedShellFrame=_shellFrame;
        });
        Step("legitimate paused service holds exact source flash",done:()=>_shellFrame-pausedShellFrame>=12);
        Step("check paused flash phase and native clock",()=>Check("paused actual Window freezes native frames clock and source flash",_clock==pausedClock&&
            _nativeSession!.FrameCount.Value==pausedFrame&&_tutorialFlash111.Capture()==held));
        Finish(20);
        foreach(var row in new[]{(67,"hud-view-1"),(69,"hud-view-3"),(71,"hud-help")})
        {
            int index=row.Item1;string target=row.Item2;
            Step("show actual source control and apply rule"+index,()=>
            {
                if(index is 67 or 69){if(!_driverCameraOpen)ShellSyntheticClick("hud-camera");}
                else if(_driverCameraOpen)ShellSyntheticClick("hud-camera");
                Apply(index);ResumeShell("source icon flash");
            });
            Visible(index,target);Finish(index);
        }
        Step("record actual full Window flash leaf scope",()=>Write("tutorial-flash111-result",new{actualSourceRules=new[]{20,67,69,71},
            presentationBound=ReferenceEquals(_compiledPresentationHost83,_gslHost),paints=_tutorialFlashPaints111,final=_tutorialFlash111.Capture(),
            qualification="Actual Window/render/typed checkpoint consumer for unchanged Tutorial2 source leaves. Source opcode oracle and exact target/duration bindings; whole selected Tutorial2 progression and original raster/native timer packet identity are separate."}));
    }
}
