using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeSignalMotionCoverage50? signalMotionCoverage50;
    private NativeNormalReadback? signalMotionReadbackOwner50;
    private long signalMotionReadbackSerial50;
    private NativeSignalMotionCoverage50? MotionCoverage50=>NativeSignalMotionCoverage50.Enabled
        ?signalMotionCoverage50??=new():null;
    internal long SignalMotionCaptureFence50()=>MotionCoverage50?.Mutation??-1;
    internal void RefuseSignalMotionCoverage50(string reason)=>signalMotionCoverage50?.Refuse(reason);
    private static NativeSignalMotionCoverage50.Coordinate MotionCoordinate50(NativeTrackCoordinate c)
        =>new(c.Edge,BitConverter.SingleToUInt32Bits(c.Distance),c.Flipped);
    private static NativeSignalMotionCoverage50.Pose MotionPose50(TrackPose p)
        =>new(p.Edge,BitConverter.SingleToUInt32Bits(p.S),p.Dir);

    private void ObserveSignalMotionGroup50(TrainVehicle car,NativeTrackCoordinate coordinate,
        uint? oldContext,uint? newContext,NativeSignalQueryPublications83.Event[]? actual)
    {
        if(MotionCoverage50 is not{}proof)return;
        try
        {
            if(actual is null||car.SourceGeometry is not{}source||
                MotionCoordinate50(source.Coordinate)!=MotionCoordinate50(coordinate))
            {proof.Refuse("source registration/readback coordinate differs");return;}
            proof.RecordGroup(car,source,car.SourceKey,car.NativeIdentity,MotionCoordinate50(coordinate),
                oldContext,newContext,sourceQueryPublicationSerial83,actual);
        }
        catch(Exception){proof.Refuse("coordinate witness observer failed");}
    }
    /// <summary>Called only after the real readback published its committed car
    /// poses and manager speeds. Never derives a pose from fitted feed values.</summary>
    internal void ObserveSignalMotionReadback50(NativeNormalReadback readback,
        IReadOnlyList<NativeProductionWorld.Manager> order,long serial)
    {
        if(MotionCoverage50 is not{}proof)return;
        try
        {
            signalMotionReadbackOwner50=readback;signalMotionReadbackSerial50=serial;
            if(NativeWorld is null||NativeWorldRefusal is not null){proof.Refuse("native readback unavailable");return;}
            foreach(var manager in order)
            {
                var result=readback.ManagerOf(manager.Key)??throw new InvalidDataException("Missing actual manager readback");
                uint id=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
                for(int index=0;index<manager.Members.Count;index++)
                {
                    var vehicle=manager.Members[index];var car=readback.CarOf(vehicle);
                    if(car is null||!car.Published||!car.PoseValid||car.Geometry.Coordinate.Edge<0||
                        TryGetNativeOffTrack(vehicle,out _)||MotionPose50(car.Pose)!=MotionPose50(vehicle.Pose)||
                        MotionCoordinate50(car.Coordinate)!=MotionCoordinate50(car.Geometry.Coordinate))
                        throw new InvalidDataException("Missing actual source-coordinate/fitted readback");
                    proof.RecordReadback(new(vehicle.SourceKey,vehicle.NativeIdentity,id,index,vehicle,car.Geometry,
                        MotionCoordinate50(car.Coordinate),BitConverter.SingleToUInt32Bits(car.Geometry.Speed),
                        BitConverter.SingleToUInt32Bits(result.SignedSpeed),BitConverter.SingleToUInt32Bits(result.Speed),
                        MotionPose50(car.Pose),serial));
                }
            }
        }
        catch(Exception){proof.Refuse("readback witness observer failed");}
    }
    /// <summary>Explicit liveness only from the current native membership and
    /// original registration owners. Legacy/unknown feeds keep their old absence.</summary>
    internal bool? SignalMotionNativeLive50(object key,IReadOnlyList<TrainVehicle> members)
    {
        if(NativeWorld is null||NativeWorldRefusal is not null)return null;
        var matches=NativeWorld.Managers.Where(m=>ReferenceEquals(m.Key,key)).ToArray();
        if(matches.Length!=1||!matches[0].Members.SequenceEqual(members)||members.Count==0)return null;
        foreach(var car in members)
            if(car.NativeIdentity is 0 or uint.MaxValue||car.SourceGeometry is not{}geometry||
                !geometry.Motion.HasManager||!_carRegistries.TryGetValue(car,out var registry)||
                !registry.Entries.TryGetValue(car.SourceKey,out var entry)||!entry.HasRegistry||entry.Registered is null)
                return null;
        return true;
    }
    internal NativeSignalMotionCoverage50.Submission? CaptureSignalMotionCoverage50(object callback,
        object? process,object? input,IGslStateSource source,int request,long fence,
        IReadOnlyList<GslTrainFeed> feeds,JsonElement trains,JsonElement junctions,
        JsonElement turntables,JsonElement graph,NativeSignalQueryPublications83.Envelope journal)
    {
        if(MotionCoverage50 is not{}proof)return null;
        try
        {
            if(source.GetType()!=typeof(SimGslState)||source is not SimGslState state||!ReferenceEquals(state.Sim,this)||state.SpeedSign!=1f||
                NativeWorld is null||SourceTrackGraph is null||SignalQueryPublications83 is null||NativeWorldRefusal is not null||
                sourceQueryCatalogue83 is null||sourceQueryRegistry83 is null||sourceQueryMetadata83 is null||
                sourceQueryAssets83 is null||sourceQueryIdentities83 is null||sourceQueryAuxiliary83 is null||
                AuthoredGeometry is null||AuthoredGeometry.Geometry.RegisterCoordinate is null||
                sourceQueryCatalogue83.registryVersion!=SourceMapTargetRegistryVersion83||
                signalMotionReadbackOwner50 is null||process is null||input is null)
            {proof.Refuse("unsupported source frame owner");return null;}
            var owners=new List<object>{callback,process,input,this,NativeWorld,SourceTrackGraph,SignalQueryPublications83,
                sourceQueryCatalogue83,sourceQueryRegistry83,sourceQueryMetadata83,sourceQueryAssets83,
                sourceQueryIdentities83,sourceQueryAuxiliary83,AuthoredGeometry,AuthoredGeometry.Route,
                AuthoredGeometry.Geometry,AuthoredGeometry.Geometry.RegisterCoordinate,signalMotionReadbackOwner50};
            foreach(var line in SourceTrackGraph.Lines.OrderBy(l=>l.Identity)){owners.Add(line);owners.Add(line.Definition);}
            foreach(var point in SourceTrackGraph.Junctions.OrderBy(j=>j.Identity)){owners.Add(point);owners.Add(point.Control);}
            foreach(var manager in NativeWorld.Managers)
            {
                owners.Add(manager);owners.Add(manager.Key);owners.Add(manager.ManagerGraph);
                foreach(var car in manager.Members){owners.Add(car);owners.Add(car.SourceGeometry!);owners.Add(car.SourceGeometry!.Motion);owners.Add(car.Spec!);}
            }
            var rows=new List<NativeSignalMotionCoverage50.FrameCar>();
            foreach(var feed in feeds)
            {
                if(feed.Vehicles.Count==0&&feed.NativeLive==false)continue;
                if(feed.NativeIdentity is not uint managerId||feed.NativeLive!=true)throw new InvalidDataException("No actual live native feed owner");
                var manager=NativeWorld.Managers.Single(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==managerId);
                if(feed.Vehicles.Count!=manager.Members.Count||!float.IsFinite(feed.Speed))throw new InvalidDataException("Native ordered membership differs");
                var readManager=signalMotionReadbackOwner50.ManagerOf(manager.Key)??throw new InvalidDataException("No actual manager speed readback");
                if(BitConverter.SingleToUInt32Bits(feed.Speed)!=BitConverter.SingleToUInt32Bits(readManager.Speed)||
                    BitConverter.SingleToUInt32Bits(readManager.SignedSpeed)!=BitConverter.SingleToUInt32Bits(manager.ManagerGraph.State.SignedSpeed))
                    throw new InvalidDataException("Native manager speed differs from its committed readback");
                for(int index=0;index<feed.Vehicles.Count;index++)
                {
                    var f=feed.Vehicles[index];var car=manager.Members[index];var geometry=car.SourceGeometry!;
                    var r=signalMotionReadbackOwner50.CarOf(car)??throw new InvalidDataException("No actual car readback");
                    if(f.Key!=car.SourceKey||f.Index!=index||f.IsLocomotive is null||f.OriginalRealEngineByte is null||!f.RailAvailable||
                        f.Edge<0||f.Edge>=Network.EdgeCount||f.Edge!=car.Pose.Edge||!float.IsFinite(geometry.Coordinate.Distance)||
                        !float.IsFinite(geometry.Speed)||!float.IsFinite(car.Pose.S)||MotionPose50(r.Pose)!=MotionPose50(car.Pose)||
                        MotionCoordinate50(r.Coordinate)!=MotionCoordinate50(geometry.Coordinate))
                        throw new InvalidDataException("Fitted feed has no exact current readback/metadata");
                    float length=Network.Edge(f.Edge).Length;
                    float expected=length>1e-3f?Math.Clamp(car.Pose.S,0f,length)/length:0f;
                    if(BitConverter.SingleToUInt32Bits(expected)!=BitConverter.SingleToUInt32Bits(f.T))throw new InvalidDataException("Fitted position changed without actual readback");
                    rows.Add(new(car.SourceKey,car.NativeIdentity,managerId,index,car,geometry,MotionCoordinate50(geometry.Coordinate),
                        BitConverter.SingleToUInt32Bits(geometry.Speed),BitConverter.SingleToUInt32Bits(readManager.SignedSpeed),
                        BitConverter.SingleToUInt32Bits(readManager.Speed),MotionPose50(car.Pose),f.Edge,
                        double.Parse(f.T.ToString("F4",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture),f.Dir,
                        double.Parse(feed.Speed.ToString("F4",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture)));
                }
            }
            return proof.Capture(request,SourceTrackGraph.WorldIdentity,owners.ToArray(),fence,sourceQueryPublicationSerial83,
                signalMotionReadbackSerial50,rows.ToArray(),JsonSerializer.SerializeToElement(new{sourceQueryCatalogue83.map,
                    sourceQueryCatalogue83.sourceContent,sourceQueryCatalogue83.registryVersion}),trains,junctions,turntables,graph,journal);
        }
        catch(Exception){proof.Refuse("frame coverage observer refused");return null;}
    }
}
