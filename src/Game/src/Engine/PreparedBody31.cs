using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct PreparedBodyInputs31(byte PitchBasedOnTrack,float PitchBasedOnSpeed,float RollBasedOnTrack)
{
    public static PreparedBodyInputs31? CaptureOwner(NativeVehicleBodyInputs? source)=>source is null?null:
        new(source.PitchBasedOnTrack,source.PitchBasedOnSpeed,source.RollBasedOnTrack);
}
/// <summary>Heavy per-car body/support/orientation math for root's EXISTING team.
/// No live route, provider, train, callback, lazy support or mutable input owner.</summary>
public static class PreparedBody31
{
    public static bool TryBody(PreparedGeometry31 geometry,PreparedSupport31 support,
        TrackPose centre,float noseSign,float? frontZ,float? rearZ,PreparedBodyInputs31? inputs,
        float speed,float lateral,out VehicleTrackGeometry.Frame frame)
    {
        frame=default;if(!support.IsFor(geometry)||!geometry.IsAdmitted(centre))return false;
        bool Contact(float offset,out Vector3 contact)
        {
            contact=default;if(!geometry.TryAdvance(centre,noseSign*offset,out var pose)||
                !geometry.TryPositionAt(pose,out var p)||!geometry.TryDirectionAt(pose,out var d))return false;
            contact=support.Position(p,pose,d);return true;
        }
        bool Fallback(out VehicleTrackGeometry.Frame value)
        {
            value=default;if(!geometry.TryPositionAt(centre,out var p)||!geometry.TryDirectionAt(centre,out var d))return false;
            value=new(support.Position(p,centre,d),VehicleTrackGeometry.Rotation(d*noseSign));return true;
        }
        if(frontZ is null||rearZ is null||frontZ.Value-rearZ.Value<.1f)return Fallback(out frame);
        if(!Contact(frontZ.Value,out var a)||!Contact(rearZ.Value,out var b))return false;
        if((a-b).LengthSquared<1e-8f)return Fallback(out frame);
        frame=NativeVehicleRenderPlacement.Body(a,b,frontZ.Value,rearZ.Value,spanHeightFlag:inputs?.PitchBasedOnTrack??1);
        if(inputs is not{}value||(value.PitchBasedOnSpeed==0&&value.RollBasedOnTrack==0))return true;
        var p0=new NativeVehicleTrackPoint(new NativeSectorPoint(0,NativeVehicleRenderPlacement.ToNative(a)),0);
        var p1=new NativeVehicleTrackPoint(new NativeSectorPoint(0,NativeVehicleRenderPlacement.ToNative(b)),0);
        var basis=NativeBodyOrientation.FromBogiePoints(p0,p1,value.PitchBasedOnTrack);
        var adjusted=NativeBodyOrientation.Adjust(basis,value.PitchBasedOnSpeed,speed,value.RollBasedOnTrack,lateral,
            static angles=>NativeBodyEuler.FromAngles(angles,NativeBodyTrig.Sin,NativeBodyTrig.Cos));
        frame=new(frame.Position,NativeVehicleRenderPlacement.Rotation(adjusted)){NativeOrientation=adjusted};return true;
    }
}
