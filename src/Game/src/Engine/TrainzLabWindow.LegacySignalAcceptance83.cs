using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // New/warm, separate-process cold, and explicit genuine historical input.
    // The ordinary source/native world owns every policy and identity.
    private void BuildLegacySignalAcceptance83(string mode,Action<string> capture)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck("legacy83 "+name,ok,detail);
        string directory=Path.Combine(_options.StateDir??throw new InvalidDataException("Legacy lamp acceptance needs isolated --state-dir."),"legacy-dwarf83");
        Directory.CreateDirectory(directory);
        string current=Path.Combine(directory,"current.json");
        string phase=mode;int expected=mode=="historical"?62:66;int expectedSchedules=mode=="historical"?181:189;
        NativeLegacySignalLightCatalog83? catalog=null;SessionSnapshotDoc? saved=null;
        string? inputHash=null,inputPath=null;uint resumedAt=0;
        var samples=new List<object>();
        static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void SaveEvidence(string name,object value)=>File.WriteAllText(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,new JsonSerializerOptions{WriteIndented=true}));
        string Key(NativeLegacySignalLightCatalog83.Instance instance)=>"route:"+instance.Records[0];
        GslSignalInfo Info(NativeLegacySignalLightCatalog83.Instance instance)=>_gslHost!.Signals.Single(s=>s.RecordIds.SequenceEqual(instance.Records));
        SignalLampDraw[] Draws(NativeLegacySignalLightCatalog83.Instance instance)
        {
            Matrix4 transform=_scene!.LightingPlacementTransform(instance.Placement);
            var points=instance.Lights.Select(p=>Vector3.TransformPosition(p.Position,transform)).ToArray();
            return _lampDraws.Where(d=>!d.Headlight&&points.Any(p=>(d.Center-p).Length<.00001f)).ToArray();
        }
        void Inspect(string label)
        {
            var host=_gslHost??throw new InvalidDataException("No canonical source host.");
            var native=_nativeSession??throw new InvalidDataException("No actual native session.");
            Check(label+" authoritative world",_sim is not null&&ReferenceEquals(native.World,_sim)&&native is{Suspended:false}&&_sim.NativeWorld is not null);
            Check(label+" source population",host.Signals.Count==expected,host.Signals.Count.ToString());
            Check(label+" alias schedules",native.SignalScheduleCount==expectedSchedules&&native.UnboundSignalRecords==0,native.SignalScheduleCount.ToString());
            Check(label+" no aspect render override",_lightingReviewStates is null);
            host.ReadNativeSignalSchedules();BuildLampDraws();
            var lighting=SceneLightingSystem.For(_scene!);
            if(expected==62)
            {
                Check(label+" historical excludes fallback peers",host.Signals.All(s=>!catalog!.Instances.Any(i=>s.RecordIds.Intersect(i.Records).Any())));
                Check(label+" historical draws no legacy lamps",lighting.LegacySignalLightsLastFrame83==0);
                return;
            }
            Check(label+" four physical and eight render aliases",catalog!.Instances.Count==4&&catalog.Instances.SelectMany(i=>i.Records).Distinct().Count()==8);
            int expectedDraws=0;
            foreach(var instance in catalog.Instances)
            {
                var info=Info(instance);var state=host.States[info.Index];
                Check(label+" exact aliases "+instance.RecordId,info.Kuid==instance.Kuid&&info.RecordIds.Count==2);
                bool read=_sim!.LegacySignalLighting83!.TryRead(info.RecordIds,state.NativeLampEnabled83,out var retained);
                Check(label+" direct enabled454 and actual policy "+instance.RecordId,read&&state.NativeLampEnabled83.HasValue&&retained.Policy<=2);
                if(!read)throw new InvalidDataException("Missing actual legacy lamp retained owner.");
                var aliases=native.SignalSchedules.Where(s=>instance.Records.Contains(s.RouteObjectId)).ToArray();
                Check(label+" canonical policy aliases "+instance.RecordId,aliases.Length==2&&aliases.All(s=>s.State.OwnerState==retained.Policy));
                var draws=Draws(instance);if(retained.Enabled)expectedDraws++;
                Check(label+" retained policy draw count "+instance.RecordId,draws.Length==(retained.Enabled?1:0));
                if(retained.Enabled)
                {
                    var point=instance.Lights.Single(p=>p.Policy==retained.Policy);var draw=draws.Single();
                    Matrix4 transform=_scene!.LightingPlacementTransform(instance.Placement);
                    Vector3 position=Vector3.TransformPosition(point.Position,transform);
                    Vector3 facing=Vector3.Normalize(Vector3.TransformNormal(point.Facing,transform));
                    Check(label+" exact attachment texture facing alpha state "+instance.RecordId,
                        draw.TexturePath==point.Texture&&(draw.Center-position).Length<.00001f&&draw.Facing is{}f&&(f-facing).Length<.00001f&&
                        draw.Color==Vector3.One&&draw.Size==.15f&&draw.Corona is{Growth:3,DistanceScale:30,MinimumDistance:.1f,MaximumDistance:600});
                    samples.Add(new{phase=label,instance.RecordId,instance.Kuid,records=instance.Records,policy=retained.Policy,enabled=retained.Enabled,
                        sourcePoint=point.Name,texture=point.Texture,textureSha256=Hash(point.Texture),
                        center=new[]{draw.Center.X,draw.Center.Y,draw.Center.Z},facing=new[]{facing.X,facing.Y,facing.Z},
                        targetRadius=draw.Size,coronaAlpha=draw.Corona?.Alpha,permissionReady=retained.PermissionReady,
                        boundary="Actual Scene packet/source-owner join; this is not original-device raster equivalence."});
                }
            }
            Check(label+" one draw per enabled physical owner",lighting.LegacySignalLightsLastFrame83==expectedDraws);
            Check(label+" source channel clean",host.Available&&host.VmErrors.Count==0&&host.NativeDriverCallsRefused==0,string.Join(";",host.VmErrors));
        }
        Step("load actual USA original source profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100002")));
        Step("wait for actual USA world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("freeze real source owner and read exact catalog",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;PauseShell("legacy dwarf actual-source acceptance");
            _lightingReviewStates=null;catalog=NativeLegacySignalLightCatalog83.LoadOptional(_scene!.Assets)??throw new InvalidDataException("Missing original legacy lighting sidecar.");
            if(mode!="warm")
            {
                inputPath=mode=="cold"?current:Environment.GetEnvironmentVariable("TRAINZLAB_LEGACY_DWARF_HISTORICAL_SAVE83");
                if(string.IsNullOrWhiteSpace(inputPath)||!File.Exists(inputPath))throw new InvalidDataException("Provide the exact retained "+mode+" ordinary save; no substitute is generated.");
                inputHash=Hash(inputPath);saved=SnapshotStore.Load(inputPath,out string error)??throw new InvalidDataException(error);
                using var checkpoint=JsonDocument.Parse(saved.VmStatics??throw new InvalidDataException("Save has no actual source checkpoint."));
                Check(mode+" genuine admission marker",checkpoint.RootElement.TryGetProperty("defaultSignalAdmission83",out _)==(mode=="cold"));
                var old=_sim;_browserSaveOverride=inputPath;try{LoadShellSession();}finally{_browserSaveOverride=null;}
                Check(mode+" ordinary world replacement",!ReferenceEquals(old,_sim),_shellMessage);
                if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                Check(mode+" exact retained schedule restore",saved.Native is not null&&JsonSerializer.Serialize(saved.Native.Signals)==JsonSerializer.Serialize(_nativeSession!.CaptureContinuation("").Signals));
                Check(mode+" source454 from saved canonical peer",CheckpointEnabledMatchesLegacy83(checkpoint.RootElement));
                Check(mode+" input save untouched",Hash(inputPath)==inputHash);
            }
            Inspect(mode+" initial");
        });
        if(mode=="warm")
        {
            foreach(int record in new[]{2048,2208,2212,2472})
            {
                NativeLegacySignalLightCatalog83.Instance? target=null;Vector3 point=default;float on=0,off=0;bool originalEnabled=false;
                Step("frame actual retained lamp "+record,()=>
                {
                    target=catalog!.Instances.Single(i=>i.RecordId==record);var info=Info(target);originalEnabled=_gslHost!.States[info.Index].NativeLampEnabled83!.Value;
                    _gslHost.LegacySignalAcceptance83("light",Key(target),true);BuildLampDraws();var draw=Draws(target).Single();point=draw.Center;
                    _driverCameraMode="Lighting render fixture";ResetFreeCameraState();_camera!.Position=point+draw.Facing!.Value*7f+Vector3.UnitY*.2f;_camera.LookAt(point);_cameraService.Adopt(_camera);
                });
                int start=0;Step("wait actual lamp on "+record,()=>start=_shellFrame,()=>_shellFrame-start>=5);
                Step("sample GPU on "+record,()=>{on=LightingPixel(point).Length;Inspect("enabled "+record);});
                capture("legacy83-"+record+"-actual-policy-on");
                Step("source LightSignal false "+record,()=>{_gslHost!.LegacySignalAcceptance83("light",Key(target!),false);BuildLampDraws();Check("real LightSignal removes only target "+record,Draws(target!).Length==0);});
                Step("wait actual lamp off "+record,()=>start=_shellFrame,()=>_shellFrame-start>=5);
                Step("sample GPU off "+record,()=>
                {
                    off=LightingPixel(point).Length;Check("actual emitted GPU contribution "+record,on>off+1f/255f,$"RGB length on={on:R},off={off:R}; diagnostic camera, not original viewport match");
                    samples.Add(new{phase="GPU enabled/off",record,on,off,delta=on-off,width=ClientSize.X,height=ClientSize.Y});
                });
                capture("legacy83-"+record+"-source-disabled");
                Step("restore original source enabled byte "+record,()=>_gslHost!.LegacySignalAcceptance83("light",Key(target!),originalEnabled));
            }
            Step("restore ordinary save camera after diagnostic captures",()=>SelectDriverCamera("Lineside view"));
            Step("real restricted permission retains policy and lamps",()=>
            {
                foreach(var instance in catalog!.Instances)_gslHost!.LegacySignalAcceptance83("light",Key(instance),true);
                _gslHost!.ReadNativeSignalSchedules();BuildLampDraws();
                var before=_nativeSession!.SignalSchedules.Select(s=>(s.RouteObjectId,s.State.OwnerState,s.State.OwnerKind,s.State.PendingKind)).ToArray();
                var permissionBefore=_nativeSession.CaptureContinuation("").World;
                Action release=_sim!.RestrictLegacySignalAcceptance83();
                try
                {
                    var read=_gslHost.LegacySignalAcceptance83("read");Check("real world permission sampled restricted",!read.GetProperty("permissionReady").GetBoolean());
                    foreach(var instance in catalog.Instances)
                    {
                        _gslHost.LegacySignalAcceptance83("force-update",Key(instance));
                        var refreshed=_gslHost.LegacySignalAcceptance83("restricted-refresh",Key(instance));
                        Check("restricted original refresh returns "+instance.RecordId,refreshed.GetProperty("performed").ValueKind==JsonValueKind.False&&refreshed.GetProperty("clockBefore").GetDouble()==refreshed.GetProperty("clockAfter").GetDouble());
                    }
                    _gslHost.ReadNativeSignalSchedules();BuildLampDraws();
                    Check("actual native policy unchanged under restriction",before.SequenceEqual(_nativeSession.SignalSchedules.Select(s=>(s.RouteObjectId,s.State.OwnerState,s.State.OwnerKind,s.State.PendingKind))));
                    Check("restriction does not suppress retained rendering",SceneLightingSystem.For(_scene!).LegacyPermissionBlockedLastFrame83==4&&SceneLightingSystem.For(_scene!).LegacySignalLightsLastFrame83==4);
                    Inspect("actual restricted permission");
                }
                finally{release();_gslHost.LegacySignalAcceptance83("read");}
                var permissionAfter=_nativeSession.CaptureContinuation("").World;
                Check("original permission bytes restored before any save/tick",permissionAfter.PermissionActive==permissionBefore.PermissionActive&&permissionAfter.PermissionUnrestricted==permissionBefore.PermissionUnrestricted);
            });
            Step("ordinary new save retains actual disabled454",()=>
            {
                var disabled=catalog!.Instances.Single(i=>i.RecordId==2048);_gslHost!.LegacySignalAcceptance83("light",Key(disabled),false);
                _browserSaveOverride=current;try{if(!SaveShellSession())throw new InvalidDataException(_shellMessage);}finally{_browserSaveOverride=null;}
                saved=SnapshotStore.Load(current,out string error)??throw new InvalidDataException(error);
                using var checkpoint=JsonDocument.Parse(saved.VmStatics!);Check("ordinary new save has exact admission",checkpoint.RootElement.TryGetProperty("defaultSignalAdmission83",out _));
                Check("ordinary save stores source454",CheckpointEnabledMatchesLegacy83(checkpoint.RootElement));
                inputHash=Hash(current);SaveEvidence("new-save-boundary",new{path=current,sha256=inputHash,dll=Hash(typeof(Scene).Assembly.Location),clock=saved.SimClock});
                var old=_sim;_browserSaveOverride=current;try{LoadShellSession();}finally{_browserSaveOverride=null;}
                Check("ordinary warm load replaces actual world",!ReferenceEquals(old,_sim),_shellMessage);
                Check("ordinary warm exact schedules",JsonSerializer.Serialize(saved.Native!.Signals)==JsonSerializer.Serialize(_nativeSession!.CaptureContinuation("").Signals));
                Check("ordinary warm disabled454 restored",CheckpointEnabledMatchesLegacy83(checkpoint.RootElement));Inspect("ordinary warm restored");
            });
        }
        Step("resume saved canonical world for ten native frames",()=>{resumedAt=_nativeSession!.FrameCount.Value;ResumeShell("legacy source continuation");});
        Step("wait ten actual continued native frames",done:()=>unchecked(_nativeSession!.FrameCount.Value-resumedAt)>=10,max:1800);
        Step("ordinary continued resave and evidence",()=>
        {
            PauseShell("legacy continuation resave");Inspect(mode+" continued");
            _browserSaveOverride=Path.Combine(directory,mode+"-continued.json");try{if(!SaveShellSession())throw new InvalidDataException(_shellMessage);}finally{_browserSaveOverride=null;}
            if(inputPath is not null)Check(mode+" historical/current input remains untouched",Hash(inputPath)==inputHash);
            SaveEvidence(mode+"-observations",new{schema="actual-legacy-signal-scene-acceptance83/1",mode,
                dllSha256=Hash(typeof(Scene).Assembly.Location),expected,expectedSchedules,samples,
                qualification="Canonical normal world, exact named source LightSignal and retained policy; temporary permission is a declared diagnostic. GPU captures prove enabled contribution at recorded camera only. No fabricated original aspect, current original-device viewport/raster or whole-game parity claim."});
        });
    }

    private bool CheckpointEnabledMatchesLegacy83(JsonElement checkpoint)
    {
        var nodes=checkpoint.GetProperty("nodes");
        foreach(var info in _gslHost!.Signals.Where(s=>s.Kuid is "-12:300"or"-12:301"))
        {
            string key="route:"+info.RecordIds[0];JsonElement? canonical=null;int index=0;
            foreach(var node in nodes.EnumerateArray())
            {
                if(node.TryGetProperty("hostKey",out var hostKey)&&hostKey.GetString()==key&&node.GetProperty("fields").GetProperty("core").GetProperty("ref").GetInt32()==index)canonical=node;
                index++;
            }
            if(canonical is not{}owner)return false;
            int data=owner.GetProperty("fields").GetProperty("data").GetProperty("ref").GetInt32();
            var values=nodes[data].GetProperty("items").EnumerateArray().Where(row=>row[0].ValueKind==JsonValueKind.String&&row[0].GetString()=="lit").ToArray();
            if(values.Length!=1||values[0][1].ValueKind is not(JsonValueKind.True or JsonValueKind.False)||_gslHost.States[info.Index].NativeLampEnabled83!=values[0][1].GetBoolean())return false;
        }
        return true;
    }
}
