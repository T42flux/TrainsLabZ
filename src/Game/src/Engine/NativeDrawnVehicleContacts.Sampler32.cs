using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class NativeDrawnVehicleContacts
{
    private readonly VehicleRailSupport _support32;
    private PreparedGeometry31? _preparedGeometry32;
    private BodySampler32? _capturedSampler32;

    private BodySampler32? CaptureBodySampler32()
    {
        // Routing and the provider identity are read only here, on the owner.
        // A switch edit rebuilds the immutable view before another batch starts.
        if(_preparedGeometry32 is {} current&&current.IsCurrentOwner(_network))return _capturedSampler32;
        var geometry=PreparedGeometry31.CaptureOwner(_network);
        var support=_support32.CapturePreparedSupport31();
        _preparedGeometry32=geometry;_capturedSampler32=null;
        if(geometry is null||support is null)return null;
        var sampler=new FrameSampler32(geometry,support);
        return _capturedSampler32=sampler.TryFrame;
    }

    private sealed class FrameSampler32(PreparedGeometry31 geometry,PreparedSupport31 support)
    {
        internal bool TryFrame(TrackPose pose,Quaternion attitude,float? front,float? rear,
            Quaternion nativeRail,out VehicleTrackGeometry.Frame frame)
        {
            frame=default;
            if(!geometry.TryDirectionAt(pose,out var tangent))return false;
            int nose=NativeVisualPlacement.NoseSign(attitude,tangent);
            // Contact Body's actual caller supplies no dynamic body inputs.
            if(!PreparedBody31.TryBody(geometry,support,pose,nose,front,rear,null,0,0,out var body))return false;
            var rail=body.NativeOrientation??NativeVisualPlacement.RailFrame(tangent*nose,Vector3.UnitY);
            var result=Runtime.Trains.ScalarGeometryKernel.Prepare(new Runtime.Trains.GeometryInput(
                body.Position,rail,nativeRail,attitude));
            frame=new(result.Position,result.Rotation);return true;
        }
    }
}
