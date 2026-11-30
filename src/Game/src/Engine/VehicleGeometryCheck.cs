using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static class VehicleGeometryCheck
{
    public static int Run(string assetsDir,string output)
    {
        Directory.CreateDirectory(output);
        var checks=new List<object>();int passed=0,failed=0;
        void Check(string name,bool ok,object detail)
        {if(ok)passed++;else failed++;checks.Add(new{name,ok,detail});}
        string oraclePath=Path.Combine(Program.ResolveJaLabDir(assetsDir),"out/record89/research/contact-oracle.json");
        using(var oracle=JsonDocument.Parse(File.ReadAllText(oraclePath)))
            foreach(var row in oracle.RootElement.GetProperty("rows").EnumerateArray())
            {
                var (a,b)=OriginalVehicleContacts.Resolve(row.GetProperty("attachments"));
                Check("ARM89 independent missing-contact fallback",
                    a.Z==row.GetProperty("contact0Z").GetSingle() && b.Z==row.GetProperty("contact1Z").GetSingle(),
                    new{contact0=a.Z,contact1=b.Z});
            }
        Vector3 Nose(VehicleTrackGeometry.Frame f)=>Vector3.TransformVector(Vector3.UnitZ,f.Rotation);
        // Analytical fixture: two bogies straddle a turn and a gradient.
        // The centre tangent is flat +Z; the front bogie must point uphill +X.
        var network=new TrackNetwork(new TrackData{Vertices=[0,0,-20,0,0,0,20,10,0],Edges=[0,1,1,2],Junctions=[]},false);
        var support=new VehicleRailSupport(network,.2f);
        var geometry=new VehicleTrackGeometry(network,support);
        var pose=new TrackPose{Edge=0,S=18,Dir=1};
        var parts=new List<ConsistPartData>{
            new(){Name="front",IsBogey=true,Offset=new(0,.5f,6)},
            new(){Name="rear",IsBogey=true,Offset=new(0,.5f,-6)}};
        var front=geometry.Bogie(pose,1,parts[0].Offset);
        var rear=geometry.Bogie(pose,1,parts[1].Offset);
        var body=geometry.Body(pose,1,parts);
        Check("front bogie independently turns and pitches",(Nose(front)-new Vector3(2,1,0).Normalized()).Length<1e-5,
            new{nose=Nose(front).ToString()});
        Check("rear bogie remains on flat approach",(Nose(rear)-Vector3.UnitZ).Length<1e-5,Nose(rear).ToString());
        Vector3 RailContact(float offset)=>support.Position(network.PositionAt(network.Advance(pose,offset)),network.Advance(pose,offset));
        Check("body orientation uses rail contacts, independent of mesh attachment height",
            (Nose(body)-(RailContact(6)-RailContact(-6)).Normalized()).Length<1e-5,
            new{body=body.Position.ToString()});
        var asymmetric=new List<ConsistPartData>{
            new(){Name="bogey0_0",IsBogey=true,Offset=new(3,4,9)},
            new(){Name="bogey1_0",IsBogey=true,Offset=new(-2,1,-6)}};
        var asymmetricBody=geometry.Body(pose,1,asymmetric);
        Vector3 asymmetricExpected=RailContact(-6)+(RailContact(9)-RailContact(-6))*.4f;
        Check("asymmetric curved contacts interpolate at authored body origin",
            (asymmetricBody.Position-asymmetricExpected).Length<1e-5f,
            new{actual=asymmetricBody.Position.ToString(),expected=asymmetricExpected.ToString()});
        var bareContacts=new List<ConsistPartData>{
            new(){Name="body",OriginalContact0=new(0,0,9),OriginalContact1=new(0,0,-6)}};
        var withoutMeshes=geometry.Body(pose,1,bareContacts);
        Check("missing bogie meshes preserve body contacts without mesh X/Y contamination",
            (withoutMeshes.Position-asymmetricBody.Position).Length<1e-6f &&
            (Nose(withoutMeshes)-Nose(asymmetricBody)).Length<1e-6f,withoutMeshes.Position.ToString());
        foreach(var direction in new[]{Vector3.UnitZ,-Vector3.UnitZ,Vector3.UnitX,-Vector3.UnitX,
            new Vector3(2,1,3).Normalized(),new Vector3(-3,-1,2).Normalized()})
        {
            var anchor=new Vector3(1200,30,-900);
            var nativeFrame=NativeVehicleRenderPlacement.Body(anchor+direction*9,anchor-direction*6,9,-6);
            var nativeDirection=NativeVehicleRenderPlacement.ToNative(direction);
            var nativeQuaternion=NativeBodyOrientation.Look(-nativeDirection,new(0,0,1));
            Vector3 recoveredSide=NativeVehicleRenderPlacement.ToRender(
                NativeActorFrameRotation.Rotate(nativeQuaternion,Vector3.UnitX));
            Check("native/render basis conversion "+direction,
                (Nose(nativeFrame)-direction).Length<1e-5f &&
                (Vector3.TransformVector(Vector3.UnitX,nativeFrame.Rotation)-recoveredSide).Length<1e-5f &&
                (nativeFrame.Position-anchor).Length<.0002f,
                new{nose=Nose(nativeFrame).ToString(),position=nativeFrame.Position.ToString()});
        }
        // On the flat, the rear pivot is exactly 8 m before the corner.
        Check("authored vertical attachment retained",(rear.Position-new Vector3(0,.75f,-8)).Length<1e-5,rear.Position.ToString());
        var reversedFront=geometry.Bogie(pose,-1,parts[0].Offset);
        Check("reversed car front uses opposite attachment",(reversedFront.Position-rear.Position).Length<1e-5 &&
            (Nose(reversedFront)+Vector3.UnitZ).Length<1e-5,reversedFront.Position.ToString());
        Check("bogie sampling leaves centre pose unchanged",pose.Edge==0&&pose.S==18&&pose.Dir==1,pose.ToString());
        var flatNetwork=new TrackNetwork(new TrackData{Vertices=[0,0,-50,0,0,50],Edges=[0,1],Junctions=[]},false);
        var flatGeometry=new VehicleTrackGeometry(flatNetwork,new VehicleRailSupport(flatNetwork,.2f));
        var flatPose=new TrackPose{Edge=0,S=50,Dir=1};
        var pitchInputs=new NativeVehicleBodyInputs{PitchBasedOnSpeed=.02f};
        var pitched=flatGeometry.Body(flatPose,1,parts,pitchInputs,10);
        var opposite=flatGeometry.Body(flatPose,1,parts,pitchInputs,-10);
        Check("live speed pitch uses signed vehicle speed",
            Math.Abs(Nose(pitched).Y)>.1f && Math.Abs(Nose(pitched).Y+Nose(opposite).Y)<1e-6f,
            new{forward=Nose(pitched).ToString(),reverse=Nose(opposite).ToString()});
        var inheritedBogie=flatGeometry.Bogie(flatPose,1,parts[0].Offset,pitched);
        var inheritedExpected=pitched.Position+Vector3.TransformVector(parts[0].Offset,pitched.Rotation);
        Check("bogie translation inherits body while independent rotation follows flat rail",
            (inheritedBogie.Position-inheritedExpected).Length<1e-6f && Math.Abs(Nose(inheritedBogie).Y)<1e-6f,
            new{position=inheritedBogie.Position.ToString(),nose=Nose(inheritedBogie).ToString()});
        var contactCar=new TrainVehicle{Name="gradient fixture",Length=16,Reversed=true,Pose=pose,
            ContactFrontZ=6,ContactRearZ=-6,Spec=new VehiclePhysicsSpec{Name="gradient fixture",Source="fallback",MassKg=1000}};
        float expectedGrade=(network.PositionAt(network.Advance(pose,6))-network.PositionAt(network.Advance(pose,-6))).Normalized().Y;
        Check("physics gradient spans both contacts while centre tangent is flat",
            network.DirectionAt(pose).Y==0 && expectedGrade>.1f && Math.Abs(VehicleContactSpan.Sample(network,contactCar)-expectedGrade)<1e-7f,expectedGrade);
        var forceTrain=new Train(network){Name="gradient fixture",ConsistIndex=0,Vehicles=[contactCar],BindReconstructionError=0,BindProjectionError=0};
        forceTrain.RestoreSnapshot(1,0,0,false,false,false);TrainPhysics.Step(forceTrain,null,.01f);
        float forwardGravity=forceTrain.Physics.Vehicles[0].GradeN;
        Check("span gravity applied once per vehicle",Math.Abs(forwardGravity+1000*TrainPhysics.Gravity*expectedGrade)<.001f,forwardGravity);
        forceTrain.Reverse();TrainPhysics.Step(forceTrain,null,.01f);
        Check("travel reversal changes grade force sign",Math.Abs(forceTrain.Physics.Vehicles[0].GradeN+forwardGravity)<.001f,forceTrain.Physics.Vehicles[0].GradeN);
        contactCar.Reversed=false;
        Check("vehicle facing does not reverse physical gravity",Math.Abs(VehicleContactSpan.Sample(network,contactCar)-expectedGrade)<1e-7f,VehicleContactSpan.Sample(network,contactCar));
        var ordinalParts=new List<ConsistPartData>{
            new(){Name="bogey2_0",IsBogey=true,Offset=new(0,0,30)},
            new(){Name="bogey1_0",IsBogey=true,Offset=new(0,0,-6)},
            new(){Name="bogey0_0",IsBogey=true,Offset=new(0,0,6)}};
        var selected=VehicleContactSpan.Select(ordinalParts);
        Check("native bog0 and bog1 contacts take precedence over extra mesh extremes",
            selected.Front?.Name=="bogey0_0" && selected.Rear?.Name=="bogey1_0",new{front=selected.Front?.Name,rear=selected.Rear?.Name});
        var fallbackParts=new List<ConsistPartData>{
            new(){Name="body",OriginalContact0=new(0,0,9),OriginalContact1=new(0,0,-6)},
            new(){Name="bogey1_0",IsBogey=true,Offset=new(0,0,-6)},
            new(){Name="bogey2_0",IsBogey=true,Offset=new(0,0,30)}};
        var fallbackSelected=VehicleContactSpan.Select(fallbackParts);
        Check("missing bog0 uses original limit and retains bog1",
            fallbackSelected.Front?.Offset.Z==9 && fallbackSelected.Rear?.Offset.Z==-6,
            new{front=fallbackSelected.Front?.Offset.Z,rear=fallbackSelected.Rear?.Offset.Z});
        var fallbackBody=geometry.Body(pose,1,fallbackParts);
        var fallbackCar=new TrainVehicle{Name="missing contact fixture",Length=18,Reversed=true,Pose=pose,
            ContactFrontZ=9,ContactRearZ=-6};
        float fallbackGrade=VehicleContactSpan.Sample(network,fallbackCar);
        var supportedSpan=geometry.Bogie(pose,1,new(0,0,9)).Position-
            geometry.Bogie(pose,1,new(0,0,-6)).Position;
        var rawSpan=network.PositionAt(network.Advance(pose,9))-
            network.PositionAt(network.Advance(pose,-6));
        Check("fallback rendering and physics use the same longitudinal contacts",
            (Nose(fallbackBody)-supportedSpan.Normalized()).Length<1e-6f &&
            Math.Abs(fallbackGrade-rawSpan.Normalized().Y)<1e-6f,
            new{bodyGrade=Nose(fallbackBody).Y,physicsGrade=fallbackGrade});
        var deck=new DeckFixture();
        var deckNet=new TrackNetwork(new TrackData{Vertices=[0,0,-20,0,0,20],Edges=[0,1],Junctions=[]}){Turntables=deck};
        var deckGeometry=new VehicleTrackGeometry(deckNet,new VehicleRailSupport(deckNet,.2f));
        var deckPose=new TrackPose{Edge=0,S=20,Dir=1};
        foreach(float angle in new[]{0f,45,120,270})
        {
            deck.Angle=angle;
            var b=deckGeometry.Body(deckPose,1,parts);
            var f=deckGeometry.Bogie(deckPose,1,parts[0].Offset);
            var r=deckGeometry.Bogie(deckPose,1,parts[1].Offset);
            var direction=new Vector3(MathF.Sin(MathHelper.DegreesToRadians(angle)),0,MathF.Cos(MathHelper.DegreesToRadians(angle)));
            Check("rotating deck body/bogies "+angle,(Nose(b)-direction).Length<1e-5 &&
                Math.Abs(f.Position.Y-.75f)<1e-5 && Math.Abs(r.Position.Y-.75f)<1e-5 &&
                Math.Abs((f.Position-r.Position).Length-12)<1e-5,new{front=f.Position.ToString(),rear=r.Position.ToString()});
        }
        foreach(string map in AssetLoader.ListMaps(assetsDir))
        {
            var assets=AssetLoader.Load(assetsDir,map);
            var net=TrackNetwork.CreateSimNetwork(assets);var rail=new VehicleRailSupport(assets,net);
            var geom=new VehicleTrackGeometry(net,rail);
            var sim=TrainSim.Build(net,ConsistLayout.Resolve(assets.Consists,assets.Meshes));
            int bogies=0,differentYaw=0,differentGrade=0;float maxContactError=0;
            foreach(var train in sim.Trains)
                foreach(var vehicle in train.Vehicles)
                {
                    var src=assets.Consists[vehicle.SourceConsistIndex].Vehicles[vehicle.SourceVehicleIndex];
                    float sign=vehicle.Reversed?1:-1;
                    var before=vehicle.Pose;
                    float renderYaw=ConsistLayout.RenderYawDeg(train.WorldYawDeg(vehicle));
                    Check(map+": initial facing "+vehicle.Name,
                        VehicleTrackGeometry.NoseSign(net,before,renderYaw)==sign,new{renderYaw,sign});
                    var frame=geom.Body(before,sign,src.Parts);
                    bool finite=float.IsFinite(frame.Position.X)&&float.IsFinite(frame.Position.Y)&&float.IsFinite(frame.Position.Z);
                    Check(map+": body "+vehicle.Name,finite &&
                        Math.Abs(Nose(frame).Length-1)<1e-5 && vehicle.Pose.Equals(before),frame.Position.ToString());
                    var contacts=VehicleContactSpan.Select(src.Parts);
                    if(contacts.Front is {} c0 && contacts.Rear is {} c1 && c0.Offset.Z-c1.Offset.Z>=.1f)
                        foreach(float distance in new[]{-30f,0,30f,100f})
                        {
                            var centre=net.Advance(before,distance);
                            var p0=net.Advance(centre,sign*c0.Offset.Z);var p1=net.Advance(centre,sign*c1.Offset.Z);
                            var a=rail.Position(net.PositionAt(p0),p0);var b=rail.Position(net.PositionAt(p1),p1);
                            var actual=geom.Body(centre,sign,src.Parts);
                            float weight=-c1.Offset.Z/(c0.Offset.Z-c1.Offset.Z);
                            var expected=b+(a-b)*weight;
                            var span=a-b;
                            Check(map+": live body interpolation "+vehicle.Name+" "+distance,
                                (actual.Position-expected).Length<.001f &&
                                (span.LengthSquared<1e-8f || (Nose(actual)-span.Normalized()).Length<.0002f),
                                new{positionErrorM=(actual.Position-expected).Length,vehicle.Reversed});
                        }
                    foreach(var part in src.Parts.Where(p=>p.IsBogey))
                    {
                        // Walk forward and backward, including source link boundaries.
                        foreach(float distance in new[]{-30f,0,30f,100f})
                        {
                            var centre=net.Advance(before,distance);
                            var pivot=net.Advance(centre,sign*part.Offset.Z);
                            var b=geom.Bogie(centre,sign,part.Offset);
                            var point=rail.Position(net.PositionAt(pivot),pivot);
                            var local=new Vector3(part.Offset.X,part.Offset.Y,0);
                            float error=(b.Position-point-Vector3.TransformVector(local,b.Rotation)).Length;
                            maxContactError=Math.Max(maxContactError,error);bogies++;
                            var ahead=net.Advance(centre,sign*(part.Offset.Z+1.8f));
                            var behind=net.Advance(centre,sign*(part.Offset.Z-1.8f));
                            var chord=rail.Position(net.PositionAt(ahead),ahead)-rail.Position(net.PositionAt(behind),behind);
                            var tangent=chord.LengthSquared>1e-8f?chord.Normalized():net.DirectionAt(pivot)*sign;
                            if(Vector3.Dot(tangent,net.DirectionAt(centre)*sign)<.99999f)differentYaw++;
                            if(Math.Abs(tangent.Y-net.DirectionAt(centre).Y*sign)>.0001f)differentGrade++;
                            Check(map+": contact "+vehicle.Name+" "+part.Name+" "+distance,
                                error<.0005f && (Nose(b)-tangent).Length<.0001f,
                                new{contactErrorM=error,pivot=pivot.ToString(),nose=Nose(b).ToString()});
                        }
                    }
                }
            Check(map+": curve and gradient coverage",bogies>0 && differentYaw>0 && differentGrade>0,
                new{bogies,differentYaw,differentGrade,maxContactError});
        }
        File.WriteAllText(Path.Combine(output,"vehicle-geometry.json"),JsonSerializer.Serialize(new{passed,failed,checks},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"vehicle-geometry: {passed} passed, {failed} failed; {output}");
        return failed==0?0:1;
    }

    private sealed class DeckFixture:ITurntableNetwork
    {
        public float Angle;
        public bool IsDeckEdge(int edge)=>edge==0;
        public bool SampleDeck(int edge,float s,out Vector3 position,out Vector3 tangent)
        {
            float radians=MathHelper.DegreesToRadians(Angle);
            tangent=new(MathF.Sin(radians),0,MathF.Cos(radians));position=tangent*(s-20);
            return edge==0;
        }
        public bool ProjectDeck(int edge,Vector3 point,out float distance,out float s)
        {SampleDeck(edge,20,out _,out var direction);s=Vector3.Dot(point,direction)+20;distance=0;return edge==0;}
        public TurntableRouting RouteAt(int vertex,int incomingEdge,out int nextEdge,out sbyte nextDir,out string reason)
        {nextEdge=-1;nextDir=1;reason="fixture end";return TurntableRouting.Blocked;}
        public bool TryEnterEdge(int nextEdge,int vertex,bool movingForwardSpine,out TrackPose pose)
        {pose=default;return false;}
    }
}
