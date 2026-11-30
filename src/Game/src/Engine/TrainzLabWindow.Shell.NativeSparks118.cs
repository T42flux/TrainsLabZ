using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Finite actual Window/GL acceptance. Declared consistent physical momentum
    // and cached FirstPost speed use the existing original SecondPost scenario.
    // No spark descriptor/draw row or generic sprite is supplied by this hook.
    private void BuildNativeSparks118Scenario()
    {
        const string profile="447264-100028";TrainVehicle? target=null;Train? targetTrain=null;
        int changedAt=-1,initialOwners=0;long emitted=0;var evidence=new List<object>();
        var timer=new System.Diagnostics.Stopwatch();string directory=_options.StateDir??".";
        void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=600)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=()=>{
                Require(timer.Elapsed.TotalSeconds<85,"Actual spark scenario exceeded85s; external budget remains90s/4GiB.");return done?.Invoke()??true;},MaxFrames=max});
        NativeBogieGroundTransition Ground()=>_nativeSession?.BogieGround??throw new InvalidDataException("No actual native Bogey/FXSpark owner.");
        object? Field(object owner,string name)=>owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(owner);
        bool Later()=>_shellFrame>changedAt+1;
        void Gpu(string phase)
        {
            var renderer=_renderer!;int count=renderer.NativeSparks.Count;var texture=Field(renderer,"nativeSparkTexture")as Texture;
            var shader=Field(renderer,"nativeSparkShader")as Shader;int handle=shader is null?0:(int)(Field(shader,"_handle")??0);
            GL.GetProgram(handle,GetProgramParameterName.LinkStatus,out int linked);
            int vbo=(int)(Field(renderer,"nativeSparkVbo")??0),vao=(int)(Field(renderer,"nativeSparkVao")??0);
            Check(phase+" real source texture and shader are GPU resources",texture is{IsGpuResident:true,Width:32,Height:32}&&handle!=0&&GL.IsProgram(handle)&&linked!=0&&vbo!=0&&GL.IsBuffer(vbo)&&vao!=0&&GL.IsVertexArray(vao));
            Check(phase+" actual Renderer submits every live source spark quad",count>0&&renderer.NativeSparkQuadsDrawn==count,"rows="+count+" drawn="+renderer.NativeSparkQuadsDrawn);
            var upload=(float[]?)Field(renderer,"nativeSparkUpload")??[];var gpu=new float[count*36];GL.GetInteger(GetPName.ArrayBufferBinding,out int previous);
            try{GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);GL.GetBufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,gpu.Length*sizeof(float),gpu);}
            finally{GL.BindBuffer(BufferTarget.ArrayBuffer,previous);}
            Check(phase+" actual GPU VBO equals uploaded source descriptor geometry",upload.Take(gpu.Length).Select(BitConverter.SingleToUInt32Bits).SequenceEqual(gpu.Select(BitConverter.SingleToUInt32Bits)));
            var expected=new List<float>();Vector2[] uv=[new(0,0),new(1,0),new(1,1),new(0,1)];int[] indices=[0,1,2,0,2,3];
            foreach(var row in renderer.NativeSparks)
            {
                var quad=NativeSparkGeometry.Quad(row.Point.Position,row.Direction);
                foreach(int i in indices){var p=NativeNormalReadback.RenderPosition(new(row.Point.Sector,quad[i]));expected.AddRange([p.X,p.Y,p.Z,uv[i].X,uv[i].Y,row.Alpha/255f]);}
            }
            Check(phase+" actual GPU positions/UV/alpha come from native source rows",expected.Select(BitConverter.SingleToUInt32Bits).SequenceEqual(gpu.Select(BitConverter.SingleToUInt32Bits)));
            var error=GL.GetError();Check(phase+" actual GL spark draw/readback has no error",error==ErrorCode.NoError,error.ToString());
            evidence.Add(new{phase,process=Environment.ProcessId,rows=count,drawn=renderer.NativeSparkQuadsDrawn,texture=texture?.Path,linked,vbo,vao,error=error.ToString(),sourceRows=renderer.NativeSparks.Select(row=>new{row.Vehicle,row.Part,row.Point.Sector,point=row.Point.Position.ToString(),direction=row.Direction.ToString(),row.Alpha}).ToArray(),gpu});
        }
        Step("load actual authored USA spark world",()=>{
            timer.Restart();_shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId==profile));});
        Step("wait actual compiled source driver setup",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true,IsInProcess83:true}host&&host.DirectSessionRuntime83 is{}runtime&&runtime.Sessions.TryGetValue(profile,out var session)&&session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule").State==CompiledSessionRuleState83.Ended,max:4800);
        Step("actual SecondPost admission emits source FXSpark",()=>
        {
            PauseShell("actual source spark GPU boundary");Require(_sim?.NativeWorld is not null&&_nativeSession is{Suspended:false}&&_scene is not null&&_renderer is not null,"Actual Window source/Scene/Renderer owners required.");
            var sim=_sim!;var ground=Ground();initialOwners=ground.Sparks.OwnerCount;
            var assets=_scene!.Assets;var selected=assets.AuthoredSession??throw new InvalidDataException("No exact authored source profile.");
            byte[] placementBytes=File.ReadAllBytes(assets.SourceSessionPath);
            Require(Convert.ToHexString(SHA256.HashData(placementBytes)).Equals(selected.PlacementSha256,StringComparison.OrdinalIgnoreCase),"Authored source placement fingerprint differs.");
            using var placement=JsonDocument.Parse(placementBytes);
            int expectedCars=placement.RootElement.GetProperty("trains").EnumerateArray().Sum(train=>train.GetProperty("vehicles").GetArrayLength());
            Require(placement.RootElement.GetProperty("vehicles").GetInt32()==expectedCars,"Authored source declared/recorded vehicle counts differ.");
            Check("actual Window population equals exact authored source records",sim.NativeWorld!.MovementWorldOrder.Count==expectedCars,"actual="+sim.NativeWorld.MovementWorldOrder.Count+" source="+expectedCars+" profile="+selected.Id);
            byte[] groundBytes=File.ReadAllBytes(Path.Combine(assets.AssetsDir,"physics","bogie-ground-v1.json"));
            using var groundMetadata=JsonDocument.Parse(groundBytes);var groundProfiles=groundMetadata.RootElement.GetProperty("profiles");
            int PointCount(TrainVehicle car,int part)=>groundProfiles.GetProperty(assets.Meshes[car.SourceParts[part].MeshId].Name).GetProperty("points").GetArrayLength();
            object Parts(TrainVehicle car)=>NativeBogieGroundTransition.LogicalBogies(car.SourceParts).Select(index=>{
                var part=car.SourceParts[index];bool present=ground.TryState(car,part,out var state);
                return new{index,part=part.Name,part.MeshId,mesh=assets.Meshes[part.MeshId].Name,groundPoints=PointCount(car,index),present,
                    randomDraws=present?state.RandomDraws:0,updates=present?state.Updates:0,effectPresent=present&&state.EffectPresent,vehiclePresent=present&&state.VehiclePresent,
                    strikes=ground.Sparks.Owners.TryGetValue((car.SourceKey,index),out var owner)?owner.Strikes.Count:0};}).ToArray();
            var nativeRandom=(NativeSessionRandom)(Field(_nativeSession!,"_random")??throw new InvalidDataException("No actual shared source RNG."));
            string RandomSha(NativeOriginalRandom.Snapshot? snapshot)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot))).ToLowerInvariant();
            void Diagnostics(string phase)=>File.WriteAllText(Path.Combine(directory,"native-sparks118-diagnostics.json"),JsonSerializer.Serialize(new{phase,profile=selected.Id,selected.SourceSha256,selected.PlacementSha256,expectedCars,actualCars=sim.NativeWorld.MovementWorldOrder.Count,
                groundMetadataSha=Convert.ToHexString(SHA256.HashData(groundBytes)).ToLowerInvariant(),ground.RandomDraws,ground.Updates,ground.StateCount,ground.DrainedEmissions,ground.Sparks.Emitted,ground.Sparks.Retired,strikes=ground.Sparks.StrikeCount,
                randomIndex=nativeRandom.CaptureOriginal()?.Index,randomSha=RandomSha(nativeRandom.CaptureOriginal()),evidence},new JsonSerializerOptions{WriteIndented=true}));
            Directory.CreateDirectory(directory);
            Check("baseline GL before source spark draw has no error",GL.GetError()==ErrorCode.NoError);
            var geometry=sim.AuthoredGeometry!.Geometry;
            var candidates=NativeSparkSystem.CurrentLiveVehicles(sim.NativeWorld.Managers).Where(car=>car.SourceGeometry!.Coordinate.Edge>=0&&NativeBogieGroundTransition.LogicalBogies(car.SourceParts).Any(index=>PointCount(car,index)>0))
                .Select(car=>new{Car=car,Angle=NativeVehicleDerailWarning.Angle(geometry.Point(car.SourceGeometry!,NativeVehiclePoint.Centre).Coordinates,geometry.Point(car.SourceGeometry!,NativeVehiclePoint.FrontCoupler).Coordinates,geometry.Point(car.SourceGeometry!,NativeVehiclePoint.RearCoupler).Coordinates)})
                .Where(row=>row.Angle>0).OrderByDescending(row=>row.Angle).Take(1).ToArray();
            var callback=typeof(TrainSim).GetMethod("ApplySecondPost",BindingFlags.Instance|BindingFlags.NonPublic)??throw new MissingMethodException("ApplySecondPost");
            evidence.Add(new{phase="eligible-source-candidates",candidates=candidates.Select(row=>new{car=row.Car.SourceKey,row.Car.Name,row.Angle,parts=Parts(row.Car)}).ToArray()});
            Diagnostics("before-admissions");
            sim.WorldSettings.DerailLevel=2;
            foreach(var input in candidates)
            {
                var car=input.Car;var manager=sim.NativeWorld.Managers.Single(m=>m.Members.Contains(car));var state=manager.ManagerGraph.State;float speed=6f/input.Angle;
                state.ForceEnabled=0;
                // Plan on a COPY of the current original RNG. Step17's source
                // sway consumes one draw even dt0, BEFORE step19 admission.
                // A finite stationary source-update prelude reaches a positive
                // original chance without restoring/seeding the live RNG,
                // changing chance, injecting rows or retrying admissions.
                car.Dynamics!.NativeForce.Pipeline.Motion.Momentum=0;car.SourceGeometry!.Motion.MomentumKgMps=0;
                car.BodyDynamics.Speed=car.BodyDynamics.WheelSpeed=0;sim.PublishMotionSamples();
                ResumeShell("stationary original SecondPost fixture prelude");_nativeSession!.BeforeFrame(0,_gslHost!.States);
                var initial=nativeRandom.CaptureOriginal()??throw new InvalidDataException("Fresh fixture has no original RNG table.");
                int Forecast(NativeOriginalRandom source)
                {
                    _=source.Unit(); // actual NativeMemberSway17cb20
                    int count=0;
                    foreach(int part in NativeBogieGroundTransition.LogicalBogies(car.SourceParts))
                    {
                        float gate=source.Range(0f,1f);if(!(gate<.2f))continue;
                        int points=PointCount(car,part);count+=points;
                        for(int i=0;i<points;i++){float duration=source.Range(.1f,.3f);_=source.Range(duration-.09f,duration);}
                    }
                    return count;
                }
                var prefix=NativeOriginalRandom.FromSnapshot(initial);int warmup=-1,predictedPositive=0;
                for(int n=0;n<NativeOriginalRandom.WordCount;n++)
                {
                    predictedPositive=Forecast(NativeOriginalRandom.FromSnapshot(prefix.Capture()));
                    if(predictedPositive>0){warmup=n;break;}_=prefix.Unit();
                }
                evidence.Add(new{phase="planned-stationary-source-prelude",car=car.SourceKey,warmup,predictedPositive,initial.Index,initialSha=RandomSha(initial)});
                Diagnostics("planned-stationary-source-prelude");
                Require(warmup>=0,"No legitimate positive fixture within one original RNG table.");
                var expectedPrefix=NativeOriginalRandom.FromSnapshot(initial);int initialAdmissions=sim.NativeDerailAdmissions;
                var sway=((Dictionary<TrainVehicle,NativeMemberSway>)(Field(sim,"_sways")??throw new InvalidDataException("No actual source sway owner.")))[car];
                for(int n=0;n<warmup;n++)
                {
                    float expectedSway=expectedPrefix.Unit();
                    try{callback.Invoke(sim,[manager.Train,state,new Func<IReadOnlyList<TrainVehicle>>(()=>manager.Members),car,0f]);}
                    catch(TargetInvocationException error)when(error.InnerException is not null){evidence.Add(new{phase="stationary-callback-exception",error=error.InnerException.ToString()});Diagnostics("stationary-callback-exception");throw error.InnerException;}
                    var after=nativeRandom.CaptureOriginal();bool matches=after is not null&&RandomSha(after)==RandomSha(expectedPrefix.Capture());
                    evidence.Add(new{phase="actual-stationary-source-prelude",iteration=n,expectedSway,randomIndex=after?.Index,randomSha=RandomSha(after),matches,sway.P0,sway.P1,sway.P2,sway.P5});
                    if(!matches||sim.NativeDerailAdmissions!=initialAdmissions){Diagnostics("stationary-source-prelude-drift");throw new InvalidDataException("Real stationary SecondPost did not consume exactly its original sway draw without admission.");}
                }
                Check("finite stationary source callbacks preserve exact shared RNG and admit no car",sim.NativeDerailAdmissions==initialAdmissions&&RandomSha(nativeRandom.CaptureOriginal())==RandomSha(expectedPrefix.Capture()),"callbacks="+warmup+" predictedStrikes="+predictedPositive);
                car.Dynamics.NativeForce.Pipeline.Motion.Momentum=car.Dynamics.NativeMassKg*speed;car.SourceGeometry.Motion.MomentumKgMps=car.Dynamics.NativeForce.Pipeline.Motion.Momentum;car.BodyDynamics.Speed=car.BodyDynamics.WheelSpeed=speed;sim.PublishMotionSamples();
                // Actual source contact samples prime original FX direction before
                // the registered original SecondPost callback admits the car.
                ground.Advance(sim,0);ResumeShell("actual registered derail SecondPost");_nativeSession!.BeforeFrame(0,_gslHost!.States);int prior=sim.NativeDerailAdmissions;
                var rngBefore=nativeRandom.CaptureOriginal();var forecast=rngBefore is null?null:NativeOriginalRandom.FromSnapshot(rngBefore);var gates=new List<object>();int predictedStrikes=0;
                float? swayDraw=forecast?.Unit(); // original step17 precedes ground admission
                if(forecast is not null)foreach(int part in NativeBogieGroundTransition.LogicalBogies(car.SourceParts))
                {
                    // Float overload is mandatory: integer Range(0,1) truncates.
                    float gate=forecast.Range(0f,1f);int points=PointCount(car,part);int strikes=gate<.2f?points:0;predictedStrikes+=strikes;
                    for(int i=0;i<strikes;i++){float duration=forecast.Range(.1f,.3f);_=forecast.Range(duration-.09f,duration);}
                    gates.Add(new{part,gate,points,predictedStrikes=strikes});
                }
                long drawsBefore=ground.RandomDraws,updatesBefore=ground.Updates,emittedBefore=ground.Sparks.Emitted;
                evidence.Add(new{phase="before-callback",car=car.SourceKey,parts=Parts(car),randomIndex=rngBefore?.Index,randomSha=RandomSha(rngBefore),swayDraw,gates,predictedStrikes});
                Diagnostics("before-callback");
                try{callback.Invoke(sim,[manager.Train,state,new Func<IReadOnlyList<TrainVehicle>>(()=>manager.Members),car,0f]);}
                catch(TargetInvocationException error)when(error.InnerException is not null){evidence.Add(new{phase="callback-exception",car=car.SourceKey,error=error.InnerException.ToString(),parts=Parts(car)});Diagnostics("callback-exception");throw error.InnerException;}
                PauseShell("retain live native sparks for actual GPU draw");
                Check("actual source SecondPost admits car "+car.SourceKey,sim.NativeDerailAdmissions==prior+1&&sim.DerailState(car).Read()&&sim.TryGetNativeOffTrack(car,out _),"angle="+input.Angle+" declaredMomentumSpeed="+speed);
                var rngAfter=nativeRandom.CaptureOriginal();
                evidence.Add(new{phase="after-callback",car=car.SourceKey,angle=input.Angle,declaredCachedSpeed=speed,admissions=sim.NativeDerailAdmissions,pending=ground.Emissions.Count,
                    randomDraws=ground.RandomDraws-drawsBefore,updates=ground.Updates-updatesBefore,emitted=ground.Sparks.Emitted-emittedBefore,parts=Parts(car),
                    randomIndex=rngAfter?.Index,randomSha=RandomSha(rngAfter),predictedStrikes,forecastAfterIndex=forecast?.Capture().Index,
                    forecastMatches=forecast is not null&&rngAfter is not null&&RandomSha(forecast.Capture())==RandomSha(rngAfter)});
                Diagnostics("after-callback");
                Check("one actual moving SecondPost follows sway plus ground RNG forecast",ground.Sparks.Emitted-emittedBefore==predictedStrikes&&predictedStrikes==predictedPositive&&rngAfter is not null&&forecast is not null&&RandomSha(forecast.Capture())==RandomSha(rngAfter),"predicted="+predictedStrikes+" emitted="+(ground.Sparks.Emitted-emittedBefore));
                if(ground.Sparks.Owners.Any(pair=>pair.Key.Vehicle==car.SourceKey&&pair.Value.Strikes.Count>0)){target=car;targetTrain=manager.Train;break;}
            }
            Diagnostics(target is null?"no-positive-eligible-source-spark":"positive-source-spark");
            Require(target is not null,"No positive spark from the exact nonempty source-attachment candidates; native-sparks118-diagnostics.json retains part/RNG/callback causes.");
            emitted=ground.Sparks.Emitted;Require(emitted>0,"Actual ground emitter supplied no strikes.");
            var body=sim.EnsureNativeRigidHistory(target!).Body;long steps=body.Steps;sim.AdvanceNativeOffTrack(target!,1f/60);
            Check("admitted real body runs original rigid/terrain solver",body.Steps==steps+1);
            _nativeSession!.AfterFrame(0);UpdateNativeSparks();
            Check("actual headless-safe AfterFrame consumes emitted history",ground.Emissions.Count==0&&ground.DrainedEmissions>=emitted);
            Check("Window bridge receives actual native descriptors",_renderer!.NativeSparks.Count>0&&_renderer.NativeSparks.SequenceEqual(ground.Sparks.DrawRows));
            var row=_renderer.NativeSparks.First(r=>r.Vehicle==target!.SourceKey);var point=NativeNormalReadback.RenderPosition(row.Point);
            _driverCameraMode="Free roaming view";TeleportCamera(point,new Vector3(10,5,10));changedAt=_shellFrame;
        });
        Step("wait actual live spark GPU draw",done:()=>Later()&&_renderer!.NativeSparkQuadsDrawn>0);
        Step("verify actual source spark GPU resources and buffer",()=>Gpu("live"));
        if(Environment.GetEnvironmentVariable("TRAINZLAB_SPARK_CAPTURE118")=="1")
            Step("capture one actual live source spark frame",()=>_shellPendingCapture="native-sparks118-live",()=>_shellPendingCapture is null);
        Step("age actual source sparks while preserving world positions",()=>
        {
            var ground=Ground();var before=ground.Sparks.DrawRows.ToArray();ground.Advance(_sim!,.02f);UpdateNativeSparks();
            Check("source age changes alpha without dragging derailed world points",before.Length==ground.Sparks.DrawRows.Count&&before.Zip(ground.Sparks.DrawRows).All(pair=>pair.First.Point==pair.Second.Point&&pair.First.Direction==pair.Second.Direction&&pair.Second.Alpha==NativeSparkGeometry.AlphaByte(1f+.02f*-5f)));
            changedAt=_shellFrame;
        });
        Step("wait actual faded source spark GPU draw",done:()=>Later()&&_renderer!.NativeSparkQuadsDrawn>0);
        Step("verify actual faded spark GPU buffer",()=>Gpu("aged"));
        if(Environment.GetEnvironmentVariable("TRAINZLAB_SPARK_LIFETIME121")=="1")
        {
        Step("source lifetime retires actual strikes without destroying logical owners",()=>
        {
            var ground=Ground();int owners=ground.Sparks.OwnerCount,live=ground.Sparks.StrikeCount;long retired=ground.Sparks.Retired,emittedBefore=ground.Sparks.Emitted;
            Require(live>0,"Lifetime check requires real admitted source strikes.");
            var frozen=ground.Sparks.DrawRows.ToArray();ground.Advance(_sim!,0);UpdateNativeSparks();
            Check("zero elapsed source age neither retires nor moves existing strikes",ground.Sparks.StrikeCount==live&&ground.Sparks.Retired==retired&&ground.Sparks.DrawRows.SequenceEqual(frozen));
            // Explicit age input to the real Bogey receiver. The paused world
            // clock is unchanged: this isolates original alpha<=0 retirement.
            ground.Advance(_sim!,.21f);UpdateNativeSparks();
            Check("original alpha lifetime retires actual emitted strikes exactly once",ground.Sparks.StrikeCount==0&&ground.Sparks.Retired==retired+live&&ground.Sparks.Emitted==emittedBefore&&ground.Sparks.OwnerCount==owners);
            Check("actual Window bridge has no expired source spark descriptors",_renderer!.NativeSparks.Count==0&&ground.Sparks.DrawRows.Count==0);
            ground.Advance(_sim!,0);UpdateNativeSparks();
            Check("empty lifetime update cannot reemit or retire a strike twice",ground.Sparks.StrikeCount==0&&ground.Sparks.Retired==retired+live&&ground.Sparks.Emitted==emittedBefore);
            evidence.Add(new{phase="actual-alpha-lifetime",live,owners,retiredBefore=retired,retiredAfter=ground.Sparks.Retired,ground.Sparks.Emitted,clock=_sim!.FrameTime.Seconds});changedAt=_shellFrame;
        });
        Step("wait actual Renderer stops submitting lifetime-expired quads",done:()=>Later()&&_renderer!.NativeSparkQuadsDrawn==0);
        }
        Step("release actual manager unregisters spark visibility before destructor",()=>
        {
            var ground=Ground();int live=ground.Sparks.StrikeCount;Require(live>0||Environment.GetEnvironmentVariable("TRAINZLAB_SPARK_LIFETIME121")=="1","Live unregister case requires actual unexpired source strikes.");int deferred=_sim!.ReleaseManager(targetTrain!);ground.Advance(_sim,0);UpdateNativeSparks();
            Check("actual manager release retains deferred FX ownership",deferred>0&&ground.Sparks.StrikeCount==live&&ground.Sparks.Owners.Any(pair=>pair.Key.Vehicle==target!.SourceKey));
            Check("Window stops drawing actual unregistered vehicle sparks",!_renderer!.NativeSparks.Any(row=>row.Vehicle==target!.SourceKey));changedAt=_shellFrame;
        });
        Step("wait real Renderer no longer submits retired manager sparks",done:()=>Later()&&_renderer!.NativeSparkQuadsDrawn==_renderer.NativeSparks.Count);
        Step("actual source destructor retires its logical Bogey FX",()=>
        {
            var ground=Ground();int before=ground.Sparks.OwnerCount;int logical=NativeBogieGroundTransition.LogicalBogies(target!.SourceParts).Count;
            _sim!.EraseDeferredVehicle(target);UpdateNativeSparks();
            Check("actual410bbc destructor removes the precise logical FX owners",ground.Sparks.OwnerCount==before-logical&&!ground.Sparks.Owners.Keys.Any(key=>key.Vehicle==target.SourceKey));
            Check("actual post-retirement GL state has no error",GL.GetError()==ErrorCode.NoError);
            Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"native-sparks118-gpu.json"),JsonSerializer.Serialize(new{process=Environment.ProcessId,assembly=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location))).ToLowerInvariant(),initialOwners,emitted,elapsedSeconds=timer.Elapsed.TotalSeconds,evidence,
                qualification="Actual authored-profile Window/source world: declared stationary source-update prelude planned from readonly original RNG snapshot, then consistent physical momentum/cached FirstPost speed; one registered original moving SecondPost, real native ground attachments/shared RNG/admission/rigid solver, actual descriptor/Window bridge, real shader/texture/VBO/draw and source aging/alpha-lifetime/deferred logical-owner retirement. No injected drawrows, generic sprites, natural driving trajectory, ordinarysave/cold, matched original raster or audible parity claim."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
