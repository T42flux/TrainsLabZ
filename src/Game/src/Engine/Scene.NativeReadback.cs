using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Scene side of the readback bridge: publish one vehicle's rendered actor on the
/// drawn rail path from the native along-track progress and native body attitude.
///
/// P1-visual: the previous publication used the raw authored body point/orientation plus
/// the rail-head height adapter. The authored handle/arc domain is not the application's
/// tessellated track.bin rail mesh (it diverges laterally by up to ~1.43 m and in tangent by
/// a couple of degrees on part of the Outback curve), so that drew the actors beside the
/// rails. This publication keeps the native result as truth for progress and attitude but
/// expresses it in the drawn rail frame:
///
/// * body position = the rendered rail body frame at the readback's projected pose (the
///   same <see cref="VehicleTrackGeometry.Body"/> producer the accepted fitted path uses),
/// * body orientation = that rail frame carrying the native body's attitude deviation from
///   its native rail span frame (native pitch/roll; yaw/grade from the drawn rail),
/// * bogies/wheels = the drawn rail bogie frames (<see cref="VehicleTrackGeometry.Bogie"/>),
///   attached to the final body frame, so they follow the rails and the body.
///
/// The native body/bogie frames themselves are not modified; the readback records them.
/// This is a new partial file so the existing scene code and its viewer/static paths are
/// untouched.</summary>
public sealed partial class Scene : INativeActorSink
{
    private readonly Dictionary<(int Consist,int Vehicle),Runtime.Trains.BogiePreparationPlan> _bogiePreparationPlansS0=new();
    private readonly Dictionary<(int Consist, int Vehicle), (Vector3 Position,
        Quaternion Orientation, long Publications)> _nativePublications = [];
    private readonly Dictionary<(int Consist,int Vehicle),NativeActorParts931> actorParts931=[];
    private sealed class NativeActorParts931
    {
        private readonly Scene scene;private readonly int ci,vi;
        private ConsistInstance consist=null!;private ConsistVehicleData source=null!;
        private NativeActorGeometry83 geometry=null!;private int start,count;private Matrix4 transform;
        internal readonly Action<Matrix4> Publish;
        private readonly Action pending;
        internal bool Published97f3; internal Matrix4 Model97f3; // build97-fix3: last published state (republish skip)
        internal NativeActorParts931(Scene scene,int ci,int vi)
        {this.scene=scene;this.ci=ci;this.vi=vi;Publish=PublishParts;pending=PublishPending;}
        internal void Prepare(ConsistInstance consist,ConsistVehicleData source,int start,int count,NativeActorGeometry83 geometry)
        {this.consist=consist;this.source=source;this.start=start;this.count=count;this.geometry=geometry;}
        private void PublishPending()=>PublishParts(transform);
        private void PublishParts(Matrix4 value)
        {
            transform=value;
            if(scene.nativePartBatch83){scene.pendingNativeParts83[(ci,vi)]=pending;return;}
            scene.NativePartPublications83++;
            var animation=scene._sceneVehicleAnimations.GetValueOrDefault((ci,vi));
            for(int index=0;index<count;index++)
            {
                var draw=consist.Parts[start+index];var part=source.Parts[index];
                draw.BoneMatrix=animation?.PartPose(index)??part.BoneMatrix;
                Matrix4 model;
                if (draw.IsBogey)
                {
                    Matrix4 parent = geometry.Bogies[index];
                    if (animation?.IsDirectDriveBogiePart98(index) == true)
                        scene._directDriveDrawParents98.GetValue(draw, static _ => new()).Model = parent;
                    model = draw.BoneMatrix * parent;
                }
                else model = draw.BoneMatrix * draw.LocalModel * transform;
                draw.Model=model;
                if(!scene.CanPublishGpuPose(draw,animation?.PartInstancePoses(index),animation?.PartInstanceOpacities(index)))
                    (draw.WorldMin,draw.WorldMax)=TransformAabb(draw.LocalMin,draw.LocalMax,model);
                scene.PublishVehicleAnimationInstances(ci,vi,index,draw);
            }
        }
    }

