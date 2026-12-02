using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed record ContinuousMapSnapshot93(int Version,float FlatPlane,float PreferredPitch,bool FullMap,bool OriginalLarge,float[] Centre,float Scale,float Heading,float? RequestedRadius=null);

/// <summary>Port interaction owner around the REAL native orbit/snapshot APIs.
/// Root MapTransitionMath93 is the single blend/projection/terrain law. Native
/// Tick remains the only dolly easing law; no second simulated camera/world.</summary>
internal sealed class ContinuousMapController93
{
    private readonly NativeRoamingCamera _native;
    private bool _originalLarge,_blockedUntilRelease;
    private float _requested,_lastTerrainWeight,_coverAge;
    private const float PortFullMapTolerance93=.5f,PortExitHysteresis93=20f,PortCoverSeconds93=.2f;
    public bool Active {get;private set;}
    public bool FullMap {get;private set;}
    public bool AwaitingAdmission {get;private set;}
    public bool AdmissionFailed {get;private set;}
    public bool OwnsGesture {get;private set;}
    public float FlatPlane {get;private set;}
    public float PreferredPitch {get;private set;}
    public bool OriginalLarge=>_originalLarge;
    public float RequestedRadius=>_requested;
    public void RestoreOriginalLarge(bool value)=>_originalLarge=value;
    public void RestoreRequestedRadius(float? value)
    {if(value is float radius){if(!float.IsFinite(radius)||radius<=0)throw new InvalidDataException("Invalid saved requested camera radius.");_requested=radius;}}
    public float Radius=>_native.CurrentDollyDistance;
    public bool StableView=>Active&&(FullMap||CoverOpacity>0||Radius>=MapTransitionMath93.TopDownRadius);
    public float CoverOpacity {get;private set;}
    public float Opacity=>FullMap?1:Math.Max(MapTransitionMath93.Opacity(Radius),CoverOpacity);
    public bool PlanarInput=>Active&&(FullMap||MapTransitionMath93.Opacity(Radius)>0);
    public bool BlocksOperations=>Active&&(PlanarInput||CoverOpacity>0||AwaitingAdmission);
    public ContinuousMapController93(NativeRoamingCamera native)=>_native=native;
    public void Start(float plane,float preferredPitch,bool fullMap)
    {
        if(!_native.IsAdopted||!float.IsFinite(plane)||!float.IsFinite(preferredPitch))throw new InvalidOperationException("Actual adopted camera required.");
        if(!Active)_originalLarge=_native.AllowLargeDollyRange;
        Active=true;FullMap=fullMap;OwnsGesture=false;_blockedUntilRelease=false;FlatPlane=plane;PreferredPitch=Math.Clamp(preferredPitch,-MathF.PI*.5f,0);
        _requested=Math.Clamp(_native.DesiredDollyDistance,NativeRoamingCamera.MinimumDollyDistance,
            fullMap||_native.AllowLargeDollyRange?NativeRoamingCamera.LargeMaximumDollyDistance:NativeRoamingCamera.NormalMaximumDollyDistance);
        if(fullMap)_native.AllowLargeDollyRange=true;_lastTerrainWeight=fullMap?1:0;
        CoverOpacity=fullMap?1:0;_coverAge=0;AwaitingAdmission=AdmissionFailed=false;
    }
    public void Stop(bool restoreLarge=true)
    {if(Active&&restoreLarge)_native.AllowLargeDollyRange=_originalLarge;Active=FullMap=OwnsGesture=AwaitingAdmission=AdmissionFailed=false;CoverOpacity=0;_blockedUntilRelease=false;}
    public bool Input(bool allowed,bool held)
    {
        if(!allowed){if(OwnsGesture||PlanarInput){_requested=Radius;_native.StopTravel();WriteRequest();}OwnsGesture=false;_blockedUntilRelease|=held;return false;}
        if(_blockedUntilRelease){if(!held)_blockedUntilRelease=false;return false;}
        return Active;
    }
    public void RequestRadius(float radius)
    {
        if(!Active||_blockedUntilRelease||!float.IsFinite(radius))return;
        _requested=Math.Clamp(radius,NativeRoamingCamera.MinimumDollyDistance,NativeRoamingCamera.LargeMaximumDollyDistance);BeginZoom();
        if(FullMap&&_requested<MapTransitionMath93.PortMapRadius-PortExitHysteresis93){FullMap=false;RequireAdmission();}
        WriteRequest();
    }
    public void BeginZoom(){if(Active&&!_blockedUntilRelease){OwnsGesture=true;_native.AllowLargeDollyRange=true;_native.StopTravel();}}
    public void ReadNativeRequest() => ReadNativeRequest(userGesture: true);
    
