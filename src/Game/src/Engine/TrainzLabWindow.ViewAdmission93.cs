using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Scene? _viewAdmissionScene93;
    private string? _viewAdmissionSelection93;
    private Vector3 _viewAdmissionEye93;
    private bool _driverViewPending93;
    private string? _driverViewError93;
    private bool _viewStreaming94f1;

    private void ResetDistantViewAdmission93()
    {
        _viewAdmissionScene93=null;_viewAdmissionSelection93=null;_viewAdmissionEye93=default;
        _driverViewPending93=false;_driverViewError93=null;
    }

    private void UpdateDistantViewAdmission93(float aspect)
    {
        // Preserve existing deterministic command-line/capture fixtures. The
        // staged policy owns ordinary interactive Driver/Paused views only.
        if(!ShellActive||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused)||
            _options.ShellScenario is not null||_options.SmokeFrames>0||_options.ShotPath is not null||_shotList.Count>0||
            _scene is null||_renderer is null||_camera is null||DriverMapVisible)
        {
            if (_renderer is not null) _renderer.ProgressiveCameraSwitch97f11 = false;
            _driverViewPending93=false;_driverViewError93=null;return;
        }
        bool changed=!ReferenceEquals(_viewAdmissionScene93,_scene)||
            !string.Equals(_viewAdmissionSelection93,_activeSelectedVehicleKey,StringComparison.Ordinal)||
            ViewAdmissionPolicy93.Jump(_viewAdmissionEye93,_camera.Position,_renderer.Visibility136.ChunkDistanceMetres)||
            (ContinuousMapRequiresAdmission93&&_driverViewError93 is null);
        if(changed)
        {
            _viewAdmissionScene93=_scene;_viewAdmissionSelection93=_activeSelectedVehicleKey;
            _driverViewError93=null;_viewStreaming94f1=true;
        }
        _viewAdmissionEye93=_camera.Position;
        // build94-fix1 (user: no menu background / pause while assets load): the view is never covered and input is
        // never held. Missing track/road chunks of the new view stream in nearest first (worker decode, budgeted
        // uploads) while the world stays live; this keeps preparing them until the view is complete.
        _driverViewPending93=false;
        _renderer.ProgressiveCameraSwitch97f11 = _viewStreaming94f1;
        if(_viewStreaming94f1)
        {
            try{_viewStreaming94f1=!_renderer.PrepareDistantView93(_scene,_camera,aspect);}
            catch(Exception error)when(error is IOException or InvalidDataException or InvalidOperationException or NotSupportedException)
            {_viewStreaming94f1=false;DebugLog.Add(DebugSeverity.Error,"view-admission",error.ToString());}
        }
        ObserveContinuousMapAdmission93(false,null);
    }

    private void DrawDistantViewBackdrop93()
    {
        if(!_driverViewPending93||DriverMapVisible||_ui is null)return;
        _ui.Scale=EffectiveShellUiScale;_ui.Begin(ClientSize.X,ClientSize.Y);
        float w=ShellUiW,h=ShellUiH,d=DriverDp;
        EnsureLoadingSource74();
        _ui.Image(_loadingSourceBackground74!,0,0,w,h,Vector4.One);
        float band=MathF.Max(72*d,h*.08f);
        _ui.Rect(0,h-band,w,band,new(0,0,0,.8f));
        _ui.BeginClip(12*d,h-band,w-24*d,band);
        string message=_driverViewError93??"Preparing selected view: "+(_renderer?.ViewAdmissionPending93??0)+" track/road chunks remaining.";
        _ui.AndroidText(18*d,h-band+18*d,message,Vector4.One,d);
        _ui.EndClip();_ui.End();
        // Normal Driver/menu/selection HUD is painted next. This is not a
        // route Loading state, fake progress percentage or a second world owner.
    }
}