    /// <summary>Vehicles published through <see cref="PublishNativeActor"/> in total.</summary>
    public long NativeActorPublications { get; private set; }

    /// <summary>The last rendered native actor transform for a vehicle (drawn rail body
    /// position and the native-axis orientation the renderer used), or null when that
    /// vehicle has not been published by the readback bridge yet.</summary>
    public (Vector3 Position, Quaternion Orientation, long Publications)? NativePublishedPose(
        int consistIndex, int vehicleIndex)
        => _nativePublications.TryGetValue((consistIndex, vehicleIndex), out var row)
            ? row
            : null;

    /// <summary>The renderer's rail-head/tread-plane adapter position for an application
    /// graph point and its support pose (the same adapter the fitted and native paths use).
    /// Read-only evidence seam for the native-visual acceptance.</summary>
    public Vector3 RailSupportPosition(Vector3 graphPosition, TrackPose pose)
        => _vehicleSupport.Position(graphPosition, pose);

    /// <summary>The rail mesh head height the renderer uses for an edge, metres.</summary>
    public float RailHeadAt(int edge) => _vehicleSupport.HeadAt(edge);

    internal Vector3 RailShadowReceiver98(Vector3 graphPosition, TrackPose pose)
        => _vehicleSupport.ShadowReceiver98(graphPosition, pose);

    Vector3 INativeActorSink.PublishNativeActor(int consistIndex, int vehicleIndex,
        Vector3 bodyPosition, Quaternion bodyOrientation, Quaternion nativeRailOrientation,
        TrackPose supportPose, bool visible)
        => PublishNativeActor(consistIndex, vehicleIndex, bodyPosition, bodyOrientation,
            nativeRailOrientation, supportPose, visible);

