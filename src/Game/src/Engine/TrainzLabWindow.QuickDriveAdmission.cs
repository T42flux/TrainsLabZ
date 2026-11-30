using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _quickDriveTrackPress;
    private Vector2 _quickDriveTrackPressPoint;
    private string _quickDrivePickDiagnostic88="not attempted";

    private void CancelQuickDriveTrackPointer88()
    {
        if(_quickDriveTrackPress)Console.WriteLine("quickdrive88: pointer cancelled; no source factory requested.");
        _quickDriveTrackPress=false;
    }

    private bool HandleQuickDrivePlacementPointer(Vector2 point,bool hitsControl,bool pressed,bool down)
    {
        if(!QuickDrivePlacementCatching){_quickDriveTrackPress=false;return false;}
        if(pressed)
        {
            _quickDriveTrackPress=!hitsControl;
            _quickDriveTrackPressPoint=point*(_ui?.Scale??1f);
            if(!hitsControl)Console.WriteLine($"quickdrive88: terrain press ui={point} physical={_quickDriveTrackPressPoint} scale={_ui?.Scale??1f}");
        }
        if(!_quickDriveTrackPress)return false;
        _shellClickConsumed=true;CancelFreeCameraGesture();_junctionTap.Cancel();
        if((point*(_ui?.Scale??1f)-_quickDriveTrackPressPoint).Length>PointerRouter.JunctionTapSlopPixels)
        { _quickDriveTrackPress=false;return true; }
        if(!down)
        {
            _quickDriveTrackPress=false;
            var pixel=point*(_ui?.Scale??1f); // UI inverse exactly once; rays consume physical pixels.
            if(TryPickQuickDriveTrack(pixel,out var coordinate))
            {
                Console.WriteLine($"quickdrive88: physical pick {pixel} -> original source {coordinate}");
                HandleQuickDrivePlacementTrackClick(coordinate);
            }
            else
            {
                Console.WriteLine($"quickdrive88: physical pick refused pixel={pixel}; {_quickDrivePickDiagnostic88}");
                PlayerMessage("No source track under this point. Tap visible railway track.");
            }
        }
        return true;
    }

    private bool TryPickQuickDriveTrack(Vector2 pixel,out NativeTrackCoordinate coordinate)
    {
        coordinate=default;
        _quickDrivePickDiagnostic88="missing camera/scene/authored geometry";
        if(_camera is null||_scene is null||_sim?.AuthoredGeometry is not {} source)return false;
        float width=MathF.Max(1,ClientSize.X),height=MathF.Max(1,ClientSize.Y);
        float x=pixel.X/width*2-1,y=1-pixel.Y/height*2;
        float tangent=MathF.Tan(MathHelper.DegreesToRadians(_camera.EffectiveFovDegrees)*.5f);
        var up=Vector3.Normalize(Vector3.Cross(_camera.Right,_camera.Forward));
        var ray=Vector3.Normalize(_camera.Forward+_camera.Right*(x*tangent*width/height)+up*(y*tangent));
        float nearest=_camera.Far;
        if(TryPickCompassGround(pixel,out var ground))nearest=MathF.Min(nearest,(ground-_camera.Position).Length+.3f);
        TrackPose? picked=null;
        for(int index=0;index<_sim.Network.EdgeCount;index++)
        {
            if(!_sim.Network.IsDrivable(index))continue;
            var edge=_sim.Network.Edge(index);var a=_sim.Network.Vertex(edge.A);var b=_sim.Network.Vertex(edge.B);
            var segment=b-a;float length=segment.Length;if(length<=.001f)continue;segment/=length;
            var offset=_camera.Position-a;float dot=Vector3.Dot(ray,segment);
            float d=Vector3.Dot(ray,offset),e=Vector3.Dot(segment,offset),denominator=1-dot*dot;
            if(denominator<.000001f)continue;
            float s=Math.Clamp((e-dot*d)/denominator,0,length);
            var railPoint=a+segment*s;float along=Vector3.Dot(railPoint-_camera.Position,ray);
            if(along<=0||along>=nearest||(railPoint-(_camera.Position+ray*along)).LengthSquared>.64f)continue;
            nearest=along;picked=new(){Edge=index,S=s,Dir=1};
        }
        if(picked is not {} pose)
        {
            _quickDrivePickDiagnostic88=$"no visible drivable rail ray hit; viewport={ClientSize} eye={_camera.Position} ray={ray} depth={nearest} edges={_sim.Network.EdgeCount}";
            return false;
        }
        bool mapped=new NativeRailPoseMap(_scene.Assets,_sim.Network,source.Route.Route).TryFromPose(pose,out coordinate);
        _quickDrivePickDiagnostic88=$"drawn edge={pose.Edge} s={pose.S} sourceMapped={mapped} source={coordinate} viewport={ClientSize} eye={_camera.Position} ray={ray}";
        return mapped;
    }

    private bool TryAdmitQuickDrivePlacement(NativeQuickDrivePlacementPlan plan,out string reason)
    {
        if(_sim is null||_nativeSession is null||_nativeSession.Suspended)
        {reason="No installed normal-world owner for a new train.";return false;}
        var driver=FindQuickDriveDriver();
        if(!_sim.TryAdmitQuickDrivePlacement(plan,out reason))return false;
        // The native append is committed. A later publication failure cannot
        // truthfully return "not placed" and invite a duplicate placement.
        try
        {
            _nativeSession.Readback.PublishControlInputs();
            _nativeSession.Readback.Publish(0f);
            CompleteQuickDriveDriverCreation(plan.Train,driver);
        }
        catch(Exception failure)when(failure is not OutOfMemoryException and not StackOverflowException)
        {
            Console.WriteLine("quickdrive: placed manager "+plan.Train.NativeIdentity+
                "; post-admission publication failed: "+failure);
            reason="Train created. Driver setup could not finish.";
            PlayerMessage(reason);
        }
        return true;
    }
}
