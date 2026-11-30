using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Bootstrap the same authored local-bogie producer the normal
    /// readback publishes, before the first frame can admit a derailment.</summary>
    public void BootstrapNativeBogieHistory(TrainVehicle car)
    {
        var history=EnsureNativeRigidHistory(car);var indices=NativeBogieGroundTransition.LogicalBogies(car.SourceParts);
        if(history.BogieLocal.Count==indices.Count)return;
        if(TryGetNativeOffTrack(car,out _))throw new InvalidDataException("Saved admitted owner lacks its retained local bogies.");
        var binding=AuthoredGeometry??throw new InvalidOperationException("Bogie history requires the authored route.");
        var source=car.SourceGeometry??throw new InvalidDataException("Bogie history has no source vehicle.");
        var rotations=new List<Quaternion>();
        foreach(int index in indices)
        {
            var part=car.SourceParts[index];var route=binding.Route.Route;
            var front=route.SamplePoint(NativeTrackTraversal.Advance(route,source.Coordinate,
                part.Offset.Z+NativeSourceVehicleGeometry.CapturedBogieSpan).Coordinate).Coordinates;
            var rear=route.SamplePoint(NativeTrackTraversal.Advance(route,source.Coordinate,
                part.Offset.Z-NativeSourceVehicleGeometry.CapturedBogieSpan).Coordinate).Coordinates;
            var independent=NativeBogieOrientation.FromContacts(Vector3.Zero,NativePortDirection.Difference(front,rear));
            rotations.Add(NativeBogieOrientation.Relative(history.Body.ActorOrientation,independent,part.YawDeg!=0));
        }
        history.RetainBogies(rotations);
    }

    /// <summary>Publish actual per-render-part readback rotations into their
    /// source Bogey owners. Material chunks never become separate owners.</summary>
    [ThreadStatic] private static List<Quaternion>? bogieScratch93;
    public void PublishNativeBogieHistory(TrainVehicle car,IReadOnlyList<Quaternion> rotations)
    {
        if(TryGetNativeOffTrack(car,out _))return;
        // build93-fix1: same selection without per-car sets/lists (RetainBogies copies).
        var logical=NativeBogieGroundTransition.LogicalBogies(car.SourceParts);var parts93=car.SourceParts;
        int bogies93=0;for(int i=0;i<parts93.Count;i++)if(parts93[i].IsBogey)bogies93++;
        if(rotations.Count!=bogies93)
            throw new InvalidDataException("Bogie readback population differs from its source parts.");
        var selected=bogieScratch93??=new List<Quaternion>();selected.Clear();int index=0;
        for(int i=0;i<parts93.Count;i++)
        {
            if(!parts93[i].IsBogey)continue;
            bool kept93=false;for(int k=0;k<logical.Count;k++)if(logical[k]==i){kept93=true;break;}
            if(kept93)selected.Add(rotations[index]);index++;
        }
        EnsureNativeRigidHistory(car).RetainBogies(selected);selected.Clear();
    }

    public bool TryNativeRetainedBogieHeadings(TrainVehicle car,out (float First,float Last,int Count) headings)
    {
        headings=default;if(!TryGetNativeOffTrack(car,out _))return false;
        var logical=NativeBogieGroundTransition.LogicalBogies(car.SourceParts);var rotations=EnsureNativeRigidHistory(car).BogieLocal;
        if(rotations.Count!=logical.Count)throw new InvalidDataException("Admitted owner lost its retained local bogies.");
        if(rotations.Count<2){headings=(0,0,rotations.Count);return true;}
        headings=(NativeVehicleBodyDynamics.BogieHeading(rotations[0],car.SourceParts[logical[0]].YawDeg!=0),
            NativeVehicleBodyDynamics.BogieHeading(rotations[^1],car.SourceParts[logical[^1]].YawDeg!=0),rotations.Count);
        return true;
    }
}
