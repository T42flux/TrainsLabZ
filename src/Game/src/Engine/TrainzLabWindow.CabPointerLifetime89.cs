namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>Retire only this window's actual capture. Cold/restored source
    /// stores without a physical capture are not rewritten here.</summary>
    private void ReleaseCabControlPointer89(bool clearHover=true)
    {
        var held=_cabPointerControl;
        var hovered=clearHover?_cabHoverControl:null;
        // Release references first: sound callbacks may reenter UI/world teardown.
        _cabPointerControl=null;_cabPointerOwner=null;_cabPointerPosition=default;
        _cabAccessCapture89=false;
        if(clearHover){_cabAccessOpen89=false;_cabAccessOwner89=null;_cabAccessRows89.Clear();}
        if(clearHover)_cabHoverControl=null;
        try
        {
            if(held is{Pressed:true})held.EndPointer();
        }
        catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
        {CabPointerFailure89(error);}
        try
        {
            hovered?.SetHovered(false);
        }
        catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
        {CabPointerFailure89(error);}
    }

    private void CabPointerFailure89(Exception error)
    {
        CabScriptError=error.Message;
        // Reporting is best-effort during source-error/focus/unload cleanup.
        // Never recurse into this reporter if a log sink has already closed.
        try{DebugLog.Add(DebugSeverity.Error,"cab-pointer",CabScriptError);}
        catch(Exception){/* Keep capture cleanup running when logging fails. */}
        // No source history append or native notification queue during cleanup.
        // PlayerMessage sets the visible notice before its own diagnostic sink.
        try{PlayerMessage("Cab control failed: "+CabScriptError,recordHistory:false);}
        catch(Exception){/* Reporting must not interrupt capture cleanup. */}
    }

    /// <summary>A cached view/control key can outlive the native world or car
    /// which supplied it. Do not send an old capture's value into a new world's
    /// same textual source key. This lookup never creates/updates a cab owner.</summary>
    private bool CurrentCabPointerOwner89(CabControlRuntime owner)
        =>_sim is{} world&&_nativeSession is{Suspended:false} session&&ReferenceEquals(session.World,world)&&
          world.NativeWorld is{} native&&
          world.NativeCabControls.Contains(owner)&&native.MovementWorldOrder.Contains(owner.Vehicle)&&
          SelectedPlayerConsistHealthy93&&PlayerDrivingInputAllowed93;
}
