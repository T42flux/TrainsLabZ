using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record QueueGestureReceipt78(string Driver,string Vehicle,string[] Properties,string SaveSha256);
    private void BuildQueueGestures78Scenario(bool cold)
    {
        Directory.CreateDirectory(_options.StateDir??".");
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        DriverAssignment? actor=null;QueueGestureReceipt78? receipt=null;string[] before=[];
        ShellStateKind beforeEscape=default;
        double beforeInsertionClock=0;
        string metadata=Path.Combine(_options.StateDir??".","queue-gestures78.json");
        string[] Props()=>actor!.Commands.Select(c=>JsonSerializer.Serialize(c.Properties)).ToArray();
        static double[] WaitDurations(IEnumerable<string> rows)=>rows.Select(row=>
        {using var doc=JsonDocument.Parse(row);return doc.RootElement.GetProperty("timeToWait").GetDouble();}).ToArray();
        void Check(string name,Func<bool> test)=>Step("assert "+name,()=>RecordShellCheck(name,test(),
            JsonSerializer.Serialize(new{commands=actor?.Commands.Count,notice=_driverNotice,drag=_commandDragDriver78?.IdentityKey})));
        Vector2 Centre(string id){LayoutShellControls();var c=_shellControls.Single(c=>c.Id==id);return new(c.X+c.W/2,c.Y+c.H/2);}
        void Pointer(Vector2 p,bool press,bool held){_uiFixturePointer=p;_uiFixtureDown=held;HandleUiPointer(p,press,held);}
        void ReleaseFixture(){_uiFixturePointer=null;_uiFixtureDown=null;}
        void TapMenu(string label)=>Step("click actual command "+label,()=>
        {
            LayoutShellControls();var row=_shellControls.Single(c=>(c.Id.StartsWith("cmd-menu-",StringComparison.Ordinal)||c.Id.StartsWith("cmd-sub-",StringComparison.Ordinal))&&c.Text.Trim().TrimEnd('>').Trim()==label);
            var p=new Vector2(row.X+row.W/2,row.Y+row.H/2);Pointer(p,true,true);Pointer(p,false,false);ReleaseFixture();
        });
        void AddWait(int marker,int choice,int expected)
        {
            Step("ordinary source insertion marker "+marker,()=>
            {
                beforeInsertionClock=_clock;
                var p=Centre(marker==actor!.Commands.Count?"hud-queue":"hud-queue-marker-"+marker);
                Pointer(p,true,true);Pointer(p,false,false);ReleaseFixture();
            });
            TapMenu("Wait for");
            Step("choose original Wait "+choice,()=>
            {
                var p=Centre("cmd-sub-1-"+choice);Pointer(p,true,true);Pointer(p,false,false);ReleaseFixture();
            });
            Step("deliver original insertion handler on ordinary paused context update",
                done:()=>actor!.Commands.Count==expected||_gslHost is not{Available:true});
            Step("freeze original insertion result",()=>
            {
                PauseShell("queue gesture acceptance");
                // The original empty-queue observer starts its first command.
                // Stop through the real consumer before taking a properties
                // baseline; Wait.EndExecute legitimately changes remaining time.
                if(!_gslHost!.SetDriverRunning(actor!,false,out string? error))throw new InvalidDataException(error);
            });
            Check("marker inserts actual source command at requested cursor with frozen world "+marker,()=>actor!.Commands.Count==expected&&_commandDragDriver78 is null&&_shellState==ShellStateKind.Paused&&_clock==beforeInsertionClock);
        }
        Step("load actual queue gesture world",()=>BeginShellLoad(_shellMenu!.Sessions("british-midlands").Single(s=>s.AuthoredProfileId=="447264-100011")));
        Step("wait queue gesture world",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("wait original queue DriverSetup",done:()=>
        {
            using var state=JsonDocument.Parse(_gslHost!.CaptureSessionRuntime());
            var rows=state.RootElement.GetProperty("ruleStates").EnumerateArray().Where(r=>r.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
            return rows.Length==1&&(rows[0].GetProperty("fields").GetProperty("stateFlags").GetInt32()&2)!=0;
        });
        Step("pause actual queue gesture world",()=>PauseShell("queue gesture acceptance"));
        if(cold)
        {
            Step("fresh restore actual queue gesture save",()=>
            {
                receipt=JsonSerializer.Deserialize<QueueGestureReceipt78>(File.ReadAllText(metadata))??throw new InvalidDataException("Missing queue receipt.");
                if(Hash()!=receipt.SaveSha256)throw new InvalidDataException("Queue input save changed.");
                LoadShellSession();actor=_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==receipt.Driver);
                var train=_sim.Trains.Single(t=>ReferenceEquals(t.Driver,actor));SelectActiveTrain(train.ConsistIndex,receipt.Vehicle);
            });
            Check("cold gesture queue retains exact properties/order on original canonical actor",()=>actor is{SourceVmOwned:true}&&Props().SequenceEqual(receipt!.Properties));
            Check("cold gesture restore cancels all transient drag and menu owners",()=>_commandDragDriver78 is null&&!_driverCommandMenuOpen);
            Step("capture actual restored command queue",()=>CaptureUiReference74("queue78-cold"));
            Check("cold gesture display keeps saved bytes unchanged",()=>Hash()==receipt!.SaveSha256);
        }
        else
        {
            Step("choose original assigned queue owner",()=>
            {
                var train=_sim!.Trains.First(t=>!t.Consumed&&t.Driver is{SourceVmOwned:true}&&t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0));actor=train.Driver;
                SelectActiveTrain(train.ConsistIndex,actor!.VehicleKey);
                if(!_gslHost!.ClearDriverQueue(actor,out string? error))throw new InvalidDataException(error);
                if(!_gslHost.SetDriverRunning(actor,false,out error))throw new InvalidDataException(error);
            });
            AddWait(0,0,1);AddWait(1,1,2);AddWait(2,2,3);
            Step("capture real populated source queue",()=>{before=Props();CaptureUiReference74("queue78-populated");});
            Check("source fixture owns three distinct actual compiled command properties",()=>before.Length==3&&before.Distinct().Count()==3);
            Step("drag original first command to terminal insertion marker",()=>
            {
                var flashes=_commandMarkerFlashes78.ToArray();
                var from=Centre("hud-queue-command-0");Pointer(from,true,true);
                RecordShellCheck("actual icon press captures the source entry without marker feedback",ReferenceEquals(_commandDragDriver78,actor)&&
                    _commandMarkerFlashes78.SequenceEqual(flashes),null);
                var to=Centre("hud-queue");Pointer(to,false,true);Pointer(to,false,false);ReleaseFixture();
            });
            // Original Wait.GetProperties recomputes timeToWaitActual from
            // World.GetTimeElapsed, even after EndExecute. That mutable value
            // cannot be treated as a command identity. The authored durations
            // must retain their exact order; VM identity/serial is checked by
            // the independent source queue contract execution.
            Check("ordinary source gesture preserves exact authored Wait order",()=>WaitDurations(Props()).SequenceEqual(WaitDurations(new[]{before[1],before[2],before[0]}))&&_commandDragDriver78 is null);
            Step("capture source reordered queue",()=>CaptureUiReference74("queue78-reordered"));
            Step("cancel actual captured command drag with Escape",()=>
            {
                before=Props();beforeEscape=_shellState;var p=Centre("hud-queue-command-0");Pointer(p,true,true);
                RecordShellCheck("Escape fixture owns an actual source drag",ReferenceEquals(_commandDragDriver78,actor),null);
                ShellHandleEscape();ReleaseFixture();
            });
            Check("Escape cancels source capture without deleting command or resuming",()=>_commandDragDriver78 is null&&Props().SequenceEqual(before)&&_shellState==beforeEscape);
            Step("close actual source owner during captured command drag",()=>
            {
                var p=Centre("hud-queue-command-0");Pointer(p,true,true);
                RecordShellCheck("close fixture owns an actual source drag",ReferenceEquals(_commandDragDriver78,actor),null);
                CloseDriverCommandMenu();ReleaseFixture();
            });
            Check("source owner close cancels capture without deleting command",()=>_commandDragDriver78 is null&&Props().SequenceEqual(before)&&_shellState==beforeEscape);
            Step("release captured command outside the order bar",()=>
            {var p=Centre("hud-queue-command-2");Pointer(p,true,true);p=new(ShellUiW*.5f,ShellUiH*.5f);Pointer(p,false,true);Pointer(p,false,false);ReleaseFixture();});
            Check("source drop outside deletes only captured original queue entry",()=>Props().SequenceEqual(before.Take(2))&&_commandDragDriver78 is null);
            Step("retain actual queue before middle insertion",()=>before=Props());AddWait(1,3,3);
            Check("middle insertion preserves both surrounding source entries",()=>Props()[0]==before[0]&&Props()[2]==before[1]&&Props()[1]!=before[0]&&Props()[1]!=before[1]);
            Step("ordinary save of actual gesture queue",()=>
            {
                SelectDriverCamera("Chase view");if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                receipt=new(actor!.IdentityKey,actor.VehicleKey!,Props(),Hash());File.WriteAllText(metadata,JsonSerializer.Serialize(receipt));
            });
        }
        Check("actual queue gestures retain strict source runtime",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
        string Hash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
    }
}
