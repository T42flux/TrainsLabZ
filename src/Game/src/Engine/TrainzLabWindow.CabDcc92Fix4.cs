namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // fix4: in DCC mode the DCC controller drives the engine throttle/reverser, so the per-tick cab readback no
    // longer copies them into the power levers (that pulled a lever back while it was dragged: the reported jitter).
    // The levers show the DCC setting instead, moved only when the DCC setting changes from somewhere else (HUD,
    // keys, AI). A change made by a cab lever is recorded, so that lever stays where the player put it.
    private float _cabDccShown92Fix4=float.NaN;
    private object? _cabDccOwner92Fix4;
    private void NoteCabLeverDcc92Fix4()=>_cabDccShown92Fix4=_driverDcc;
    // The DCC demand drives the active train, or the QuickDrive route consist selected instead of it.
    private bool DccDrivesCab92Fix4(TrainVehicle car)=>HasSelectedNativeRouteManager?SelectedNativeRouteMembers().Contains(car):
        ActiveShellTrain() is {} train&&train.Vehicles.Contains(car);
    // The cab vehicle whose power levers the DCC display owns this update (null: ordinary engine readback).
    private TrainVehicle? DccCabVehicle92Fix4()=>_sim is {NativeDriverMode:0}&&_scene?.CurrentCabView?.Controls is {} owner&&
        DccDrivesCab92Fix4(owner.Vehicle)?owner.Vehicle:null;
    private void ShowDccOnCabLevers92Fix4()
    {
        if(_sim is not {} world||world.NativeDriverMode!=0||_scene?.CurrentCabView?.Controls is not {} owner)return;
        var car=owner.Vehicle;
        if(!DccDrivesCab92Fix4(car))return;
        if(!ReferenceEquals(owner,_cabDccOwner92Fix4)){_cabDccOwner92Fix4=owner;_cabDccShown92Fix4=float.NaN;}
        float dcc=_driverDcc;
        if(!float.IsFinite(dcc)||dcc==_cabDccShown92Fix4)return;
        _cabDccShown92Fix4=dcc;
        float power=Math.Clamp(MathF.Abs(dcc),0,1);
        void Show(string name,float value){if(owner.Controls.TryGetValue(name,out var c)&&!c.Pressed)c.SetValue(value);}
        if(world.GetNativeEngineSetting(car,"regulator").HasValue){Show("regulator",power);return;}
        // Same scale as ReadCabPower92, which turns a dragged lever into the DCC setting.
        var notches=world.GetNativeEngineParam(car,"throttle-notches");
        float max=notches.HasValue&&notches.Value>0?notches.Value:8;
        Show("throttle_lever",power*max);
        if(dcc>0)Show("reverser_lever",2);else if(dcc<0)Show("reverser_lever",0);
        if(owner.Controls.TryGetValue("throttle_brake_lever",out var combined)&&!combined.Pressed)
        {
            // Same mapping as the original combined-lever readback, with the DCC power in place of the engine throttle.
            float middle=(combined.Maximum-combined.Minimum+1f)/2f;
            var auto=world.GetNativeEngineSetting(car,"train-auto-brake");
            float brakes=auto.HasValue?auto.Value:0;
            combined.SetValue(brakes>0?brakes<2?middle+(brakes-1)*.1f*middle:
                brakes<3?1.1f*middle+(brakes-2)*.9f*middle:combined.Maximum:middle-power*max);
        }
    }
}
