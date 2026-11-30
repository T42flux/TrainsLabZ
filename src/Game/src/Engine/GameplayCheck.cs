using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Focused gameplay regressions; these are port checks, not native parity evidence.</summary>
public static class GameplayCheck
{
    public static int Run(string assetsDir, string outDir, bool switchesOnly = false)
    {
        Directory.CreateDirectory(outDir);
        var rows = new List<object>(); bool pass = true;
        void Check(string name, bool ok, object detail)
        { rows.Add(new { name, pass = ok, detail }); pass &= ok; Console.WriteLine($"gameplay: {(ok ? "PASS" : "FAIL")} {name}: {JsonSerializer.Serialize(detail)}"); }
        var network = new TrackNetwork(new TrackData {
            Vertices = [0,0,0, 0,0,-100, -80,0,60, 80,0,60, -100,0,4, 100,0,4],
            Edges = [0,1, 0,2, 0,3, 4,5], Junctions = [] }, smoothSampling:false);
        var sim = new TrainSim(network);
        Train Park(int edge, float s, float length) => new(network) {
            Name="regression", ConsistIndex=0, BindProjectionError=0, BindReconstructionError=0,
            Vehicles=[new TrainVehicle { Name="regression", Length=length, Reversed=false,
                Pose=new TrackPose {Edge=edge,S=s,Dir=1}, Spec=TrainPhysicsCatalog.Fallback("regression") }] };
        sim.Trains.Add(Park(3,100,20));
        Check("parallel track does not lock points", !sim.IsVertexLockedByAnyTrain(0), "wagon 4m away on disconnected parallel track");
        sim.Trains.Clear(); sim.Trains.Add(Park(0,20,20));
        Check("body near points locks", sim.IsVertexLockedByAnyTrain(0), "centre 20m away; body enters 12m protection span");
        sim.Trains.Clear(); sim.Trains.Add(Park(0,70,20));
        Check("far vehicle on same edge does not lock", !sim.IsVertexLockedByAnyTrain(0), "centre 70m away on 100m edge");
        using var overlay = new JunctionOverlay();
        var camera = new Camera(new(30,30,30),0,0); camera.LookAt(Vector3.Zero);
        overlay.Build(network,null,null,camera,1600,900,true);
        int selected=network.GetSwitchDirection(0,0);
        List<JunctionOverlay.Arrow> built=overlay.Arrows.Where(a=>a.Vertex==0).ToList();
        static float Constrained(JunctionOverlay.Arrow a, Camera c) => MathF.Abs(Vector3.Dot(
            Vector3.Normalize(a.Quad[1]-a.Quad[0]),c.Forward));
        bool upright=built.Count>=2 && built.All(a=>
            MathF.Abs(a.BaseAnchor.Y-JunctionOverlay.GroundClearance)<1e-3f &&
            Constrained(a,camera)<.001f &&
            MathF.Abs((a.Quad[1]-a.Quad[0]).Length-JunctionOverlay.BillboardHeight)<0.02f &&
            MathF.Abs((a.Quad[3]-a.Quad[0]).Length-JunctionOverlay.BillboardWidth)<0.02f);
        Check("junction billboards retain their constrained camera-facing axis",upright,
            new{arrows=built.Count,height=JunctionOverlay.BillboardHeight,
                width=JunctionOverlay.BillboardWidth});
        camera.Position=new(-30,30,-30); camera.LookAt(Vector3.Zero);
        overlay.Build(network,null,null,camera,1600,900,true);
        List<JunctionOverlay.Arrow> rebuilt=overlay.Arrows.Where(a=>a.Vertex==0).ToList();
        bool reoriented=rebuilt.Count==built.Count && built.All(b=>{
            JunctionOverlay.Arrow? a=rebuilt.FirstOrDefault(x=>x.Edge==b.Edge);
            if(a is null || Constrained(a,camera)>=.001f) return false;
            float moved=0f;
            for(int i=0;i<4;i++) moved=MathF.Max(moved,(a.Quad[i]-b.Quad[i]).Length);
            return moved>0.01f;});
        Check("orbit recomputes constrained billboards and keeps selection",
            reoriented && network.GetSwitchDirection(0,0)==selected,
            new{rebuilt=rebuilt.Count,facesCamera=rebuilt.All(a=>Constrained(a,camera)<.001f),
                selectedBefore=selected,selectedAfter=network.GetSwitchDirection(0,0)});
        var first=overlay.Arrows.First(a=>a.Vertex==0);
        var fixedGeometry=overlay.Arrows.Where(a=>a.Vertex==0).ToDictionary(a=>a.Edge,a=>a.ScreenQuad.ToArray());
        bool everyBranchPickable=overlay.Arrows.All(a=>overlay.TryHit(a.HitPoint,out var hit) && hit.Edge==a.Edge);
        Check("every displayed switch branch has its own hit lane",everyBranchPickable,new{arrows=overlay.Arrows.Count});
        network.ToggleJunction(first.Vertex,first.Incoming);
        overlay.Build(network,null,null,camera,1600,900,true);
        float toggleMotion=overlay.Arrows.Max(a=>a.ScreenQuad.Select((p,i)=>(p-fixedGeometry[a.Edge][i]).Length).Max());
        Check("switch toggle changes colour without moving controls",toggleMotion<.01f,new{maxCornerMotionPixels=toggleMotion});
        var stale=overlay.Arrows.First(a=>a.Selected);
        network.ToggleJunction(stale.Vertex,stale.Incoming);
        int liveBefore=network.GetSwitchDirection(stale.Vertex,stale.Incoming);
        bool staleActivated=JunctionOverlay.Activate(network,null,stale,out _);
        Check("tap uses live selection rather than previous frame",staleActivated && network.GetSwitchDirection(stale.Vertex,stale.Incoming)==stale.BranchIndex,new{liveBefore,clicked=stale.BranchIndex,after=network.GetSwitchDirection(stale.Vertex,stale.Incoming)});
        overlay.Build(network,null,null,camera,1600,900,true);
        first=overlay.Arrows.First(a=>a.Vertex==0);
        var other=overlay.Arrows.First(a=>a.Vertex==0 && a.Edge!=first.Edge);
        var tap=new JunctionTap();
        tap.Begin(first,first.HitPoint);tap.Move(first.HitPoint+new Vector2(8,0));tap.Move(first.HitPoint);
        Check("drag returning to arrow does not switch",tap.Release(first,first.HitPoint) is null,"5px drag threshold; no press-time activation");
        tap.Begin(first,first.HitPoint);
        Check("release on different branch does not switch",tap.Release(other,first.HitPoint) is null,"same junction, different edge");
        tap.Begin(first,first.HitPoint);
        Check("stationary tap accepts same arrow",tap.Release(first,first.HitPoint)==first,"release-time activation");
        Check("transparent sprite corners do not claim a switch tap",
            overlay.Arrows.All(a=>!a.Hits(Vector2.Lerp(a.ScreenQuad[0],a.ScreenQuad[2],.01f))),
            "alpha silhouette from the rendered arrow texture");
        var staleRed=overlay.Arrows.First(a=>!a.Selected);
        network.SetSwitchDirection(staleRed.Vertex,staleRed.Incoming,staleRed.BranchIndex);
        bool liveToggle=JunctionOverlay.Activate(network,null,staleRed,out _);
        Check("stale red control cycles when live state is green",liveToggle &&
            network.GetSwitchDirection(staleRed.Vertex,staleRed.Incoming)!=staleRed.BranchIndex,
            new{clicked=staleRed.BranchIndex,after=network.GetSwitchDirection(staleRed.Vertex,staleRed.Incoming)});
        if (switchesOnly)
        {
            File.WriteAllText(Path.Combine(outDir,"switch-check.json"), JsonSerializer.Serialize(new{pass,checks=rows},new JsonSerializerOptions{WriteIndented=true}));
            return pass ? 0 : 1;
        }
        var free=new Camera(new(0,20,0),.3f,-.5f);Vector3 start=free.Position;float yaw=free.Yaw,pitch=free.Pitch;
        free.PanScreen(30,10,.1f);
        Check("free camera pan holds heading and altitude",free.Yaw==yaw && free.Pitch==pitch && free.Position.Y==start.Y && free.Position!=start,"drag pan");
        start=free.Position;free.ApplyMouseDelta(30,10);
        Check("free camera rotation holds position",free.Position==start && free.Yaw!=yaw,"mouse rotate");
        Check("default mouse roaming button is right",TerrainNavigation.UsesDragButton(true,false) && !TerrainNavigation.UsesDragButton(false,false),"WASD camera consumer removed; primary touch uses hold delay");
        Check("optional left-button setting",TerrainNavigation.UsesDragButton(false,true) && !TerrainNavigation.UsesDragButton(true,true),"configured mouse button");
        var vertices=new float[73*73*9];var triangles=new List<uint>();
        for(int z=0;z<73;z++)for(int x=0;x<73;x++)
        { int v=(z*73+x)*9;vertices[v]=x;vertices[v+1]=x*.5f+z*.25f;vertices[v+2]=z;
          if(x<72 && z<72){uint a=(uint)(z*73+x);triangles.AddRange([a,a+1,a+73,a+1,a+74,a+73]);} }
        var terrain=new TerrainData {Vertices=vertices,Indices=triangles.ToArray(),Sections=[new SectionInfo{VertexStart=0,VertexCount=73*73,IndexStart=0}]};
        var navigation=new TerrainNavigation(terrain);
        bool picked=navigation.Pick(new(20,100,20),-Vector3.UnitY,200,out var target);
        Check("compass picks hill instead of train elevation",picked && Math.Abs(target.Y-15)<.0001f,new{target=new[]{target.X,target.Y,target.Z}});
        Check("sky ray invents no ground target",!navigation.Pick(new(20,100,20),Vector3.UnitY,200,out _),"upward ray has no terrain hit");
        Check("oblique terrain ray",navigation.Pick(new(10,40,10),new(1,-2,0),200,out var oblique) && Math.Abs(oblique.Y-(oblique.X*.5f+oblique.Z*.25f))<.001f,new{oblique=new[]{oblique.X,oblique.Y,oblique.Z}});
        free=new Camera(new(20,35,20),0,-.5f);start=free.Position;yaw=free.Yaw;pitch=free.Pitch;
        navigation.Pan(free,ref target,0,10,1);
        Check("pan follows hill and keeps heading",target==new Vector3(30,20,20) && free.Position==new Vector3(30,40,20) && free.Yaw==yaw && free.Pitch==pitch,new{target=new[]{target.X,target.Y,target.Z},camera=new[]{free.Position.X,free.Position.Y,free.Position.Z}});
        Vector3 ground=navigation.SurfacePoint(new(40,0,20));
        Check("compass ring conforms to hill",Math.Abs(ground.Y-25.15f)<.001f,new{ground=new[]{ground.X,ground.Y,ground.Z}});
        start=free.Position;navigation.Pan(free,ref target,0,1000,1);
        Check("pan stops at loaded terrain boundary",free.Position==start,"no invented plane");
        free=new Camera(new(20,35,20),0,-.5f);start=free.Position;
        target=new(40,25,20);
        navigation.MoveToward(free,target,.1f);
        Check("held stationary pointer moves toward selected section",free.Position.X>start.X,"held button, no mouse delta, hill target x=40");
        Check("held movement preserves terrain clearance and pitch",Math.Abs(free.Position.Y-(free.Position.X*.5f+free.Position.Z*.25f)-20)<.001f && free.Pitch==-.5f,free.Position.ToString());
        target=new(24,24,48);yaw=free.Yaw;start=free.Position;
        navigation.MoveToward(free,target,.1f);
        Check("retargeted cursor turns horizontally and moves toward new section",free.Position.Z>start.Z && free.Yaw>yaw && free.Pitch==-.5f,free.Position.ToString());
        free=new Camera(new(20,35,20),3.13f,-.5f);target=new(19,14.5f,20);
        navigation.MoveToward(free,target,.1f);
        Check("arrival does not overshoot selected section",free.Position.X==19 && free.Position.Z==20,free.Position.ToString());
        start=free.Position;navigation.MoveToward(free,target,.1f);
        Check("stationary target stops at arrival",free.Position==start,"no repicking from camera motion");
        free=new Camera(new(20,35,20),-3.13f,-.5f);target=new(10,10,20);
        navigation.MoveToward(free,target,.1f);
        Check("horizontal turning takes shortest path across wrap",Math.Abs(free.Yaw+3.13f)<.02f,free.Yaw);
        var hold=new PointerHold();hold.Begin(true);hold.Update(true,.1f);
        Check("quick touch remains a tap",!hold.Active,"100ms primary pointer");
        hold.Update(true,.21f);
        Check("touch hold activates without pointer movement",hold.Active,"310ms primary pointer");
        hold.Update(false,1);
        Check("release cancels touch hold immediately",!hold.Active,"no movement after release");
        hold.Begin(false);
        Check("right mouse hold activates immediately",hold.Active,"no drag threshold");
        hold.Cancel();Check("focus or modal cancellation stops hold",!hold.Active,"same cancel path as window");
        free=new Camera(new(20,35,20),0,-.5f);start=free.Position;
        navigation.MoveToward(free,new(1000,0,1000),.1f);
        Check("outside terrain destination invents no plane",free.Position==start,"invalid pick");
        navigation.MoveToward(free,new(60,35,20),10);
        Check("long frame cannot teleport camera",(free.Position-start).X<=4.001f,"100ms movement-step cap");
        Check("pause glow follows original measured two-second cycle",
            MathF.Abs(TrainzLabWindow.PauseGlowAlpha(0)-TrainzLabWindow.PauseGlowAlpha(2))<.0001f &&
            TrainzLabWindow.PauseGlowAlpha(1)>.99f && TrainzLabWindow.PauseGlowAlpha(0)<.001f &&
            Enumerable.Range(0,240).All(i=>TrainzLabWindow.PauseGlowAlpha(i/60.0) is >=0f and <=1f),
            "Original17-49-57 recording62.5..69.5s:30fps sine fit2.005s; envelope multiplies recovered glow alpha");
        SceneAssets assets=AssetLoader.Load(assetsDir,"british-midlands");
        string oracle=Path.Combine(TrainzLab.Program.ResolveJaLabDir(assetsDir),"out","v67-followup","native-limits.json");
        using(var native=JsonDocument.Parse(File.ReadAllText(oracle)))
            foreach(var row in native.RootElement.GetProperty("cases").EnumerateArray())
                Check("original legacy limit conversion",NativeEngineLimits.Acceleration(row.GetProperty("rawAccel").GetSingle(),row.GetProperty("build").GetSingle())==row.GetProperty("runtimeAccel").GetSingle() &&
                    NativeEngineLimits.Deceleration(row.GetProperty("rawDecel").GetSingle(),row.GetProperty("build").GetSingle())==row.GetProperty("runtimeDecel").GetSingle(),row.Clone());
        var class37=TrainPhysicsCatalog.Resolve("BR Class 37 blue 1").Engine!;
        Check("Class 37 original loader limits",class37.MaxAccelLbf==15750 && class37.MaxDecelLbf==40500 && class37.RawMaxAccelLbf==3500 && class37.RawMaxDecelLbf==9000,
            new{class37.RawMaxAccelLbf,class37.RawMaxDecelLbf,class37.MaxAccelLbf,class37.MaxDecelLbf,class37.TrainzBuild});
        var resolved=ConsistLayout.Resolve(assets.Consists,assets.Meshes);
        var real=TrainSim.Build(TrackNetwork.CreateSimNetwork(assets),resolved);
        foreach(var train in real.Trains)
        {
            // The British session legitimately contains brake-only rakes (ZHV
            // Mineral Wagon 1/5): the source data marks every car powered:false
            // and its engine spec is the maxspeed-0 "Default Wagon Generic", so
            // the consist derives 0 traction. The authored-limit and full-DCC
            // rules describe powered consists; an unpowered consist is classified
            // and its behaviour asserted instead of silently skipping the rows.
            bool unpowered=train.Physics.PoweredCount==0;
            var cars=train.Vehicles.Select(v=>new {v.Name,v.Spec.Source,v.Spec.Powered,limit=v.Spec.Engine?.MaxSpeedMps}).ToList();
            if(unpowered)
                Check("unpowered consist: "+train.Name+" — skipped powered authored-limit rule; asserted no powered vehicle",
                    train.Vehicles.All(v=>v.Spec.Source!="fallback") && train.Vehicles.All(v=>!v.Spec.Powered) &&
                    train.Vehicles.All(v=>v.Spec.Engine is null || v.Spec.Engine.MaxSpeedMps<=0.1f) &&
                    train.Physics.PoweredCount==0 && train.Physics.TractiveLimitN<=1e-3f && !train.Physics.HasTraction &&
                    MathF.Abs(train.MaxSpeedMps-Train.MaxSpeedMetresPerSecond)<=1e-3f,
                    new { classification="unpowered-brake-only", poweredVehicles=train.Physics.PoweredCount, vehicles=train.Vehicles.Count,
                        tractionLimitN=train.Physics.TractiveLimitN, brakeForceFullN=train.Physics.BrakeForceFullN,
                        skippedRule="authored limit: "+train.Name,
                        why="no vehicle is powered; the consist limit is the 100 kph port fallback, not an authored limit",
                        portFallbackLimitKph=train.MaxSpeedMps*3.6f,
                        cars=train.Vehicles.Select(v=>new {v.Name,v.Spec.Source,v.Spec.Powered,engine=v.Spec.EngineKuid,limit=v.Spec.Engine?.MaxSpeedMps}) });
            else
                Check("authored limit: "+train.Name, train.MaxSpeedMps>100/3.6f && train.Vehicles.All(v=>v.Spec.Source!="fallback"),
                    new { limitKph=train.MaxSpeedMps*3.6f, cars });
            // Remove route stops, other trains and gradients to isolate the controller.
            var flat=new TrackNetwork(new TrackData { Vertices=[0,0,0,0,0,100000],Edges=[0,1],Junctions=[] },false);
            var driven=new Train(flat) { Name=train.Name,ConsistIndex=0,BindProjectionError=0,BindReconstructionError=0,
                Vehicles=train.Vehicles.Select((v,i)=>new TrainVehicle {Name=v.Name,Length=v.Length,Reversed=v.Reversed,Spec=v.Spec,Pose=new TrackPose{Edge=0,S=50000+i*30,Dir=1}}).ToList() };
            var world=new TrainSim(flat);world.Trains.Add(driven);TrainPhysics.Recompute(driven);
            driven.PlaceFrontAt(new TrackPose{Edge=0,S=50000,Dir=1});
            var gaps=driven.Vehicles.Select((v,i)=>i==0?0f:v.Pose.S-driven.Vehicles[i-1].Pose.S).ToArray();
            driven.TryManualCommand(1,false,out _);
            for(int frame=0;frame<450*60;frame++)world.Advance(1/60f);
            bool coal=train.Name=="UK Coal Class 37";
            if(unpowered)
            {
                // No traction force may appear, the rake may not accelerate and
                // the coupled spacing laid out by PlaceFrontAt must survive the
                // full-DCC hold (it stays one rake, it does not roll away).
                float worstGapDelta=0f;
                for(int k=1;k<driven.Vehicles.Count;k++)
                    worstGapDelta=MathF.Max(worstGapDelta,MathF.Abs(driven.Vehicles[k].Pose.S-driven.Vehicles[k-1].Pose.S-gaps[k]));
                Check("unpowered consist: "+train.Name+" — skipped powered DCC rule; asserted full DCC leaves it stationary and coupled",
                    MathF.Abs(driven.SpeedKmh)<0.01f && MathF.Abs(driven.Physics.LastTractionN)<=1e-3f &&
                    driven.Physics.TractiveLimitN<=1e-3f && !driven.Physics.HasTraction &&
                    driven.Vehicles.Count==train.Vehicles.Count && worstGapDelta<1e-3f,
                    new { classification="unpowered-brake-only", skippedRule="full DCC exceeds 100kph: "+train.Name,
                        speedKph=driven.SpeedKmh, targetKph=driven.MaxSpeedMps*3.6f, seconds=450,
                        tractionN=driven.Physics.LastTractionN, brakeN=driven.Physics.LastBrakeN,
                        resistanceN=driven.Physics.LastResistanceN, staticHoldN=driven.Physics.StaticHoldN,
                        worstCoupledGapDeltaM=worstGapDelta });
            }
            else
            {
                Check((coal?"loaded Class 37 starts and accelerates: ":"full DCC exceeds 100kph: ")+train.Name, coal?driven.SpeedKmh>50:driven.SpeedKmh>100,
                    new { speedKph=driven.SpeedKmh, targetKph=driven.MaxSpeedMps*3.6f, seconds=450, driven.Physics.LastTractionN, driven.Physics.LastBrakeN,driven.Physics.LastResistanceN,driven.Physics.StaticHoldN });
                if(coal)
                {
                    float loadedSpeed=driven.SpeedKmh;
                    driven.Vehicles.RemoveRange(1,driven.Vehicles.Count-1);TrainPhysics.Recompute(driven);
                    for(int frame=0;frame<450*60;frame++)world.Advance(1/60f);
                    Check("Class 37 light engine reaches its authored speed",driven.SpeedKmh>143 && driven.SpeedKmh>loadedSpeed,new{loadedSpeed,lightSpeed=driven.SpeedKmh});
                    driven.TryManualCommand(0,true,out _);
                    for(int frame=0;frame<90*60;frame++)world.Advance(1/60f);
                    Check("Class 37 stops after drive demand",driven.Speed<.01f,new{speed=driven.SpeedKmh});
                }
            }
        }
        File.WriteAllText(Path.Combine(outDir,"gameplay.json"),JsonSerializer.Serialize(new {pass,checks=rows},new JsonSerializerOptions{WriteIndented=true}));
        return pass?0:1;
    }
}