    public void AdoptWorldPose()
    {
        ReadNativeRequest(userGesture: false);
        PreferredAngle(_native.Pitch);
    }

    private void ReadNativeRequest(bool userGesture)
    {
        if (!Active) return;
        _requested = Math.Clamp(_native.DesiredDollyDistance, NativeRoamingCamera.MinimumDollyDistance,
            _native.AllowLargeDollyRange ? NativeRoamingCamera.LargeMaximumDollyDistance : NativeRoamingCamera.NormalMaximumDollyDistance);
        if (userGesture) OwnsGesture = true;
    }
    public void PreferredAngle(float pitch){if(Active&&Radius<MapTransitionMath93.TopDownRadius&&float.IsFinite(pitch))PreferredPitch=Math.Clamp(pitch,-MathF.PI*.5f,0);}
    public void RequestFullMap()=>RequestRadius(MapTransitionMath93.PortMapRadius);
    public void RequireAdmission(){AwaitingAdmission=true;AdmissionFailed=false;CoverOpacity=1;_coverAge=0;}
    public void ObserveAdmission(bool pending,bool failed)
    {
        if(!Active||FullMap)return;
        if(pending||failed){RequireAdmission();AdmissionFailed=failed;return;}
        if(AwaitingAdmission){AwaitingAdmission=false;AdmissionFailed=false;_coverAge=0;WriteRequest();}
    }
    private void WriteRequest()
    {
        var state=_native.Capture();float request=AwaitingAdmission?state.CurrentDollyDistance:CoverOpacity>0&&!FullMap?Math.Max(_requested,MapTransitionMath93.TopDownRadius):_requested;
        if(state.DesiredDollyDistance==request)return;state.DesiredDollyDistance=request;Restore(state);
    }
    public void BeforeNativeTick()
    {
        if(!Active)return;
        if(OwnsGesture||FullMap||Radius>NativeRoamingCamera.NormalMaximumDollyDistance)_native.AllowLargeDollyRange=true;WriteRequest();
        if(Radius<MapTransitionMath93.TopDownRadius&&OwnsGesture)
            _native.Turn(0,PreferredPitch-_native.Pitch);
    }
    public float? Terrain(float? actual)
    {
        float weight=FullMap?1:MapTransitionMath93.Opacity(Radius);
        return weight==0?actual:MapTransitionMath93.Terrain(actual,FlatPlane,weight);
    }
    public void AfterNativeTick(float seconds,Func<float,float,float?> height)
    {
        if(!Active)return;
        float weight=FullMap?1:MapTransitionMath93.Opacity(Radius);
        if(weight>0||_lastTerrainWeight>0||StableView)
        {
            var state=_native.Capture();var current=new Vector3(state.CurrentGroundPivot[0],state.CurrentGroundPivot[1],state.CurrentGroundPivot[2]);
            var desired=new Vector3(state.DesiredGroundPivot[0],state.DesiredGroundPivot[1],state.DesiredGroundPivot[2]);
            current.Y=MapTransitionMath93.Terrain(height(current.X,current.Z),FlatPlane,weight)??current.Y;
            desired.Y=MapTransitionMath93.Terrain(height(desired.X,desired.Z),FlatPlane,weight)??desired.Y;
            float correction=(state.Eye[1]-state.PreviousRawEyeHeight)*(1-weight);
            Reframe(state,current,desired,StableView?MapTransitionMath93.SafeTopDownPitch:state.Pitch,correction);
        }
        _lastTerrainWeight=weight;
        if(!FullMap&&!AwaitingAdmission&&Radius>=MapTransitionMath93.PortMapRadius-PortFullMapTolerance93&&_requested>=MapTransitionMath93.PortMapRadius)FullMap=true;
        if(!FullMap&&!AwaitingAdmission&&CoverOpacity>0&&float.IsFinite(seconds)&&seconds>0)
        {
            _coverAge+=seconds;float t=Math.Clamp(_coverAge/PortCoverSeconds93,0,1);
            CoverOpacity=MapTransitionMath93.Opacity(MapTransitionMath93.PortMapRadius-(MapTransitionMath93.PortMapRadius-MapTransitionMath93.TopDownRadius)*t);
        }
        if(!FullMap&&!PlanarInput&&!AwaitingAdmission&&CoverOpacity==0&&MathF.Abs(Radius-_requested)<.02f)OwnsGesture=false;
    }
    public void TickMap(float seconds, float dollySpeed = 1f)
    {
        if(!Active||!FullMap)return;BeforeNativeTick();
        _native.TerrainClearanceHeight=(_,_)=>FlatPlane;
        _native.Tick(seconds,(_,_)=>FlatPlane,dollySpeed:dollySpeed);AfterNativeTick(seconds,(_,_)=>FlatPlane);
    }
    public void SetCentre(Vector2 centre,bool rebaseForReturn,Func<float,float,float?> height)
    {
        if(!Active||!float.IsFinite(centre.X)||!float.IsFinite(centre.Y))return;
        if(rebaseForReturn&&height(centre.X,centre.Y) is float ground&&float.IsFinite(ground))FlatPlane=ground;
        var state=_native.Capture();var pivot=new Vector3(centre.X,FlatPlane,centre.Y);
        Reframe(state,pivot,pivot,MapTransitionMath93.SafeTopDownPitch,0);
    }
    public void Pan(Vector2 centre,Func<float,float,float?> height)
    {
        if(!Active||!float.IsFinite(centre.X)||!float.IsFinite(centre.Y))return;
        var state=_native.Capture();
        var pivot=new Vector3(centre.X,Terrain(height(centre.X,centre.Y))??state.CurrentGroundPivot[1],centre.Y);
        Reframe(state,pivot,pivot,state.Pitch,state.Eye[1]-state.PreviousRawEyeHeight);
    }
    public void RebaseForReturn(Func<float,float,float?> height)
    {var p=_native.CurrentGroundPivot;SetCentre(new(p.X,p.Z),true,height);}
    private void Reframe(NativeRoamingCamera.Snapshot state,Vector3 current,Vector3 desired,float pitch,float correction)
    {
        Vector3 forward=new(MathF.Cos(pitch)*MathF.Cos(state.Yaw),MathF.Sin(pitch),MathF.Cos(pitch)*MathF.Sin(state.Yaw));
        Vector3 raw=current-forward*state.CurrentDollyDistance,eye=raw+Vector3.UnitY*correction;
        state.CurrentGroundPivot=[current.X,current.Y,current.Z];state.DesiredGroundPivot=[desired.X,desired.Y,desired.Z];
        state.Pitch=pitch;state.Eye=[eye.X,eye.Y,eye.Z];state.PreviousRawEyeHeight=raw.Y;state.SmoothedEyeHeight=eye.Y;
        state.TravelEnabled=false;state.AllowLargeDollyRange=true;Restore(state);
    }
    private void Restore(NativeRoamingCamera.Snapshot state)
    {if(!_native.Restore(state,out string reason))throw new InvalidDataException("Continuous Map native pose refused: "+reason);}
}
