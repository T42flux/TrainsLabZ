namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal void BindRigidBodyPublication(IReadOnlySet<string>? preservedUnpublished=null)
    {
        var geometry=AuthoredGeometry??throw new InvalidOperationException("Rigid publication requires the source geometry owner.");
        var cars=NativeWorld?.MovementWorldOrder??throw new InvalidOperationException("Rigid publication requires the native world.");
        // Restored owners already contain their saved sample time, centre and
        // velocity. Binding the future callback must not resample the same pose
        // at the restored world time and erase that history. Initialize only
        // owners absent from the restored/fresh world; old saves may omit them.
        // A saved owner with neither a body nor rigid history is still lazy
        // (including released QuickDrive cars). Binding its future callback
        // must not acquire points/body/history that the save did not contain.
        var initialize=cars.Where(car=>!_nativeRigidHistory.ContainsKey(car)&&
            preservedUnpublished?.Contains(car.SourceKey)!=true).ToArray();
        foreach(var car in initialize)EnsureNativeRigidHistory(car);
        foreach(var car in initialize)
            PublishNativeRigidHistory(car,geometry.Geometry.EnsureBody(car.SourceGeometry!), (float)FrameTime.Seconds);
        geometry.Geometry.BodyPublished=(source,body)=>
        {
            if(!TryCarOfMotion(source.Motion,out var car))
                throw new InvalidDataException("Body publication has no actual world vehicle owner.");
            PublishNativeRigidHistory(car,body,(float)FrameTime.Seconds);
            TryNativeSpanDerailment(car);
        };
    }
}
