using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // The direct production backend already has an admitted native world and
    // concrete effect owner. It does not depend on the optional comparison-mode
    // command runtime's opt-in, nor send a request back into that same dispatcher.
    private void ApplyDirectControlRequest89(JsonElement request,CompiledCommandEffects83.CompiledControlDemand demand)
    {
        if(!IsInProcess83)throw new InvalidOperationException("Direct control requires the initialized in-process host.");
        var world=NativeServiceWorld??throw new InvalidOperationException("Direct control has no native world.");
        if(world.NativeWorld is null)throw new InvalidOperationException("Direct control has no admitted native manager registry.");
        int wire=request.GetProperty("train").GetInt32();
        if(demand.Dcc is null&&demand.Headlight is null&&demand.Highbeam is null&&demand.DitchFlashing is null&&
            demand.AutopilotMode is null&&demand.TargetEdge is null&&!demand.ClearTarget)
            throw new InvalidDataException("Direct control request has no control operation.");
        if(demand.Dcc is float dcc&&(!float.IsFinite(dcc)||dcc is < -1f or > 1f))
            throw new InvalidDataException("DCC control demand is not finite inside [-1,1].");
        if(demand.TargetEdge is int edge)
        {
            if(edge<0||edge>=world.Network.EdgeCount||!world.Network.IsDrivable(edge)||
                demand.TargetT is not float t||!float.IsFinite(t)||t is < 0f or > 1f)
                throw new InvalidDataException("Direct control target is not a current drivable track placement.");
        }
        else if(demand.TargetT is not null)
            throw new InvalidDataException("Direct control target distance has no track receiver.");

        uint identity;
        int requestId=request.TryGetProperty("id",out var id)?id.GetInt32():0;
        if(requestId>0)
        {
            // SendControl pins wire slots to identities BEFORE synchronous
            // direct dispatch. Never retarget an old slot after a split/delete.
            if(!_controlIdentityRequests.TryGetValue(requestId,out var receivers)||
                !receivers.TryGetValue(wire,out var pinned)||pinned is not uint current||current is 0 or uint.MaxValue)
                throw new InvalidDataException("Direct control has no pinned current native receiver.");
            identity=current;
        }
        else
        {
            // Internal authored effects issue an index-addressed request without
            // a transport id. Admit only its actual still-live application Train.
            if(wire<0||wire>=world.Trains.Count||world.Trains[wire].Consumed||world.Trains[wire].NativeIdentity is 0 or uint.MaxValue)
                throw new InvalidDataException("Direct control has no current source Train receiver.");
            identity=world.Trains[wire].NativeIdentity;
        }
        var owner=world.ResolveNativePriorityManager(identity);
        if(owner.Members.Count==0)throw new InvalidDataException("Direct control native manager has no current members.");
        if(owner.Clone is null)
        {
            var train=owner.Train;
            if(train.Consumed||!world.Trains.Contains(train)||train.NativeIdentity!=identity)
                throw new InvalidDataException("Direct control source Train ownership changed.");
            // This existing bound effect performs the application mirror and the
            // real DirectDriverControl83 native setters for this original Train.
            // No optional runtime admission or successful no-op when unbound.
            var effects=CompiledCommandEffects??throw new InvalidOperationException("Direct native control effect owner is not bound.");
            effects.ApplyControl(train,demand);
            return;
        }

        // A native clone is not world.Trains[wire]. Reuse its actual native
        // manager setter, not a guessed source Train or fitted planner target.
        if(demand.TargetEdge is not null)
            throw new NotSupportedException("Native clone track targets require the authored navigation owner.");
        var control=new GslTrainControl
        {
            Index=wire,Dcc=demand.Dcc,Headlight=demand.Headlight,
            Highbeam=demand.Highbeam,DitchFlashing=demand.DitchFlashing,
            AutopilotMode=demand.AutopilotMode,
        };
        if(demand.ClearTarget)world.ClearDirectDriverTarget83(identity);
        if(!world.TryApplyQuickDriveNativeControl(identity,control,out string reason))
            throw new InvalidOperationException(reason);
    }

    /// <summary>Notify an accepted UI operation that ALREADY used the actual
    /// native manager setter. Do not apply it again and reset Hold/mode/targets.
    /// Root must call only after the concrete UI/native operation succeeds.
    /// False means the non-direct backend retains its existing SendControl path.</summary>
    public bool TryNotifyAppliedNativeControl89(uint manager)
    {
        if(!IsInProcess83)return false;
        if(!_available)throw new InvalidOperationException("Native control notification host is unavailable.");
        var world=NativeServiceWorld??throw new InvalidOperationException("Native control notification has no world.");
        var current=world.ResolveNativePriorityManager(manager);
        if(current.Members.Count==0)throw new InvalidDataException("Native control notification receiver has no current members.");
        NotifyDirectAchievementActivity83(cab:false);
        return true;
    }
}
