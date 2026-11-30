using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>M3.2a: window-bound compiled command effect owners.
///
/// Bound once after the host/world/audio exist (see TrainzLabWindow.cs). The delegates only
/// serve the optional compiled command path and direct in-process native control requests.
/// They reuse the existing application owners: AudioEngine horn/bell,
/// Train.ApplyVmControl for the native control demand, the decoded TryAutoCouple merge and
/// the existing decouple-mode entry.</summary>
public sealed partial class TrainzLabWindow
{
    private void BindCompiledCommandEffects()
    {
        if (_gslHost is not { } host || _audio is null || _sim is null) return;
        host.CompiledCommandEffects = new CompiledCommandEffects83
        {
            StartHorn = StartCompiledHornEffect,
            SetBell = SetCompiledBellEffect,
            ApplyControl = ApplyCompiledControlEffect,
            TryCouple = TryCompiledCoupleEffect,
            TryDecouple = TryCompiledDecoupleEffect,
        };
    }

    private void StartCompiledHornEffect(Train train, TrainVehicle? car, string hornId)
    {
        if(_gslHost is{IsInProcess83:true} direct&&_sim is{}world)
        {
            uint identity=car is null?train.NativeIdentity:world.NativeManagerIdentityOf(car);
            direct.SoundHornInProcess83(identity);
            return;
        }
        if (_audio is null || string.IsNullOrWhiteSpace(hornId)) return;
        Vector3? position = car is null
            ? HornPosition(train)
            : _network?.PositionAt(car.Pose);
        _audio.StartHorn(hornId, position, 1f, "horn:player", train.Name);
    }

    private void SetCompiledBellEffect(Train train, bool on)
    {
        if(_gslHost is{IsInProcess83:true} direct)
        {
            direct.SetInProcessBellState83(train.NativeIdentity,on);
            if(ActiveShellTrain()?.NativeIdentity==train.NativeIdentity)_bellOn=on;
            return;
        }
        if (_bellOn != on) ToggleBell(train);
    }

    private void ApplyCompiledControlEffect(Train train,
        CompiledCommandEffects83.CompiledControlDemand demand)
    {
        if (_network is null || _sim is null)
        {
            if (_gslHost is { IsInProcess83: true })
                throw new InvalidOperationException("The direct native control window owner is unavailable.");
            return;
        }
        if (demand.ClearTarget && demand.TargetEdge is null)
            _sim.ClearTargetReference(train);
        train.ApplyVmControl(new GslTrainControl
        {
            Index = _sim.Trains.IndexOf(train),
            Dcc = demand.Dcc,
            Headlight = demand.Headlight,
            Highbeam = demand.Highbeam,
            DitchFlashing = demand.DitchFlashing,
            AutopilotMode = demand.AutopilotMode,
            Target = demand.ClearTarget || demand.TargetEdge is not int edge ? null
                : new GslTrainTarget { Edge = edge, T = demand.TargetT ?? 0f, Ok = true },
        }, _network);
        if(_gslHost is{IsInProcess83:true}&&(demand.AutopilotMode is not null||demand.Dcc is not null))
        {
            // This is the actual index-addressed M3 setter boundary. Sticky
            // frame telemetry remains readback and must not repeat these
            // writes, especially the native DCC setter's Hold reset.
            int mode=demand.AutopilotMode??(int)_sim.ResolveNativePriorityManager(train.NativeIdentity).ManagerGraph.State.ControlType;
            _sim.DirectDriverControl83(train.NativeIdentity,mode,demand.Dcc);
        }
        if (demand.Headlight is bool headlight)
        {
            train.Headlight = headlight;
            _sessionDirty = true;
        }
        if (demand.Highbeam is bool beam) train.Highbeam = beam;
        if (demand.DitchFlashing is bool ditch) train.DitchFlashing = ditch;
    }

    private CompiledCommandEffects83.EffectResult TryCompiledCoupleEffect(Train train)
    {
        if (_sim is null) return new(false, "No native world for the couple effect.");
        try
        {
            if (!_sim.TryAutoCouple(train, out Train? other, out string reason))
                return new(false, reason);
            if (other is not null) ApplyTrainPoses(other);
            ApplyTrainPoses(train);
            RefreshTrainHorns();
            return new(true, reason, other);
        }
        catch (Exception error) when (error is InvalidDataException
            or NotSupportedException or InvalidOperationException)
        {
            return new(false, error.Message);
        }
    }

    private CompiledCommandEffects83.EffectResult TryCompiledDecoupleEffect(Train train)
    {
        if (train.Vehicles.Count < 2)
            return new(false, "The consist has no interior coupling to decouple.");
        if (MathF.Abs(train.Speed) > .01f)
            return new(false, "The consist must be stopped before its coupling is released.");
        ToggleDecoupleMode();
        if (!DecoupleModeActive)
            return new(false, "The decouple entry is not available for this consist.");
        return new(true, "Decouple mode enabled.");
    }
}
