using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record CabFixedReceipt118(string SaveSha,string AssemblySha,string Vehicle,string Interior,
        uint Manager,string CabState,Dictionary<string,float> Settings,string BigBoy,string BigBoyState);

    // Actual Window/Scene consumers. The thermal mass and user-control requests
    // below are declared inputs; their natural physics/mobile gesture producers
    // and whole-cab visual fidelity are separate from this finite acceptance.
    private void BuildCabFixed118Scenario(bool cold)
    {
        const string profile="447264-100028",bigBoyKuid="523:10070";
        string directory=_options.StateDir??".";
        string receiptPath=Path.Combine(directory,"cab-fixed118-receipt.json");
        string save=Path.Combine(directory,"cab-fixed118-save.json");
        CabFixedReceipt118? receipt=null;TrainVehicle? bigBoy=null,cloneCar=null;
        string[] fixedNames=["reverser","fire_plates","waterglass_right","waterglass_left"];
        int[] fixedMeshes=[4723,4737,4738,4739,4740,4741,4742,4743,4744];
        var samples=new Dictionary<string,Dictionary<string,float[]>>(StringComparer.Ordinal);
        var observations=new List<object>();double[]? originalBoiler=null;
        int changedAt=-1;TrainSim? previous=null;
        string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void Require(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        TrainVehicle Current(string key)=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==key);
        CabControlRuntime Controls(TrainVehicle car)=>_sim!.CabControlsFor(car)??throw new InvalidDataException("No actual source interior controls.");
        CabInterior Cab()=>_scene!.CabFor(InteriorCameraKuid)??throw new InvalidDataException("No actual bound GPU cab.");
        bool Drawn(int[] meshes)=>_shellFrame>changedAt&&_scene?.CurrentCabView is{}view&&
            _scene.CabFor(view.InteriorKuid) is{Visible:true} cab&&meshes.All(id=>cab.DrawnMeshIds.Contains(id));
        float[] Words(Matrix4 m)=>[m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
            m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44];
        Dictionary<string,float[]> LocalPoses()
        {
            var cab=Cab();Matrix4 inverse=cab.Model.Inverted();
            return fixedNames.ToDictionary(name=>name,name=>cab.Parts.Where(p=>p.ControlName==name)
                .OrderBy(p=>p.MeshId).SelectMany(p=>Words(p.Model*inverse)).ToArray(),StringComparer.Ordinal);
        }
        void Select(TrainVehicle car)
        {
            var target=_sim!.QuickDriveRouteTargets().Single(t=>_sim.TryQuickDriveRouteMembers(t,out var members)&&members.Contains(car));
            SelectQuickDriveRouteTarget(target);_activeSelectedVehicleKey=car.SourceKey;
            SelectDriverCamera("Internal View");UpdateInteriorCamera();
        }
        void Engine(TrainVehicle car,string key,float value)=>Require(_sim!.SetNativeEngineSetting(car,key,value)==NativeEngineQueryStatus.Success,
            "Actual cab engine setter refused "+key);
        void RestoreChecks(string phase)
        {
            Require(receipt is not null,"Current-content cab writer receipt is required.");
            Check(phase+" actual Window replaces source world",!ReferenceEquals(previous,_sim)&&_lastShellRestoreSucceeded83,_shellMessage);
            Require(!ReferenceEquals(previous,_sim)&&_lastShellRestoreSucceeded83,"Actual Window restore refused: "+_shellMessage);
            cloneCar=Current(receipt!.Vehicle);bigBoy=Current(receipt.BigBoy);
            Check(phase+" actual cab remains on the saved active clone",_sim!.ActiveCloneManagers.Any(c=>c.ManagerIdentity==receipt.Manager&&c.Members.Contains(cloneCar)));
            Check(phase+" exact cloned vehicle control state restores",JsonSerializer.Serialize(Controls(cloneCar).Capture())==receipt.CabState);
            Check(phase+" exact BigBoy control state restores",JsonSerializer.Serialize(Controls(bigBoy).Capture())==receipt.BigBoyState);
            foreach(var pair in receipt.Settings)Check(phase+" source engine setting restores "+pair.Key,
                _sim.GetNativeEngineSetting(cloneCar,pair.Key)==NativeEngineQueryResult.Success(pair.Value));
            // This is deliberately checked BEFORE explicit user re-selection.
            // Saving a clone's interior must not reopen its former app train.
            Check(phase+" automatic interior selection restores the same clone vehicle",
                HasSelectedNativeRouteManager&&_quickDriveNativeSelection?.ManagerIdentity==receipt.Manager&&
                _scene?.CurrentCabView?.Controls?.Vehicle.SourceKey==receipt.Vehicle&&InteriorCameraKuid==receipt.Interior);
        }

        Step("load actual current-content USA BigBoy profile",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId==profile));
        });
        Step("wait actual USA source driver setup",done:()=>_shellState==ShellStateKind.Driver&&
            _gslHost is{Available:true,IsInProcess83:true}host&&host.DirectSessionRuntime83 is{}runtime&&
            runtime.Sessions.TryGetValue(profile,out var session)&&session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule").State==CompiledSessionRuleState83.Ended,max:4800);
        Step("pause actual cab acceptance boundary",()=>
        {
            PauseShell("actual original cab fixed-control acceptance");
            Require(_nativeSession is{Suspended:false}&&_scene is not null&&_sim?.NativeWorld is not null,"Actual native Window/Scene owners are required.");
            _browserSaveOverride=save;
        });
        if(!cold)
        {
            Step("bind original BigBoy cab and prime real source control requests",()=>
            {
                bigBoy=_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.Spec.Traincar==bigBoyKuid);
                Select(bigBoy);_sim.NativeDriverMode=1;
                originalBoiler=(double[])_sim.SteamControl(bigBoy)!.Thermal.Boiler.Clone();
                Engine(bigBoy,"regulator",1);Engine(bigBoy,"reverser",1);
                _gslHost!.OriginalCabUserControl(bigBoy.SourceKey,"fire_plates",1);
                _gslHost.UpdateOriginalCab(bigBoy.SourceKey);UpdateInteriorCamera();changedAt=_shellFrame;
            });
            Step("wait actual nine-part BigBoy GPU draw",done:()=>Drawn(fixedMeshes));
            Step("verify actual fixed-control model admission",()=>
            {
                var cab=Cab();var parts=cab.Parts.Where(p=>fixedMeshes.Contains(p.MeshId)).ToArray();
                var sampler=typeof(CabInterior).GetField("fixedControlAnimations118",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(cab) as NativeCabControlAnimation118;
                Check("actual original BigBoy binds the nine source KIN parts",InteriorCameraKuid=="523:55901"&&parts.Length==9&&sampler is{Admitted:true,SourcePartCount:9});
                Check("all nine KIN parts and any authored textures are actual GPU resources",parts.All(p=>p.Mesh.IsGpuResident&&p.Material.Texture is not{IsGpuResident:false}));
                Check("real Scene draws every original KIN part",fixedMeshes.All(id=>cab.DrawnMeshIds.Contains(id)));
                Check("current rendered controls belong to the actual BigBoy",ReferenceEquals(_scene!.CurrentCabView!.Controls!.Vehicle,bigBoy));
            });
            foreach(var sample in new[]{(Name:"min",Regulator:0f,Reverser:-1f,Door:0f,Water:0f),
                (Name:"mid",Regulator:.5f,Reverser:0f,Door:.5f,Water:.5f),
                (Name:"max",Regulator:1f,Reverser:1f,Door:1f,Water:1f)})
            {
                Step("apply actual source engine/current controls "+sample.Name,()=>
                {
                    var sim=_sim!;var car=bigBoy!;var steam=sim.SteamControl(car)!;
                    Array.Copy(originalBoiler!,steam.Thermal.Boiler,originalBoiler!.Length);
                    var b=steam.Thermal.Boiler;var s=steam.Specification;
                    // Declared thermal WATER MASS input, inverted from original
                    // WaterLevel8820a0. Actual engine query and cabin Update own
                    // the value/pose; this is not natural fill/boil producer proof.
                    double a=s[0x238]/(s[0x230]*(-1000));
                    double liquid=sample.Water*(a+s[0x240]/(s[0x230]*1000))-a;
                    double expansion=(1/((b[1]-277)*.000088+1))/((b[7]-101325.01)*(-2.15109e-9)+1);
                    b[0]=(liquid*b[4]*1000)/expansion;
                    Require(double.IsFinite(b[0])&&b[0]>=0,"Declared source water-mass input is invalid.");
                    float water=sim.GetNativeEngineParam(car,"steam-boiler-liquid-percent").Value;
                    Engine(car,"regulator",sample.Regulator);Engine(car,"reverser",sample.Reverser);
                    _gslHost!.OriginalCabUserControl(car.SourceKey,"fire_plates",sample.Door);
                    _gslHost.UpdateOriginalCab(car.SourceKey);UpdateInteriorCamera();
                    var controls=Controls(car);
                    Check(sample.Name+" regulator reads the actual engine setting",controls.Controls["regulator"].Value==sim.GetNativeEngineSetting(car,"regulator").Value);
                    Check(sample.Name+" reverser reads the actual signed engine setting",controls.Controls["reverser"].Value==sim.GetNativeEngineSetting(car,"reverser").Value);
                    Check(sample.Name+" fire-door receives actual original UserSetControl",controls.Controls["fire_plates"].Value==sample.Door);
                    Check(sample.Name+" both waterglasses read actual source water level",MathF.Abs(water-sample.Water*100)<.01f&&
                        MathF.Abs(controls.Controls["waterglass_right"].Value-water)<.01f&&MathF.Abs(controls.Controls["waterglass_left"].Value-water)<.01f);
                    changedAt=_shellFrame;
                    observations.Add(new{sample=sample.Name,water,waterMass=b[0],state=controls.Capture()});
                });
                Step("wait real current-control draw "+sample.Name,done:()=>Drawn(fixedMeshes));
                Step("measure actual source matrices "+sample.Name,()=>
                {
                    samples.Add(sample.Name,LocalPoses());
                    Check(sample.Name+" nine current source poses remain finite",samples[sample.Name].Values.All(v=>v.All(float.IsFinite)));
                    Check(sample.Name+" all nine source parts actually drawn",fixedMeshes.All(id=>Cab().DrawnMeshIds.Contains(id)));
                });
                Capture("cab-fixed118-"+sample.Name);
            }
            Step("verify each actual fixed control moves and restore declared thermal input",()=>
            {
                foreach(string name in fixedNames)Check("actual "+name+" min/mid/max source geometry changes",
                    !samples["min"][name].SequenceEqual(samples["mid"][name])&&!samples["mid"][name].SequenceEqual(samples["max"][name]));
                Array.Copy(originalBoiler!,_sim!.SteamControl(bigBoy!)!.Thermal.Boiler,originalBoiler!.Length);
                Engine(bigBoy!,"regulator",0);Engine(bigBoy!,"reverser",0);_gslHost!.UpdateOriginalCab(bigBoy!.SourceKey);
                File.WriteAllText(Path.Combine(directory,"cab-fixed118-gpu.json"),JsonSerializer.Serialize(new{samples,observations,
                    boundary="Actual original USA BigBoy Window/Scene GPU drawing, original engine setting and cabin Update/UserSetControl consumers. Three declared thermal mass inputs isolate water-level gauge consumption. No natural boiler producer, mobile gesture or whole original raster parity claim."},new JsonSerializerOptions{WriteIndented=true}));
            });
            Step("split actual current USA multi-locomotive manager and select its original cab",()=>
            {
                var sim=_sim!;var known=sim.ActiveCloneManagers.Select(c=>c.ManagerIdentity).ToHashSet();
                var target=sim.QuickDriveRouteTargets().First(t=>t.Manager is Train&&sim.TryQuickDriveRouteMembers(t,out var members)&&
                    members.Count(c=>c.Spec.Powered&&c.Spec.Traincar!=bigBoyKuid&&_scene!.Cabs!.InteriorFor(c.Name,c.Spec.Traincar) is not null)>=2);
                Require(sim.TrySplitQuickDriveRouteConsist(target,1,out string reason),reason);
                var clone=sim.ActiveCloneManagers.Single(c=>!known.Contains(c.ManagerIdentity)&&c.Members.Any(v=>v.Spec.Powered&&_scene!.Cabs!.InteriorFor(v.Name,v.Spec.Traincar) is not null));
                cloneCar=clone.Members.First(c=>c.Spec.Powered&&_scene!.Cabs!.InteriorFor(c.Name,c.Spec.Traincar) is not null);
                Select(cloneCar);Engine(cloneCar,"throttle",3.125f);_gslHost!.UpdateOriginalCab(cloneCar.SourceKey);UpdateInteriorCamera();changedAt=_shellFrame;
                Check("real split clone owns its selected physical cab",HasSelectedNativeRouteManager&&ReferenceEquals(_quickDriveNativeSelection!.Manager,clone)&&ReferenceEquals(_scene!.CurrentCabView?.Controls?.Vehicle,cloneCar));
                Check("cloned cab is absent from every application vehicle roster",!sim.Trains.Any(t=>t.Vehicles.Contains(cloneCar)));
            });
            Step("wait actual split-clone cab draw",done:()=>_shellFrame>changedAt&&_scene!.CabFor(InteriorCameraKuid) is{DrawCalls:>0});
            Capture("cab-fixed118-clone");
            Step("ordinary Window saves the active split-clone cab",()=>
            {
                Require(!File.Exists(save),"Preserve prior cab acceptance save; use a fresh state directory.");
                Check("ordinary save accepts actual clone cab owner",SaveShellSession(),_shellMessage);
                Require(File.Exists(save),"Ordinary clone Cab save failed: "+_shellMessage);
                var doc=SnapshotStore.Load(save,out string error)??throw new InvalidDataException(error);
                var rows=doc.Native!.World.CabControls!;
                receipt=new(Sha(save),Sha(typeof(TrainzLabWindow).Assembly.Location),cloneCar!.SourceKey,InteriorCameraKuid,
                    _sim!.NativeManagerIdentityOf(cloneCar),JsonSerializer.Serialize(rows.Single(c=>c.Vehicle==cloneCar.SourceKey)),
                    new[]{"throttle","headlight","sanding"}.ToDictionary(k=>k,k=>_sim.GetNativeEngineSetting(cloneCar,k).Value),
                    bigBoy!.SourceKey,JsonSerializer.Serialize(rows.Single(c=>c.Vehicle==bigBoy.SourceKey)));
                File.WriteAllText(receiptPath,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
                Check("actual save retains both original vehicle-owned interiors",rows.Any(c=>c.Vehicle==receipt.Vehicle)&&rows.Any(c=>c.Vehicle==receipt.BigBoy));
            });
        }
        Step(cold?"load exact current-content cab writer input in fresh Window":"reload same-process actual split-clone cab save",()=>
        {
            if(cold)
            {
                receipt=JsonSerializer.Deserialize<CabFixedReceipt118>(File.ReadAllText(receiptPath))??throw new InvalidDataException("No current-content Cab receipt.");
                Require(receipt.SaveSha==Sha(save)&&receipt.AssemblySha==Sha(typeof(TrainzLabWindow).Assembly.Location),"Fresh cab reader input or assembly differs from its actual writer.");
            }
            previous=_sim;LoadShellSession();RestoreChecks(cold?"fresh":"warm");
        });
        Step("explicitly reselect restored clone cab through normal selection",()=>
        {
            Select(cloneCar!);_gslHost!.UpdateOriginalCab(cloneCar!.SourceKey);UpdateInteriorCamera();changedAt=_shellFrame;
            Check("ordinary explicit clone re-selection binds restored physical controls",ReferenceEquals(_scene!.CurrentCabView?.Controls?.Vehicle,cloneCar)&&InteriorCameraKuid==receipt!.Interior);
        });
        Step("wait restored clone actual GPU draw",done:()=>_shellFrame>changedAt&&_scene?.CabFor(InteriorCameraKuid) is{DrawCalls:>0});
        Capture(cold?"cab-fixed118-clone-cold":"cab-fixed118-clone-restored");
        Step("read actual current cab draw ownership metadata",()=>WriteCabRenderOwner121(cold?"cold":"warm"));
        Step("retain actual clone cab restore evidence",()=>
        {
            Check("restored source cab really draws",Cab().DrawCalls>0&&Cab().DrawnMeshIds.Count>0);
            Check("actual current save remains unchanged by restore",Sha(save)==receipt!.SaveSha);
            File.WriteAllText(Path.Combine(directory,cold?"cab-fixed118-cold.json":"cab-fixed118-warm.json"),JsonSerializer.Serialize(new{
                process=Environment.ProcessId,assembly=Sha(typeof(TrainzLabWindow).Assembly.Location),receipt,
                currentVehicle=_scene!.CurrentCabView!.Controls!.Vehicle.SourceKey,interior=InteriorCameraKuid,drawn=Cab().DrawnMeshIds,
                qualification="Actual current-content Window save/load plus real split-clone cab Scene binding and GPU drawing. Automatic restored selection is asserted before the separately labelled explicit re-selection. No historical r38 VM seed, substituted owners, whole-cab raster or audible parity."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
