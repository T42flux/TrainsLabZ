using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Test-only observation of the untouched original Shunt/David schedule.
    // No train commands, queue edits, score writes, pose or speed fixtures.
    private void BuildSessionMilestone132Scenario(bool cold)
    {
        const string profile="447264-100006";
        string directory=_options.StateDir??throw new InvalidDataException("Isolated state required.");
        string save=Path.GetFullPath(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_SAVE83")??throw new InvalidDataException("Explicit isolated save required."));
        Directory.CreateDirectory(directory);
        var options=new JsonSerializerOptions{WriteIndented=true,MaxDepth=256};
        string driverKey="",vehicle="";uint actor=0,manager=0,packetDue=0,rawDelay=0;double due=0,started=0;
        int adoptions=0,heldFrame=0;ulong heldNative=0;NativeTrackCoordinate initial=default;
        JsonElement[] authored=[];JsonElement? adopted=null;int minimumCount=10;bool quiet=false;
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        TrainVehicle Car()=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==vehicle);
        CompiledSessionInstance83 Session()=>_gslHost!.DirectSessionRuntime83!.Sessions[profile];
        ulong Frame()=>_nativeSession!.FrameCount.Value;
        JsonElement Json(object value)=>JsonSerializer.SerializeToElement(value,options);
        string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        void Check(string name,bool ok,string? detail=null){if(!quiet)RecordShellCheck(name,ok,detail);Require(ok,name+": "+detail);}
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=24000)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Write(string name,object value)=>File.WriteAllText(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,options));
        string Host()=>_gslHost!.SaveStatics()??throw new InvalidDataException("Full Window SaveStatics refused.");
        JsonElement Contract(string host)=>Json(new{clock=_clock,drivers=_sim!.NativeDrivers.Drivers.ToArray(),
            native=_nativeSession!.CaptureContinuation(_scene!.Assets.NativeVehicleInitialInputs!.Sha256),host=InProcessCheckpoint83.ReadVerifiedDocument(host)});
        string Canon(JsonElement value)
        {
            using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))Put(writer,value);
            return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
        }
        void Put(Utf8JsonWriter writer,JsonElement value)
        {
            if(value.ValueKind==JsonValueKind.Object){writer.WriteStartObject();foreach(var p in value.EnumerateObject().OrderBy(p=>p.Name,StringComparer.Ordinal)){writer.WritePropertyName(p.Name);Put(writer,p.Value);}writer.WriteEndObject();}
            else if(value.ValueKind==JsonValueKind.Array){writer.WriteStartArray();foreach(var child in value.EnumerateArray())Put(writer,child);writer.WriteEndArray();}
            else value.WriteTo(writer);
        }
        void Full(string host)
        {
            string[] names=["achievements","ai","commands","crossings","driver-players","driver-setup","host-junctions","host-output","host-runtime","host-timeline","industries","legacy-lifecycle","misc-tools","native-track-graph","portals","presentation","request-lifecycle","rules","session-conditions","session-domain","sessions","signal-query","signals","train-schedules","triggers","vehicle-details","vehicle-pfx"];
            var doc=InProcessCheckpoint83.ReadVerifiedDocument(host);
            Check("exact full27 selected-session owners",doc.Sections.Keys.Order().SequenceEqual(names.Order()));
            Check("actual selected Shunt Window and native owners",_scene is not null&&_renderer is not null&&_audio is not null&&_nativeSession is{Suspended:false}&&
                ReferenceEquals(_compiledPresentationHost83,_gslHost)&&_gslHost!.CurrentSession is{Id:profile,Active:true,LifecycleStarted:true});
        }
        JsonElement Command(DriverCommandState c)=>Json(new{kuid=c.Kuid,properties=c.Properties});
        void Suffix()
        {
            int count=Driver().Commands.Count;
            Check("original source queue only consumes its exact suffix",count<=minimumCount&&count>0&&
                Driver().Commands.Select(Command).Select(Canon).SequenceEqual(authored.Skip(authored.Length-count).Select(Canon)));
            minimumCount=count;
            Check("source actor vehicle and nonrepeat remain unchanged",Driver().NativeScriptIdentity==actor&&Driver().VehicleKey==vehicle&&!Driver().Repeat);
        }
        JsonElement Timer()
        {
            var timers=(IDictionary)_gslHost!.GetType().GetField("directWaitTimers96",flags)!.GetValue(_gslHost)!;
            Require(timers.Contains(driverKey),"Actual native Wait timer absent; deadline-only fallback is not accepted.");
            return Json(timers[driverKey]!);
        }
        bool Match(NativePostedMessages.Message p)=>p.Source==manager&&p.Destination==manager&&p.Major=="WaitForCustomCommand"&&p.Minor=="Finished"&&p.RawDelay==rawDelay&&p.TimeWord==packetDue;
        int PacketCount()
        {
            var router=_sim!.SourcePostedRouter!.Capture();
            return router.Ready.Concat(router.Delayed).Count(Match)+router.Pending.Count(d=>Match(d.Message))+
                (router.Compiled is{}typed?typed.Ready.Concat(typed.Delayed).Select(CompiledEventRuntime83.ToMessage).Count(Match):0);
        }
        void Pending()
        {
            Suffix();var timer=Timer();
            Check("real source Wait20 retains undelivered native timer",Driver().Running&&Driver().Refusal is null&&Driver().Commands.Count==9&&
                Driver().Commands[0].Kuid=="-3:10090"&&Driver().WaitUntil==due&&timer.GetProperty("Delivered").ValueKind==JsonValueKind.Null&&
                timer.GetProperty("Manager").GetUInt32()==manager&&timer.GetProperty("DriverIdentity").GetUInt32()==actor&&
                timer.GetProperty("RawDelay").GetUInt32()==rawDelay&&timer.GetProperty("Due").GetUInt32()==packetDue);
            Check("exact one original20s packet pending before native deadline",rawDelay==NativeMessageDelay83.Milliseconds(20)&&PacketCount()==1&&_sim!.SourcePostedRouter!.Posted.ClockWord<packetDue);
        }
        Step("load original Shunt unchanged",()=>
        {
            Require(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_FAST83")!="1","Ordinary wall cadence required.");
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            using var catalogue=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,"local/catalog/m5/compiled-sessions.json")));
            var source=catalogue.RootElement.GetProperty("sessions").EnumerateArray().Single(s=>s.GetProperty("sessionId").GetString()==profile);
            var setup=source.GetProperty("rules").EnumerateArray().Single(r=>r.GetProperty("scriptClass").GetString()=="DriverSetupRule");
            var david=setup.GetProperty("properties").GetProperty("drivers").EnumerateObject().Single(p=>p.Value.GetProperty("name").GetString()=="David").Value;
            authored=david.GetProperty("driver-commands").EnumerateObject().Where(p=>int.TryParse(p.Name,out _)).OrderBy(p=>int.Parse(p.Name)).Select(p=>Json(new{
                kuid=p.Value.GetProperty("command").GetProperty("kuid").GetString(),properties=p.Value.GetProperty("properties")})).ToArray();
            if(cold)
            {
                using var receipt=JsonDocument.Parse(File.ReadAllText(save+".receipt.json"));var r=receipt.RootElement;
                Check("fresh separate process and exact save contract assembly",r.GetProperty("process").GetInt32()!=Environment.ProcessId&&
                    r.GetProperty("saveSha256").GetString()==Sha(save)&&r.GetProperty("contractSha256").GetString()==Sha(save+".contract.json")&&
                    r.GetProperty("assemblySha256").GetString()==Sha(typeof(TrainzLabWindow).Assembly.Location));
                driverKey=r.GetProperty("driverKey").GetString()!;vehicle=r.GetProperty("vehicle").GetString()!;actor=r.GetProperty("actor").GetUInt32();
                manager=r.GetProperty("manager").GetUInt32();packetDue=r.GetProperty("packetDue").GetUInt32();rawDelay=r.GetProperty("rawDelay").GetUInt32();due=r.GetProperty("due").GetDouble();
                _browserPendingRestore=save;
                _runaroundRestoreAdopted93=()=>
                {
                    adoptions++;Require(_lastShellRestoreSucceeded83,"Full Window adoption refused: "+_shellMessage);
                    string host=Host();Full(host);adopted=Contract(host);
                    using var expected=JsonDocument.Parse(File.ReadAllText(save+".contract.json"));
                    Check("exact fresh full host sourceStatics requests AI native topology clock and driver order",Canon(expected.RootElement)==Canon(adopted.Value));
                    Write("adopted-contract",adopted.Value);Pending();heldFrame=_shellFrame;heldNative=Frame();
                };
            }
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==profile));
        });
        Step("wait actual authored crew or paused adoption",done:()=>
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:",StringComparison.Ordinal))throw new InvalidDataException(_shellMessage);
            return cold?_shellState==ShellStateKind.Paused&&_lastShellRestoreSucceeded83:
                _shellState==ShellStateKind.Driver&&_sim?.NativeDrivers.Drivers.Any(d=>d.Name=="David"&&d.Running)==true;
        });
        if(!cold)
        {
            // Original Shunt QuickDrive has dspatinit=0 and help=1. Navigate
            // its real modals while paused rather than suppressing source UI.
            Step("pause original startup for ordinary modal navigation",()=>PauseShell("Shunt original startup modal navigation132"));
            Step("accept actual initial QuickDrive source help",done:()=>
            {
                if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
                LayoutShellControls();ShellSyntheticClick("quick-tip-accept");return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
            },max:30);
            Step("close original QuickDrive through its actual button",done:()=>
            {
                if(!_quickDriveOpen&&!_quickDriveMinimized)return true;
                LayoutShellControls();ShellSyntheticClick(_quickDriveMinimized?"quickdrive-restore":"quick-close");return !_quickDriveOpen&&!_quickDriveMinimized;
            },max:30);
            Step("accept help actually queued by QuickDrive close",done:()=>
            {
                if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
                LayoutShellControls();ShellSyntheticClick("quick-tip-accept");return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
            },max:30);
            Step("dismiss real source instructions through Escape",()=>{if(SessionBrowserOwnsInput83)ShellHandleEscape();});
            Step("accepted before natural original navigation",()=>
            {
                var david=_sim!.NativeDrivers.Drivers.Single(d=>d.Name=="David");driverKey=david.IdentityKey;vehicle=david.VehicleKey!;actor=david.NativeScriptIdentity!.Value;
                Check("source original David drives original SAR930",Car().Name=="SAR 930 Class 1"&&Driver().SourceVmOwned&&Driver().Commands.Count==10&&Driver().Commands[0].Kuid=="-3:10149");
                Suffix();initial=Car().SourceGeometry!.Coordinate;Write("before",Contract(Host()));started=_clock;ResumeShell("observe untouched David source schedule");
            });
            Step("observe natural first navigation consuming into original Wait20",done:()=>
            {
                Require(_nativeSession is{Suspended:false}&&Driver().Running&&Driver().Refusal is null&&_clock-started<240,"Original David navigation failed/refused or did not arrive within240s.");
                if(Driver().Commands.Count==10||Driver().Commands.Count==9&&Driver().WaitUntil is null)return false;
                PauseShell("hold genuine post-arrival original Wait20");
                var coordinate=Car().SourceGeometry!.Coordinate;
                Check("source locomotive physically travelled before checkpoint",coordinate.Edge!=initial.Edge||Math.Abs(coordinate.Distance-initial.Distance)>.1f);
                var ai=_gslHost!.EnsureCompiledAi()!.Capture();
                Check("actual first navigation request reached and released",ai.Instances.Any(i=>i.Request.DriverKey==driverKey&&i.State==CompiledAiState83.Released&&i.Failure==CompiledAiFailure83.None&&i.Request.TargetKey.Contains("trackmark",StringComparison.Ordinal)));
                var timer=Timer();manager=timer.GetProperty("Manager").GetUInt32();packetDue=timer.GetProperty("Due").GetUInt32();rawDelay=timer.GetProperty("RawDelay").GetUInt32();due=Driver().WaitUntil??throw new InvalidDataException("Wait deadline absent.");
                Pending();Write("in-milestone",Contract(Host()));return true;
            });
            Step("ordinary source modal dismissal for normal save",()=>{if(SessionBrowserOwnsInput83)ShellHandleEscape();});
            Step("open actual save naming dialog",()=>
            {
                _browserSaveOverride=save;Require(!File.Exists(save),"Fresh isolated save required.");LayoutShellControls();ShellSyntheticClick("pause-save");Require(_driverSaveNameOpen,"Ordinary save naming dialog absent.");
            });
            Step("accept real menu save preserving every participant",()=>
            {
                _driverSaveName="Shunt David genuine arrival Wait20 milestone132";ShellSyntheticClick("save-name-accept");Require(File.Exists(save)&&_shellMessage=="Session saved.","Normal save refused: "+_shellMessage);
                var doc=SnapshotStore.Load(save,out string error)??throw new InvalidDataException(error);Require(doc.Native is not null&&doc.VmStatics is not null,"Missing full native/host DTO.");
                Full(doc.VmStatics!);Pending();File.WriteAllText(save+".contract.json",JsonSerializer.Serialize(Contract(doc.VmStatics!),options));
                File.WriteAllText(save+".receipt.json",JsonSerializer.Serialize(new{process=Environment.ProcessId,driverKey,vehicle,actor,manager,packetDue,rawDelay,due,
                    saveSha256=Sha(save),contractSha256=Sha(save+".contract.json"),assemblySha256=Sha(typeof(TrainzLabWindow).Assembly.Location)},options));heldFrame=_shellFrame;heldNative=Frame();
            });
        }
        Step("hold legitimate paused boundary twelve UI frames",done:()=>_shellFrame-heldFrame>=12);
        Step("verify exact paused pending source continuation",()=>
        {
            if(cold)Check("fresh adoption observer once",adoptions==1&&adopted.HasValue);
            Check("paused native frame and deadline unchanged",Frame()==heldNative&&Driver().WaitUntil==due);Pending();started=_clock;ResumeShell("continue original native Wait20");
        });
        Step("consume original Finished packet and advance untouched queue",done:()=>
        {
            Require(_nativeSession is{Suspended:false}&&Driver().Running&&Driver().Refusal is null&&_clock-started<25,"Original Wait20 did not continue.");
            if(Driver().Commands.Count==9)
            {
                quiet=true;
                try
                {
                    // Native delivery and canonical head consumption are two
                    // real lifecycle boundaries, possibly on adjacent ticks.
                    var timer=Timer();
                    if(timer.GetProperty("Delivered").ValueKind==JsonValueKind.Null)Pending();
                    else Check("real delivery cannot precede original native deadline",_sim!.SourcePostedRouter!.Posted.ClockWord>=packetDue&&
                        timer.GetProperty("Due").GetUInt32()==packetDue&&timer.GetProperty("Manager").GetUInt32()==manager);
                }
                finally{quiet=false;}
                return false;
            }
            PauseShell("record original Wait20 consumption");Suffix();
            Check("no early Wait consumption",_sim!.SourcePostedRouter!.Posted.ClockWord>=packetDue&&Driver().Commands.Count<=8);
            Check("original Wait packet is gone without repost",PacketCount()==0&&Driver().WaitUntil is null);
            Write("after-milestone",Contract(Host()));started=_clock;ResumeShell("observe original source suffix without replay");return true;
        });
        Step("ordinary bounded continued source execution",done:()=>
        {
            Require(_nativeSession is{Suspended:false}&&Driver().Refusal is null,"Source continuation refused: "+Driver().Refusal);
            quiet=true;try{Suffix();Check("no original Wait packet replay",PacketCount()==0);}finally{quiet=false;}return _clock-started>=.5;
        });
        Step("record original authored-session milestone scope",()=>
        {
            PauseShell("finish original Shunt milestone132");
            Check("original session stays active no invented score or terminal",Session().State==CompiledSessionState83.Active);
            Write("result",new{cold,process=Environment.ProcessId,profile,driverKey,vehicle,actor,manager,due,packetDue,rawDelay,clock=_clock,frame=Frame(),remaining=Driver().Commands.Count,
                qualification="Original non-tutorial Shunt/David navigation -> post-arrival native Wait20 -> natural packet consumption and unchanged source queue suffix. No score100/whole Shunt completion, raster or audible parity claim."});
        });
    }
}
