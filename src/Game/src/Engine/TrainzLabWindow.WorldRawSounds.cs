using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private WorldRawSoundSystem? _worldRawSounds;
    private IEnumerable<TrainVehicle> RawSoundCurrentCars()=>_sim is {} world
        ?world.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles)
            .Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members)).Distinct()
        :Enumerable.Empty<TrainVehicle>();
    private WorldRawSoundSystem.Binding ResolveRawSoundNode(string key,string? attachment)
    {
        if(!key.StartsWith("vehicle:",StringComparison.Ordinal))
            throw new InvalidDataException("Original raw sound target has no bound model-node service: "+key);
        string identity=key[8..];
        var car=RawSoundCurrentCars()
            .SingleOrDefault(c=>c.SourceKey==identity)
            ??throw new InvalidDataException("Raw sound target is not a current canonical vehicle: "+key);
        Vector3 local=Vector3.Zero;string? resolved=null;
        // Native507868 tries the exact named attachment, then warns and uses
        // the actual model node. Missing/empty names never imply a cab offset.
        if(!string.IsNullOrEmpty(attachment))
        {
            if(_scene?.Cabs?.RenderAttachments is not {} catalogue||!catalogue.Vehicles.TryGetValue(car.Spec.Traincar,out var vehicle))
                throw new InvalidDataException("Raw sound target has no original attachment catalogue: "+key);
            if(vehicle.Frames.TryGetValue(attachment,out var frame))
            {local=NativeVehicleRenderPlacement.ToRender(frame.NativePosition);resolved=attachment;}
        }
        if(resolved is null)DebugLog.Add(DebugSeverity.Warning,"world-raw-sound","Original sound attachment absent; using model node: "+key+"/"+attachment);
        Vector3 Position()
        {
            if(!RawSoundCurrentCars().Contains(car)||_scene is null||
                !_scene.TryVehicleBodyFrame(car.SourceConsistIndex,car.SourceVehicleIndex,out var body))
                throw new InvalidOperationException("Raw sound target's actual body frame is no longer live: "+key);
            return body.Position+Vector3.TransformVector(local,body.Rotation);
        }
        _=Position();return new(Position,resolved);
    }
}