    /// <summary>Publish the native actor on the drawn rail path. Returns the render position
    /// used (the drawn rail body frame position after the rail-head adapter).</summary>
    public Vector3 PublishNativeActor(int consistIndex, int vehicleIndex,
        Vector3 bodyPosition, Quaternion bodyOrientation, Quaternion nativeRailOrientation,
        TrackPose supportPose, bool visible)
    {
        if (consistIndex < 0 || consistIndex >= Consists.Count)
            throw new ArgumentOutOfRangeException(nameof(consistIndex));
        if (!float.IsFinite(bodyPosition.X) || !float.IsFinite(bodyPosition.Y) ||
            !float.IsFinite(bodyPosition.Z))
            throw new InvalidDataException("The native body position is not finite.");
        ConsistInstance consist = Consists[consistIndex];
        if (vehicleIndex < 0 || vehicleIndex >= consist.VehicleCount)
            throw new ArgumentOutOfRangeException(nameof(vehicleIndex));
        ConsistVehicleData source = ConsistSource(consistIndex).Vehicles[vehicleIndex];
        int start = consist.VehiclePartStarts[vehicleIndex];
        int count = consist.VehiclePartCounts[vehicleIndex];
        var cacheKey = new NativeActorGeometryKey83(bodyPosition, bodyOrientation,
            nativeRailOrientation, supportPose, Network.RoutingRevision83,
            NativeTurntableGeometryRevision83(), Network.Turntables, source.Parts, consist.Parts, count);
        var cacheId = (consistIndex, vehicleIndex);
        _nativeActorGeometry83.TryGetValue(cacheId,out var geometry);bool hit97f3=false;
        if (!_nativeActorGeometryCacheEnabled83 || geometry is null || geometry.Key != cacheKey)
        {
            Vector3 railTangent = Network.DirectionAt(supportPose);
            // The mesh/nose convention comes from the native body, never from the application
            // pose's mutable Dir: a car physically faces one way regardless of travel sign.
            int noseSign = NativeVisualPlacement.NoseSign(bodyOrientation, railTangent);
            VehicleTrackGeometry.Frame railFrame = _vehicleGeometry.Body(supportPose, noseSign,
                source.Parts);
            // The fitted Body() producer normally supplies the rail frame quaternion. For a
            // vehicle without authored contacts it falls back to a tangent frame; build the same
            // native-axis rail frame explicitly so the attitude deviation still composes.
            Quaternion railOrientation = railFrame.NativeOrientation ??
                NativeVisualPlacement.RailFrame(
                    railTangent * noseSign,
                    RailSupportUp(railTangent));
            Quaternion orientation = NativeVisualPlacement.Compose(railOrientation,
                nativeRailOrientation, bodyOrientation, out float attitudeDegrees);
            Matrix4 rotation = NativeVehicleRenderPlacement.Rotation(orientation);
            Vector3 position = railFrame.Position;
            var frame = new VehicleTrackGeometry.Frame(position, rotation)
            {
                NativeOrientation = orientation,
            };
            if(!_bogiePreparationPlansS0.TryGetValue(cacheId,out var bogiePlan)||!bogiePlan.Matches(source.Parts))
            {bogiePlan=new Runtime.Trains.BogiePreparationPlan(source.Parts);_bogiePreparationPlansS0[cacheId]=bogiePlan;}
            var bogies = geometry?.Bogies is{} previous&&previous.Length==count?previous:new Matrix4[count];
            for (int partIndex = 0; partIndex < count; partIndex++)
            {
                if (!consist.Parts[start + partIndex].IsBogey) continue;
                int representative=bogiePlan.Representative(partIndex);
                if(representative>=0&&representative<partIndex&&consist.Parts[start+representative].IsBogey)
                {bogies[partIndex]=bogies[representative];continue;}
                var part = source.Parts[partIndex];
                bogies[partIndex] = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg)) *
                    _vehicleGeometry.Bogie(supportPose, noseSign, part.Offset, frame, part.YawDeg != 0).Model;
            }
            if(geometry is null)_nativeActorGeometry83[cacheId]=geometry=new(cacheKey,frame,bogies);
            else{geometry.Key=cacheKey;geometry.Frame=frame;geometry.Bogies=bogies;}
            NativeActorGeometryRebuilds83++;
        }
        else {NativeActorGeometryCacheHits83++;hit97f3=true;}
        consist.SetShadowSupport98(vehicleIndex, supportPose, Network);
        var publishedFrame = geometry.Frame;
        Vector3 publishedPosition = publishedFrame.Position;
        Quaternion publishedOrientation = publishedFrame.NativeOrientation!.Value;
        if(!actorParts931.TryGetValue(cacheId,out var parts))actorParts931[cacheId]=parts=new(this,consistIndex,vehicleIndex);
        parts.Prepare(consist,source,start,count,geometry);
        GameplayNativeActor actor = NativeActor(consistIndex, vehicleIndex);
        actor.SetVisible(visible);
        // build97-fix3: an unchanged parked car (geometry cache hit, its first part still where it was published) keeps its
        // frame and part transforms; republishing every parked car every frame was most of the readback.
        // Part animation (doors, wheels...) is applied by PollVehicleAnimationResources on its own each frame.
        if(hit97f3&&parts.Published97f3&&!nativePartBatch83&&
            (count==0||consist.Parts[start].Model==parts.Model97f3))
            CountRepublishSkip97f3();
        else
        {
            actor.Publish(publishedFrame, parts.Publish);
            parts.Published97f3=!nativePartBatch83;parts.Model97f3=count>0?consist.Parts[start].Model:default;
        }
        _nativePublications[(consistIndex, vehicleIndex)] =
            (publishedPosition, publishedOrientation, NativeActorPublications + 1);
        NativeActorPublications++;
        return publishedPosition;
    }

    /// <summary>The support adapter's up direction for a tangent (global up projected onto
    /// the plane perpendicular to the drawn rail tangent).</summary>
    private static Vector3 RailSupportUp(Vector3 tangent)
    {
        Vector3 side = Vector3.Cross(Vector3.UnitY, tangent);
        if (side.LengthSquared < 1e-10f) return Vector3.UnitY;
        return Vector3.Cross(tangent, side.Normalized()).Normalized();
    }
}
