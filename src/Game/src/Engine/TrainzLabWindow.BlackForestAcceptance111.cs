namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Hook from BuildShellScenario: case "black-forest111":
    // BuildBlackForestAcceptance111(Capture); break;
    // Run with isolated --state-dir. Uses real menu/session/save consumers;
    // these synthetic clicks are not ordinary OS-input or raster equivalence.
    private void BuildBlackForestAcceptance111(Action<string> capture)
    {
        if(string.IsNullOrWhiteSpace(_options.StateDir))
            throw new InvalidDataException("Black Forest acceptance requires an isolated --state-dir.");
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck("black-forest111 "+name,ok,detail);
        void Click(string id)=>Step("ordinary menu control "+id,()=>ShellSyntheticClick(id));
        int start=0;string save="";uint[] carIds=[];uint detachedId=0;
        void Inspect(string phase)
        {
            var assets=_scene?.Assets??throw new InvalidDataException("No Black Forest scene.");
            var world=_sim??throw new InvalidDataException("No Black Forest world.");
            var host=_gslHost??throw new InvalidDataException("No Black Forest host.");
            var graph=world.SourceTrackGraph??throw new InvalidDataException("No actual source track graph.");
            var cars=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
            var detached=graph.Junctions.Where(j=>j.Source.Knot==uint.MaxValue).ToArray();
            Check(phase+" source route and profile",assets.MapId=="black-forest"&&assets.AuthoredSession?.Id=="447264-100030");
            Check(phase+" actual7 source trains37cars",world.Trains.Count==7&&cars.Length==37);
            Check(phase+" all cars own source geometry",cars.All(c=>c.SourceGeometry is not null&&c.AuthoredSeed is not null));
            Check(phase+" all cars use genuine physics",cars.All(c=>c.Spec.Source!="fallback"&&c.Spec.MassKg>0));
            Check(phase+" compiled source session7rules",host.IsInProcess83&&host.CurrentSession is{Id:"447264-100030",RuleCount:7,Bound:true,LifecycleStarted:true});
            Check(phase+" source crews actually assigned",world.NativeDrivers.Drivers.Any(d=>d.SourceVmOwned&&d.VehicleKey is not null));
            Check(phase+" source signal population decided",host.Signals.Count>0&&host.States.Count==host.Signals.Count&&host.States.All(s=>s.Decided),
                $"signals={host.Signals.Count},decided={host.States.Count(s=>s.Decided)}");
            Check(phase+" 43 distinct Junction actors42 attached",graph.Junctions.Count==43&&graph.Junctions.Count(j=>j.Source.Knot!=uint.MaxValue)==42&&detached.Length==1);
            var loose=detached.Single();
            Check(phase+" retained detached physical source",loose.Source.Lever?.RecordOffset==260805&&loose.Source.Vertex==-1&&loose.Source.NodeKey.Length==0);
            Check(phase+" actual detached branch consumers",loose.Control.Direction==3&&!loose.Control.SetDirection(0)&&graph.JunctionTrack(loose,0)is null);
            var registry=NativeNormalSession.LoadContactRegistryPlacements(assets,includeJunctions:true);
            var loosePlacement=registry.Single(p=>"route:"+p.Id==loose.Source.CanonicalKey);
            Check(phase+" detached actor has no Seeking/window flags",(loosePlacement.Classification&0x24000UL)==0);
            Check(phase+" actual42 Junction+14track windows",_nativeSession?.TrackTriggers?.Count==56,$"windows={_nativeSession?.TrackTriggers?.Count}");
            Check(phase+" original9 terrain boards",NativeMapTerrainSource.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId)).Boards.Count==9);
            var stats=_scene!.SplineStats;
            var expectedStarts=assets.Bridges2.Select(s=>s.StartVertex).Order().ToArray();
            var actualStarts=stats.SpanLog.Where(row=>row.StartsWith("span ",StringComparison.Ordinal)).Select(row=>
            {
                var match=System.Text.RegularExpressions.Regex.Match(row,@"start (\d+),");
                return match.Success?int.Parse(match.Groups[1].Value):-1;
            }).Order().ToArray();
            var bridgeOwners=assets.LinkHandles.Where(l=>l.Kind=="rBkt").Select(l=>new{l.Handle,l.Kuid,Start=assets.SourceLinkPaths[l.Handle][0]}).OrderBy(l=>l.Handle).ToArray();
            Check(phase+"31 original bridge spans emitted exactly once",stats.BridgeSpans==31&&actualStarts.Length==31&&actualStarts.Distinct().Count()==31&&actualStarts.SequenceEqual(expectedStarts));
            Check(phase+"31 original bridge owner IDs retained",bridgeOwners.Length==31&&assets.Bridges2.All(s=>bridgeOwners.Count(o=>o.Start==s.StartVertex&&o.Kuid==s.Kuid)==1));
            Check(phase+"26 span source roller coaster closes once",stats.Notes.Count(n=>n=="closed bridge run -1:101119: 26 source spans, closing connector retained")==1);
            Check(phase+"actual structure geometry GPU buffers admitted",_scene.SplineStructureMeshes.Count>0&&_scene.SplineStructureMeshes.All(m=>m.Mesh.VertexCount>0&&m.Mesh.IndexCount>0&&m.Mesh.IsGpuResident));
            using var originalSignals=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"maps",assets.MapId,"trackside_scripts.json")));
            var originalGerman=originalSignals.RootElement.GetProperty("objects").EnumerateArray().Where(row=>row.GetProperty("kind").GetString()=="signal"&&row.GetProperty("asset").GetProperty("kuid").GetString() is "9:55001" or "9:55003").ToArray();
            var originalAliases=originalGerman.ToDictionary(row=>row.GetProperty("id").GetString()!,row=>row.GetProperty("asset").GetProperty("kuid").GetString()!,StringComparer.Ordinal);
            int originalPhysicalSignals=originalGerman.Select(row=>row.GetProperty("asset").GetProperty("kuid").GetString()+"|"+row.GetProperty("world_pos").GetRawText()).Distinct(StringComparer.Ordinal).Count();
            var german=host.Signals.Where(s=>s.Kuid is "9:55001" or "9:55003").ToArray();
            var aliasEvidence=new List<object>();bool aliasesOkay=true;
            foreach(var signal in german)
            {
                uint? firstState=null;
                if(signal.RecordIds.Count==0)aliasesOkay=false;
                foreach(string record in signal.RecordIds)
                {
                    bool got=_nativeSession!.SignalFeed.TryAspect(record,out var aspect);
                    bool applied=got&&aspect.HasApplied;
                    bool okay=applied&&aspect.State is 0 or 4 or 8&&aspect.Display==aspect.State&&aspect.Policy==NativeSignalPolicy.FromState(aspect.State);
                    if(got)
                    {
                        if(firstState is {} prior&&prior!=aspect.State)okay=false;
                        firstState??=aspect.State;
                    }
                    aliasesOkay&=okay;
                    aliasEvidence.Add(new{signal.Index,signal.Kuid,record,applied,state=got?(uint?)aspect.State:null,display=got?(uint?)aspect.Display:null,policy=got?(uint?)aspect.Policy:null,okay});
                }
            }
            var actualAliases=german.SelectMany(s=>s.RecordIds).Order(StringComparer.Ordinal).ToArray();
            bool exactSourceAliases=actualAliases.SequenceEqual(originalAliases.Keys.Order(StringComparer.Ordinal))&&german.All(s=>s.RecordIds.All(id=>originalAliases.GetValueOrDefault(id)==s.Kuid));
            Check(phase+"39 physical German signals apply all78 original aspect aliases",originalPhysicalSignals==39&&originalAliases.Count==78&&german.Length==originalPhysicalSignals&&aliasesOkay&&exactSourceAliases,$"physicalSignals={german.Length},aliases={aliasEvidence.Count},exactSourceAliases={exactSourceAliases}");
            File.WriteAllText(Path.Combine(_options.StateDir!,"black-forest111-"+phase+"-owners.json"),System.Text.Json.JsonSerializer.Serialize(new
            {
                schema="black-forest-actual-owners116/1",phase,buildHash=ShellBuildHash(),assets.MapId,profile=assets.AuthoredSession?.Id,
                bridgeSpans=stats.BridgeSpans,stats.BridgeModules,bridgeOwners,expectedStarts,actualStarts,stats.Notes,stats.SpanLog,
                structureGpuMeshes=_scene.SplineStructureMeshes.Select(m=>new{m.Material.Id,m.Mesh.VertexCount,m.Mesh.IndexCount,gpuResident=m.Mesh.IsGpuResident}),
                cars=cars.Select(c=>new{c.SourceKey,c.NativeIdentity,c.Name,c.Spec.Traincar}),germanSignals=german.Length,aliasEvidence,
                qualification="Actual source span emission and GPU buffer admission; renderer consumes these merged structure meshes. Camera coverage/raster identity is separate."
            },new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            if(carIds.Length==0){carIds=cars.Select(c=>c.NativeIdentity).ToArray();detachedId=loose.Identity;}
            else
            {
                Check(phase+" saved actual car identities retained",cars.Select(c=>c.NativeIdentity).SequenceEqual(carIds));
                Check(phase+" saved detached identity retained",loose.Identity==detachedId);
            }
        }
        Click("main-routes");
        Step("wait real Routes menu",done:()=>_shellState==ShellStateKind.Routes);
        Click("route-black-forest");
        Step("check installed fourth route row",()=>
        {
            Check("four source route rows",_shellMenu!.Routes.Count==4);
            Check("German route original metadata",_shellRoute?.Id=="black-forest"&&_shellRoute.Name=="The Black Forest"&&_shellRoute.SessionCount==1);
            Check("original route preview source",_browserMetadata["black-forest"].Thumbnail=="browser_route_black-forest.png");
            Check("one real Free Drive profile",_shellSessions.Count==1&&_shellSessions[0].Id=="447264-100030"&&_shellSessions[0].State=="playable");
        });
        capture("black-forest111-routes");
        Click("routes-sessions");
        Step("wait original Sessions list",done:()=>_shellState==ShellStateKind.Sessions);
        Click("session-447264-100030");
        Step("check selected original Free Drive profile",()=>Check("Sessions selects original Free Drive",_browserSession?.Id=="447264-100030"));
        Click("sessions-drive");
        Step("wait actual fourth route world",done:()=>_shellState==ShellStateKind.Error?throw new InvalidDataException(_shellMessage):_shellState==ShellStateKind.Driver);
        Step("restore scenario focus",()=>{ShellFocusChanged(true);start=_shellFrame;});
        Step("observe ordinary native startup",done:()=>_shellFrame-start>=120);
        Step("inspect real fourth route owners",()=>Inspect("fresh"));
        capture("black-forest111-driver");
        Step("close auto QuickDrive if present",()=>{if(_quickDriveOpen)CloseQuickDrive();});
        Click("hud-quickdrive");Click("quickdrive-menu-entry");
        Step("check ordinary book QuickDrive entry",()=>Check("normal book dropdown opens QuickDrive",_quickDriveOpen));
        capture("black-forest111-quickdrive");
        Step("close panel and pause actual world",()=>{CloseQuickDrive();PauseShell("Black Forest acceptance");});
        Step("save actual fourth route",()=>
        {
            _shellSaveName="Black Forest acceptance111";
            if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
            save=ShellSavePath;Check("normal save file exists",File.Exists(save));
        });
        Step("unload actual saved fourth route",ReturnToMenu);
        Step("normal retained-file candidate restore",()=>{_browserPendingRestore=save;BeginShellLoad(_shellMenu!.Sessions("black-forest").Single());});
        Step("wait actual restored fourth route",done:()=>_shellState==ShellStateKind.Error?throw new InvalidDataException(_shellMessage):_shellState==ShellStateKind.Paused&&_lastShellRestoreSucceeded83);
        Step("inspect restored original owners",()=>
        {
            Check("actual full host save restored",_lastShellRestoreSucceeded83,_shellMessage);
            Inspect("restored");
        });
        capture("black-forest111-restored");
    }
}
