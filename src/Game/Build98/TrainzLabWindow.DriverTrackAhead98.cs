using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeManagerState? DriverHudManagerState98(Train? train) => HasSelectedNativeRouteManager
        ? ((NativeManagerClone)_quickDriveNativeSelection!.Manager).State
        : _sim?.NativeWorld is not null ? train?.NativeManager?.State : null;

    // ANG1 Train::GetSmoothedVelocity (0x563a64) reads the manager's +0x1e8 word.
    private float DriverHudSpeedMps98() => MathF.Abs(DriverHudManagerState98(ActiveShellTrain())?.SignedSpeed
        ?? ActiveUiSpeedKmh / 3.6f);

    private (NativeSpeedboard? Board, float? BoardMetres, int SignalIndex, float? SignalMetres)?
        ReadNativeDriverTrackAhead98()
    {
        if (_sim is not { NativeWorld: not null, PhysicalMembership: { } membership,
                         SourceTrackGraph: not null, LiveVehicleContacts: not null } world)
            return null;
        var vehicles = ActiveUiMembers();
        if (vehicles.Count == 0) return (null, null, -1, null);

        // ScriptHUD.FindTrackItems uses the actual velocity to choose which end
        // of the formation to search from. ANG1 GetTrainVelocity (0x56e470)
        // divides the first car's momentum by mass and applies its reversal byte.
        var first = vehicles[0];
        var dynamics = first.Dynamics;
        if (dynamics is null || dynamics.NativeMassKg <= 0) return null;
        float velocity = (float)(dynamics.NativeForce.Pipeline.Motion.Momentum / dynamics.NativeMassKg);
        if (membership.ControlOrientation(first) != 0) velocity = -velocity;
        bool forward = velocity >= 0f;
        var end = forward ? first : vehicles[^1];
        if (end.SourceGeometry is not { Coordinate.Edge: >= 0 } || world.IsDeferredVehicle(end))
            return (null, null, -1, null);
        // Vehicle::GetDirectionRelativeToTrain (0x51e25c) reads the member
        // reversal byte XOR 1. ScriptHUD complements it when backing up.
        bool localForward = (membership.ControlOrientation(end) == 0) == forward;

        TrainSim.SignalQuerySession83 search;
        try { search = world.JoinNativeSignalQuery83(end.SourceKey, localForward, localForward ? 1 : -1); }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException)
        {
            // Fitted-only and partially admitted content retains its existing HUD.
            return null;
        }

        NativeSpeedboard? board = null;
        float? boardMetres = null, signalMetres = null;
        int signalIndex = -1;
        // The source counts objects, including objects it cannot use. The
        // native cursor owns distance, facing, routing and its distance cap.
        for (int count = 0; count < 100 && search.Next() && !search.Exhausted; count++)
        {
            if (search.Peer is not { } hit) continue;
            if (board is null && hit.kind == "board" &&
                _driverSpeedboards.FirstOrDefault(row => row.Id == hit.key && row.SpeedMps is > 0f) is { } sign &&
                search.Facing())
            {
                board = sign;
                boardMetres = search.Distance;
            }
            if (signalIndex < 0 && hit.gsClass == "Signal" && _gslHost is { Available: true } host && search.Facing())
            {
                for (int i = 0; i < host.Signals.Count; i++)
                    if (host.Signals[i].RecordIds.Contains(hit.key, StringComparer.Ordinal))
                    {
                        signalIndex = i;
                        signalMetres = search.Distance;
                        break;
                    }
            }
            if (board is not null && signalIndex >= 0) break;
        }
        return search.Error is null ? (board, boardMetres, signalIndex, signalMetres) : null;
    }
}
