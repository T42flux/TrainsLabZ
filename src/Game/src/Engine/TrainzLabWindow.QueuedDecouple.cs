using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string DriverCommandPending = "pending: coupling marker input";
    private sealed record QueuedDecouple(Train Train, DriverAssignment Driver,
        DriverCommandState Command, int Index, TrainVehicle[] Members, TrainVehicle? NamedVehicle);
    private QueuedDecouple? _queuedDecouple;
    internal Train? DecoupleTargetTrain => _decoupleTrain;

    // The compiled schedule exposes vehicleName. Its autonomous cut-side policy has not
    // been recovered. Preserve that property and ask for a real adjacent coupling marker;
    // never manufacture an AI cut or treat opening the UI as command completion.
    private string BeginQueuedDecouple(Train train, DriverAssignment driver,
        DriverCommandState? command)
    {
        if (_sim is null || !_sim.Trains.Contains(train) || train.Consumed)
            return "Decouple command refused: the queued train is no longer live.";
        if (!ReferenceEquals(train.Driver,driver))
            return "Decouple command refused: this driver does not own the queued train.";
        if (train.Vehicles.Count<2 || !float.IsFinite(train.Speed) || MathF.Abs(train.Speed)>.01f ||
            train.ControlOwner!=TrainControlOwner.Manual)
            return "Decouple command requires a stopped manual train with an interior coupling.";
        if (command is null || command.Kuid!="-3:10082")
            return "Decouple command needs its retained queue properties.";
        if (_queuedDecouple is { } pending)
        {
            if (ReferenceEquals(pending.Train,train) && ReferenceEquals(pending.Driver,driver) &&
                ReferenceEquals(pending.Command,command) && pending.Index==driver.Index &&
                pending.Members.SequenceEqual(train.Vehicles) && _decoupleMode)
                return DriverCommandPending;
            return "Decouple command refused: another coupling selection is still pending.";
        }
        if (_decoupleMode && !ReferenceEquals(_decoupleTrain,train))
            return "Decouple command refused: another train owns the open coupling markers.";
        TrainVehicle? named=null;
        if (command.Properties.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined or JsonValueKind.Null))
            return "Decouple command refused: properties must be an object.";
        if (command.Properties.ValueKind==JsonValueKind.Object)
        foreach(var property in command.Properties.EnumerateObject())
        {
            if (!property.Name.Equals("vehicleName",StringComparison.OrdinalIgnoreCase))
                return "Decouple command refused: unrecovered property '"+property.Name+"'.";
            string name=DriverAssignment.Scalar(property.Value);
            var matches=train.Vehicles.Where(v=>v.Name==name).ToArray();
            if(matches.Length!=1)
                return "Decouple command refused: vehicleName does not identify one vehicle in the queued train.";
            named=matches[0];
        }
        _queuedDecouple=new(train,driver,command,driver.Index,train.Vehicles.ToArray(),named);
        _decoupleTrain=train;
        CaptureDecoupleSelection118(train,train.Vehicles);
        if(_sim.NativeWorld is not null)_decoupleRouteTarget=new(_sim,train,train.NativeIdentity);
        _decoupleMode=true;
        _driverMenuOpen=_driverCameraOpen=_driverToolsOpen=_driverHelpOpen=false;
        CloseDriverCommandMenu();
        driver.Refusal=null;
        LastDriverCommandResult="Decouple: awaiting a coupling marker on "+train.Name+".";
        return DriverCommandPending;
    }

    private bool QueuedDecoupleAllowsCut(Train train,int cut)
    {
        if(cut<=0 || cut>=train.Vehicles.Count)return false;
        if(_queuedDecouple is not { } pending)return ReferenceEquals(_decoupleTrain,train);
        if(!ReferenceEquals(pending.Train,train) || !ReferenceEquals(train.Driver,pending.Driver) ||
            pending.Index!=pending.Driver.Index || pending.Index>=pending.Driver.Commands.Count ||
            !ReferenceEquals(pending.Driver.Commands[pending.Index],pending.Command) ||
            !pending.Members.SequenceEqual(train.Vehicles))return false;
        return pending.NamedVehicle is null || ReferenceEquals(train.Vehicles[cut-1],pending.NamedVehicle) ||
            ReferenceEquals(train.Vehicles[cut],pending.NamedVehicle);
    }

    private void CompleteQueuedDecouple(Train train)
    {
        if(_queuedDecouple is not { } pending || !ReferenceEquals(pending.Train,train))return;
        // Driver follows its vehicle during a split; use the retained driver identity.
        if(pending.Driver.Index==pending.Index && pending.Index<pending.Driver.Commands.Count &&
            ReferenceEquals(pending.Driver.Commands[pending.Index],pending.Command))
        {
            pending.Driver.Index++;pending.Driver.WaitUntil=null;pending.Driver.Refusal=null;
            LastDriverCommandResult="Decouple: target coupling split completed on "+train.Name+".";
        }
        _queuedDecouple=null;
    }

    internal void CancelQueuedDecouple(string reason)
    {
        if(_queuedDecouple is not { } pending)return;
        pending.Driver.Running=false;pending.Driver.Refusal=reason;
        _queuedDecouple=null;
    }
}
