using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Exclusive editor transport over the REAL recovered native roaming
/// owner. Keyboard/held-button lookahead is port input transport; raw speed and
/// pivot travel are the unchanged native Tick law. No Driver/F20 state is shared.
/// Publish pivot displacement, not private orbit re-clamping, so existing editor
/// look/FOV zoom and the entering visible eye never snap/recenter.</summary>
public sealed class SurveyorNativeNavigation93
{
    public const float HeldInputLookaheadMetres=1000f; // Port input target distance, NOT a recovered native speed multiplier.
    private NativeRoamingCamera _native=new();
    private Camera? _camera;
    private Vector3 _lastPublished;
    public bool Adopted=>_native.IsAdopted;
    public Vector3 NativePivot=>_native.CurrentGroundPivot;
    public float LastAppliedPreference {get;private set;}=50;
    public string Status {get;private set;}="";
    private static bool Finite(Vector3 value)=>float.IsFinite(value.X)&&float.IsFinite(value.Y)&&float.IsFinite(value.Z);
    public void Reset(){_native.StopTravel();_native=new();_camera=null;Status="";}
    public void Block(){_native.StopTravel();}
    public bool Adopt(Camera actualCamera,Func<Vector3?> actualGroundPick)
    {
        ArgumentNullException.ThrowIfNull(actualCamera);ArgumentNullException.ThrowIfNull(actualGroundPick);
        var picked=actualGroundPick();
        if(picked is not{}ground||!Finite(ground)||(ground-actualCamera.Position).LengthSquared<=1e-8f)
        {Block();Status="Editor native navigation needs an actual loaded ground pick; no plane/train fallback was used.";return false;}
        var native=new NativeRoamingCamera();
        if(!native.Adopt(actualCamera.Position,actualCamera.Yaw,actualCamera.Pitch,ground))return false;
        native.AutoSteer=false;_native=native;_camera=actualCamera;_lastPublished=actualCamera.Position;Status="";return true;
    }
    public bool Move(Camera actualCamera,Vector3 direction,float seconds,float appliedPreference,
        Func<Vector3?> actualGroundPick,Func<float,float,float?> actualHeight,
        Func<Vector3,float,float?>? actualClearance=null,bool blocked=false)
    {
        ArgumentNullException.ThrowIfNull(actualCamera);ArgumentNullException.ThrowIfNull(actualGroundPick);ArgumentNullException.ThrowIfNull(actualHeight);
        if(blocked){Block();return false;}
        if(!Finite(direction)||!float.IsFinite(seconds)||seconds<=0||direction.LengthSquared<=1e-12f){Block();return false;}
        if(!float.IsFinite(appliedPreference)||appliedPreference<0||appliedPreference>100)throw new ArgumentOutOfRangeException(nameof(appliedPreference));
        if(!ReferenceEquals(_camera,actualCamera)||!_native.IsAdopted||actualCamera.Position!=_lastPublished)
        {
            if(!Adopt(actualCamera,actualGroundPick))return false;
        }
        Vector3 before=_native.CurrentGroundPivot;
        Vector3 target=before+Vector3.Normalize(direction)*HeldInputLookaheadMetres;
        if(!_native.SetTarget(target)){Block();return false;}
        _native.TerrainClearanceHeight=actualClearance;
        LastAppliedPreference=appliedPreference;
        // The raw applied value reaches the existing native implementation,
        // not Camera.MoveSpeed, an invented metres/second mapping or a dead branch.
        _native.Tick(seconds,actualHeight,appliedPreference);
        Vector3 delta=_native.CurrentGroundPivot-before,eye=actualCamera.Position+delta;
        float? floor=actualClearance?.Invoke(eye,NativeRoamingCamera.ClearanceRadius)??actualHeight(eye.X,eye.Z);
        if(!Finite(eye)||floor is not{}height||!float.IsFinite(height))
        {Reset();Status="Editor navigation stopped: destination terrain is unavailable; visible camera unchanged.";return false;}
        eye.Y=MathF.Max(eye.Y,height+1f);
        actualCamera.Position=eye;_lastPublished=eye;Status="";return delta.LengthSquared>0;
    }
}
