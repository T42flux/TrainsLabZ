using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// CAB-CATALOGUE: the Internal View camera of the vehicle actually being driven.
///
/// Before this file the internal view was one hard-coded pose: the DL500's
/// <c>camera2</c> entry [right 0.797, forward 0.476, up 0.547, yaw -0.057,
/// pitch -0.085] applied to every vehicle on every route. The archive declares a
/// different interior per locomotive, and each interior carries its own camera
/// record -- the BR HST Class 43 cab (-1:101168) is [right 0.42, forward 0.226,
/// up 0.236, yaw 0.000, pitch -0.157], i.e. the measured reference eye.
///
/// This hook resolves the interior from the leading vehicle's own kuid (via the
/// catalog's binding table), and applies that interior's camera entry to the eye
/// position and to the view yaw/pitch. A vehicle whose config declares no
/// interior leaves the previous camera pose unchanged, as original55aeb4 does.
/// </summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>True on the frames where the internal view owns the camera.</summary>
    public bool InteriorCameraActive { get; private set; }
    /// <summary>The interior kuid the internal camera was taken from ("" when the
    /// vehicle declares none or the mode is not an internal view).</summary>
    public string InteriorCameraKuid { get; private set; } = "";
    /// <summary>The vehicle whose interior supplied the camera entry.</summary>
    public string InteriorCameraVehicle { get; private set; } = "";
    public float InteriorCameraPitchRad { get; private set; }
    public float InteriorCameraYawOffsetRad { get; private set; }
    public int InteriorCameraUpdates { get; private set; }
    private float _interiorLookYaw, _interiorLookPitch;
    private string? _interiorLookTarget;

    /// <summary>PC pointer adaptation of the original interior camera's look
    /// offsets. These are relative to its target, rather than edits to the world
    /// camera angles which the next native target update would overwrite.</summary>
    private bool ApplyInteriorMouseDelta(float dx,float dy)
    {
        if(_driverCameraMode is not ("Internal View" or "Cab interior view")||_camera is null)return false;
        _interiorLookYaw+=dx*_camera.LookSensitivity;
        _interiorLookPitch-=dy*_camera.LookSensitivity;
        _interiorLookYaw=MathF.IEEERemainder(_interiorLookYaw,MathF.Tau);
        return true;
    }

    private void UpdateInteriorCamera()
    {
        try { UpdateInteriorCameraCore87(); }
        catch(Exception error) { CabCrashDiagnostics87.Report(error); throw; }
    }

    private TrainVehicle? ResolveDriverInteriorVehicle98(Train? train)
    {
        if (SelectedNativeRouteCameraVehicle() is { } split) return split;
        if (train is not { Vehicles.Count: > 0 }) return null;
        if (_sim is { NativeWorld: not null } world && ReferenceEquals(_activeSelectionSim, world) &&
            _activeSelectedVehicleKey is { } selectedKey &&
            train.Vehicles.FirstOrDefault(v => v.SourceKey == selectedKey) is { } selected &&
            CameraSaveAdmission137.HasAdmittedInterior98(selected, _scene?.Cabs))
            return selected;
        return train.Vehicles.FirstOrDefault(v => v.SourceKey == train.Driver?.VehicleKey)
            ?? train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0, train.Vehicles.Count - 1)];
    }

    private void UpdateInteriorCameraCore87()
    {
        CabCrashDiagnostics87.Clear();
        InteriorCameraActive = false;
        InteriorCameraKuid = "";
        InteriorCameraVehicle = "";
        InteriorCameraPitchRad=0;
        InteriorCameraYawOffsetRad=0;
        if (_camera is null || _network is null || _scene is null) return;
        if (_camera.SourceTunnelForward98 is null) _camera.Up=Vector3.UnitY;
        _scene.CurrentCabView=null;
        _scene.InternalCameraRequested=false;
        _scene.InternalCameraRefusal="";
        _scene.RequestedCabHasNoInterior=false;
        if (_driverCameraMode is not ("Internal View" or "Cab interior view"))
        {_interiorLookTarget=null;BindOriginalCabSounds();return;}
        _scene.InternalCameraRequested=true;
        Train? train = ActiveShellTrain();
        TrainVehicle? lead = ResolveDriverInteriorVehicle98(train);
        if(lead is null)return;
        CabCrashDiagnostics87.Target(lead.Name,lead.SourceKey,lead.Spec.Traincar,lead.SourceConsistIndex,lead.SourceVehicleIndex);
        string target=lead.SourceKey;
        if(_interiorLookTarget!=target)
        {_interiorLookYaw=_interiorLookPitch=0;_interiorLookTarget=target;}
        if(_scene.Cabs is not {} cabs||cabs.RenderAttachments is not {} attachments||
            !_scene.TryVehicleBodyFrame(lead.SourceConsistIndex,lead.SourceVehicleIndex,out var body)||
            body.NativeOrientation is not {} bodyOrientation)
        {_scene.InternalCameraRefusal="The interior target's original source frame is not available";return;}
        string traincar=lead.Spec.Traincar;
        bool reversed=(_sim?.PhysicalMembership?.ControlOrientation(lead)??0)!=0;
        var attachment=attachments.CabFrame(traincar,reversed);
        var localPosition=NativeVehicleRenderPlacement.ToRender(attachment.NativePosition);
        Vector3 attachmentWorld=body.Position+Vector3.TransformVector(localPosition,body.Rotation);
        string? interiorKuid=cabs.InteriorFor(lead.Name,traincar);
        var interior=cabs.CatalogueFor(interiorKuid);
        if(interior is null)
        {
            _scene.RequestedCabHasNoInterior=interiorKuid is null;
            _scene.InternalCameraRefusal=interiorKuid is null?$"'{lead.Name}' declares no interior":
                $"'{lead.Name}' declares interior {interiorKuid}, which is not imported";
            return;
        }
        CabCrashDiagnostics87.Interior(interior.AssetKuid,interior.CameraEntry);
        CabCrashDiagnostics87.Phase("camera-pose");
        float roll=_sim?.NativeWorld is not null
            ?NativeInteriorCameraPose.CabinRoll(_sim.Sway(lead).P2,lead.BodyDynamics.WheelSpeed,lead.BodyDynamics.Lateral):0;
        if(reversed)roll= -roll;
        Quaternion adjustment=NativeBodyEuler.FromAngles(new(0,roll,0),NativeBodyTrig.Sin,NativeBodyTrig.Cos);
        // The original camera record still owns elevation, distance from
        // the controls and default look. Align its lateral coordinate with the
        // matching side's original seat where the asset identifies a cushion.
        Vector3 eye = NativeVehicleRenderPlacement.ToNative(interior.DriverSeatEye97f11(_scene.Assets.Meshes));
        Quaternion attachmentOrientation=NativeBodyOrientation.FromMatrix(attachment.NativeOrientation);
        // The eye and look must use the SAME attachment frame as the room below.
        // Rear cabs rotate that frame; applying it only to the model leaves the
        // camera on the opposite side of the room and looking into its walls.
        Quaternion cameraFrame=NativeBodyOrientation.Multiply(bodyOrientation,attachmentOrientation);
        var pose=NativeInteriorCameraPose.Sample(NativeVehicleRenderPlacement.ToNative(attachmentWorld),
            cameraFrame,adjustment,eye,interior.CameraYawRad,interior.CameraPitchRad,
            _interiorLookYaw,_interiorLookPitch);
        _interiorLookPitch=pose.LookPitch;
        _camera.Position=NativeVehicleRenderPlacement.ToRender(pose.Position);
        Vector3 forward=Vector3.Normalize(pose.ForwardRender);
        _camera.Yaw=MathF.Atan2(forward.Z,forward.X);
        _camera.Pitch=MathF.Asin(Math.Clamp(forward.Y,-1,1));
        _camera.Up=Vector3.Normalize(pose.UpRender);
        _camera.Zoom = 1f;
        Matrix4 model=NativeVehicleRenderPlacement.Rotation(adjustment)*
            NativeVehicleRenderPlacement.Rotation(attachmentOrientation)*
            Matrix4.CreateTranslation(localPosition)*body.Model;
        var host=new CabHost{ConsistIndex=lead.SourceConsistIndex,VehicleIndex=lead.SourceVehicleIndex,
            VehicleName=lead.Name,ConsistName=_quickDriveNativeSelection is{} selected?_sim!.QuickDriveRouteName(selected):train!.Name,Up=body.Rotation.Row1.Xyz};
        _scene.CurrentCabView=new(host,interior.AssetKuid,model,body.Rotation.Row2.Xyz)
            {Controls=_sim?.CabControlsFor(lead),
                Animations83=_gslHost is{IsInProcess83:true} direct?direct.InProcessCabAnimation83(lead.SourceKey):null};
        InteriorCameraActive = true;
        InteriorCameraKuid = interior.AssetKuid;
        InteriorCameraVehicle = lead.Name;
        InteriorCameraPitchRad = interior.CameraPitchRad;
        InteriorCameraYawOffsetRad = interior.CameraYawRad;
        InteriorCameraUpdates++;
        // Selecting an interior while paused still attaches its actual source
        // cabin and reads current gauges once; no physics clock is advanced.
        CabCrashDiagnostics87.Phase("cab-controls-update");
        UpdateOriginalCabControls();
    }
}
