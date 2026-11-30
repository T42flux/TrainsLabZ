using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record MessagesReceipt78(string SaveSha256,NativeDriverMessageHistory.Snapshot History);
    private void BuildSourceMessages78Scenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> test)=>Step("assert "+name,()=>RecordShellCheck(name,test(),SourceMessagesText78));
        string metadata=Path.Combine(_options.StateDir??".","source-messages78.json");MessagesReceipt78? receipt=null;
        Step("load actual source Messages world",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId=="447264-100021")));
        Step("wait for actual source Messages world",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("wait original Messages world DriverSetup",done:()=>
        {
            using var state=JsonDocument.Parse(_gslHost!.CaptureSessionRuntime());
            var rows=state.RootElement.GetProperty("ruleStates").EnumerateArray().Where(r=>r.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
            return rows.Length==1&&(rows[0].GetProperty("fields").GetProperty("stateFlags").GetInt32()&2)!=0;
        });
        Step("pause actual source Messages world",()=>PauseShell("source Messages acceptance"));
        if(cold)
        {
            Step("fresh process restores ordinary message history",()=>
            {
                receipt=JsonSerializer.Deserialize<MessagesReceipt78>(File.ReadAllText(metadata))??throw new InvalidDataException("Missing message receipt.");
                if(Hash()!=receipt.SaveSha256)throw new InvalidDataException("Message save differs.");LoadShellSession();
            });
            Check("fresh message history retains all original UTF8 bytes and notification count",()=>
                _sim!.DriverMessageEvents.History.Lines==receipt!.History.Lines&&_sim.DriverMessageEvents.History.Capture().Utf8.SequenceEqual(receipt.History.Utf8));
        }
        else
        {
            Step("declare 25 actual notification inputs",()=>
            {
                _sim!.DriverMessageEvents.History.Restore(new(0,[]));_playerMessages.Clear();
                for(int i=1;i<=25;i++)PlayerMessage("Notification "+i.ToString("00"));
            });
            Check("source Messages renderer reads actual twenty-notification history",()=>SourceMessagesText78==
                string.Concat(Enumerable.Range(6,20).Reverse().Select(i=>"Notification "+i.ToString("00")+"\n"))&&_sim!.DriverMessageEvents.History.Lines==20);
            Step("repeated notifications stay distinct in original history",()=>{PlayerMessage("Repeated notification");PlayerMessage("Repeated notification");});
            Check("banner deduplication does not erase native message notifications",()=>SourceMessagesText78.StartsWith("Repeated notification\nRepeated notification\n",StringComparison.Ordinal)&&_sim!.DriverMessageEvents.History.Lines==20);
        }
        Step("open Messages through actual tools menu",()=>
        {
            LayoutShellControls();ShellSyntheticClick("hud-tools");LayoutShellControls();
            if(!ActivateToolbarEntry("Show message window"))throw new InvalidDataException("Original message action was not available.");
        });
        Check("ordinary Messages window owns its original rectangle and is nonmodal",()=>
        {
            LayoutShellControls();var bounds=MessageWindowBounds(ShellUiW,ShellUiH);
            return SourceMessagesVisible78&&_shellControls.Any(c=>c.Id=="source-messages78")&&
                bounds==(69*DriverDp,ShellUiH-148*DriverDp,496*DriverDp,64*DriverDp)&&!DriverUiOwnsInput;
        });
        Step("capture actual message history",()=>CaptureUiReference74(cold?"messages78-cold":"messages78-history"));
        if(!cold)
        {
            Step("capture exact original reference sentence with explicit notification input",()=>
            {
                var old=_sim!.DriverMessageEvents.History.Capture();
                _sim.DriverMessageEvents.History.Restore(new(0,[]));PlayerMessage("Releasing handbrake on Consist 0");
                CaptureUiReference74("messages78-reference");_sim.DriverMessageEvents.History.Restore(old);
            });
            Step("ordinary save preserves source message history",()=>
            {
                var expected=_sim!.DriverMessageEvents.History.Capture();SelectDriverCamera("Chase view");
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                var saved=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                var history=saved.Native!.World.DriverMessageHistory!;
                RecordShellCheck("ordinary saved message history matches actual source bytes",history.Lines==expected.Lines&&history.Utf8.SequenceEqual(expected.Utf8),null);
                receipt=new(Hash(),history);File.WriteAllText(metadata,JsonSerializer.Serialize(receipt));
            });
        }
        else Check("cold message display does not rewrite input save",()=>Hash()==receipt!.SaveSha256);
        Check("Messages integration retains strict native script services",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
        string Hash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
    }
}
