using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Scene : INativeOffTrackActorSink
{
    /// <summary>Publish body-local attachments with the committed rigid actor.
    /// 0x53a714 selected attachment mode0; bogies follow the body rather than
    /// acquiring new rail contacts after the track coordinate is cleared.</summary>
    public Vector3 PublishNativeOffTrackActor(int consistIndex,int vehicleIndex,
        Vector3 position,Quaternion orientation,bool visible)
    {
        if((uint)consistIndex>=(uint)Consists.Count)throw new ArgumentOutOfRangeException(nameof(consistIndex));
        var consist=Consists[consistIndex];
        if((uint)vehicleIndex>=(uint)consist.VehicleCount)throw new ArgumentOutOfRangeException(nameof(vehicleIndex));
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z))
            throw new InvalidDataException("Off-track actor position is not finite.");
        var frame=new VehicleTrackGeometry.Frame(position,NativeVehicleRenderPlacement.Rotation(orientation))
            {NativeOrientation=orientation};
        int start=consist.VehiclePartStarts[vehicleIndex],count=consist.VehiclePartCounts[vehicleIndex];
        void Publish(Matrix4 body)
        {
            if(nativePartBatch83)
            {pendingNativeParts83[(consistIndex,vehicleIndex)]=()=>Publish(body);return;}
            NativePartPublications83++;
            var parts = ConsistSource(consistIndex).Vehicles[vehicleIndex].Parts;
            bool admitted = _vehicleAnimationAdmissions.TryGetValue((consistIndex, vehicleIndex), out var admission) &&
                ReferenceEquals(admission.Source, parts) && admission.Draws.Length == count;
            NativeVehicleAnimationModel? pending = null;
            if (!admitted && _vehicleAnimationWorld is { } world)
            {
                // A restored off-track actor can publish before the first render
                // admits its resources. Use this world's immutable source ordinals.
                foreach (var (vehicle, model) in world.NativeVehicleAnimations)
                {
                    if (vehicle.SourceConsistIndex != consistIndex || vehicle.SourceVehicleIndex != vehicleIndex) continue;
                    if (model.Definition.Parts.Count == count && parts.Count == count) pending = model;
                    break;
                }
            }
            for (int ordinal = 0; ordinal < count; ordinal++)
            {
                var draw = consist.Parts[start + ordinal];
                Matrix4 parent = draw.LocalModel * body;
                var animation = admitted && ReferenceEquals(admission!.Draws[ordinal], draw) ? admission.Model : pending;
                if (animation?.IsDirectDriveBogiePart98(ordinal) == true)
                {
                    // Derailment changes the parent from rail-fit to body-local. The
                    // authored wheel and rod transforms remain on that attachment.
                    draw.BoneMatrix = animation.PartPose(ordinal) ?? parts[ordinal].BoneMatrix;
                    _directDriveDrawParents98.GetValue(draw, static _ => new()).Model = parent;
                    draw.Model = draw.BoneMatrix * parent;
                }
                else draw.Model = parent;
                (draw.WorldMin,draw.WorldMax)=TransformAabb(draw.LocalMin,draw.LocalMax,draw.Model);
            }

        }
        consist.SetShadowSupport98(vehicleIndex, null, null, offTrack: true);
        var actor=NativeActor(consistIndex,vehicleIndex);actor.SetVisible(visible);actor.Publish(frame,Publish);
        _nativePublications[(consistIndex,vehicleIndex)]=(position,orientation,NativeActorPublications+1);
        NativeActorPublications++;return position;
    }
}
