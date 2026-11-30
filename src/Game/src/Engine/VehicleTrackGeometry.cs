using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Articulate original bogie attachments on the existing route curve.
/// Rendering only: no graph movement, coupling lengths or physics mutation.</summary>
public sealed class VehicleTrackGeometry
{
    private readonly TrackNetwork _network;
    private readonly VehicleRailSupport _support;
    public VehicleTrackGeometry(TrackNetwork network, VehicleRailSupport support)
    { _network=network; _support=support; }

    public readonly record struct Frame(Vector3 Position, Matrix4 Rotation)
    {
        public Quaternion? NativeOrientation { get; init; }
        public Matrix4 Model => Rotation * Matrix4.CreateTranslation(Position);
    }

    public static Matrix4 Rotation(Vector3 nose)
    {
        if(nose.LengthSquared<1e-10f)nose=Vector3.UnitZ;
        return NativeVehicleRenderPlacement.Rotation(NativeBodyOrientation.Look(
            -NativeVehicleRenderPlacement.ToNative(nose),new Vector3(0,0,1)));
    }

    // The +spine convention points from nose to tail for unreversed cars.
    public static float NoseSign(TrackNetwork network,TrackPose pose,float renderYaw)
    {
        Vector3 forward=Vector3.TransformVector(Vector3.UnitZ,
            Matrix4.CreateRotationY(MathHelper.DegreesToRadians(renderYaw)));
        return Vector3.Dot(forward,network.DirectionAt(pose))>=0?1:-1;
    }

    public Quaternion BogieLocalOrientation(TrackPose centre,float noseSign,Vector3 offset,
        Quaternion parent,bool reversedMesh=false,float frontSpan=1.8f,float rearSpan=1.8f)
    {
        Vector3 Contact(float distance)
        {
            var point=_network.Advance(centre,noseSign*distance);
            return _support.Position(_network.PositionAt(point),point);
        }
        var front=Contact(offset.Z+frontSpan);var rear=Contact(offset.Z-rearSpan);
        if((front-rear).LengthSquared<=1e-8f)return Quaternion.Identity;
        var independent=NativeBogieOrientation.FromContacts(
            NativeVehicleRenderPlacement.ToNative(front),NativeVehicleRenderPlacement.ToNative(rear));
        return NativeBogieOrientation.Relative(parent,independent,reversedMesh);
    }

    public Frame Bogie(TrackPose centre,float noseSign,Vector3 offset,
        Frame? body=null,bool reversedMesh=false,float frontSpan=1.8f,float rearSpan=1.8f)
    {
        TrackPose pivot=_network.Advance(centre,noseSign*offset.Z);
        // Original independent updater samples offset+front and offset-rear,
        // not the derivative at the pivot. All twelve captured BogeySpecs use
        // binary32 1.8 m per side; explicit spans allow authored overrides.
        Vector3 Contact(float distance)
        {
            var point=_network.Advance(centre,noseSign*distance);
            return _support.Position(_network.PositionAt(point),point);
        }
        var front=Contact(offset.Z+frontSpan);var rear=Contact(offset.Z-rearSpan);
        Matrix4 rotation;
        if((front-rear).LengthSquared<=1e-8f)
            rotation=body?.Rotation??Rotation(_network.DirectionAt(pivot)*noseSign);
        else
        {
            var independent=NativeBogieOrientation.FromContacts(
                NativeVehicleRenderPlacement.ToNative(front),NativeVehicleRenderPlacement.ToNative(rear));
            rotation=body is {NativeOrientation: {} parent}
                ? NativeVehicleRenderPlacement.Rotation(NativeBogieOrientation.Relative(parent,independent,reversedMesh))*body.Value.Rotation
                : NativeVehicleRenderPlacement.Rotation(independent);
        }
        // Captured translation mode 0 keeps the attachment in the parent body
        // frame. Independent rotation must not rotate its translation too.
        if(body is {} parentFrame)
            return new(parentFrame.Position+Vector3.TransformVector(offset,parentFrame.Rotation),rotation);
        Vector3 position=_support.Position(_network.PositionAt(pivot),pivot)+
            Vector3.TransformVector(new Vector3(offset.X,offset.Y,0),rotation);
        return new(position,rotation);
    }

    public Frame Body(TrackPose centre,float noseSign,IReadOnlyList<ConsistPartData> parts,
        NativeVehicleBodyInputs? inputs=null,float speed=0,float lateral=0)
    {
        var (front,rear)=VehicleContactSpan.SelectBodyContacts(parts);
        if(front is null || rear is null || front.Value.Z-rear.Value.Z<.1f)
            return new(_support.Position(_network.PositionAt(centre),centre),
                Rotation(_network.DirectionAt(centre)*noseSign));
        // Native point getters consume longitudinal contact offsets, independent
        // of whether an attached bogie mesh exists. Mesh X/Y translations belong
        // to that attachment and must not tilt or shift the body.
        Vector3 Contact(float offset)
        {
            var pivot=_network.Advance(centre,noseSign*offset);
            return _support.Position(_network.PositionAt(pivot),pivot);
        }
        var a=Contact(front.Value.Z);var b=Contact(rear.Value.Z);
        if((a-b).LengthSquared<1e-8f)
            return new(_support.Position(_network.PositionAt(centre),centre),
                Rotation(_network.DirectionAt(centre)*noseSign));
        // The old midpoint fit was wrong for asymmetric contacts on curves.
        // Both static Scene binding and moving Scene updates use this producer.
        var frame=NativeVehicleRenderPlacement.Body(a,b,front.Value.Z,rear.Value.Z,
            spanHeightFlag:inputs?.PitchBasedOnTrack??1);
        if(inputs is null || (inputs.PitchBasedOnSpeed==0 && inputs.RollBasedOnTrack==0)) return frame;
        var p0=new NativeVehicleTrackPoint(new NativeSectorPoint(0,
            NativeVehicleRenderPlacement.ToNative(a)),0);
        var p1=new NativeVehicleTrackPoint(new NativeSectorPoint(0,
            NativeVehicleRenderPlacement.ToNative(b)),0);
        var basis=NativeBodyOrientation.FromBogiePoints(p0,p1,inputs.PitchBasedOnTrack);
        var adjusted=inputs.Adjust(basis,speed,lateral);
        return new(frame.Position,NativeVehicleRenderPlacement.Rotation(adjusted)){NativeOrientation=adjusted};
    }
}
