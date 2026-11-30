namespace TrainzLab.Engine;

public sealed partial class CompiledAiRuntime83
{
    /// <summary>Production manager lifetime, independent of signal/route permission.
    /// Null for component/reference hosts that do not own a native world.</summary>
    public Func<CompiledAiRequest83,bool>? RequestOwnerAlive91 {get;set;}

    private bool ReleaseRetiredManager91(Instance instance)
    {
        if(RequestOwnerAlive91 is not{}alive||alive(instance.Request))return false;
        const string reason="Native request manager retired after membership change.";
        CancelWait(instance,reason);
        instance.State=CompiledAiState83.Released;
        instance.Ownership=new(CompiledAiMode83.Script,"",reason,clockSeconds);
        // This is cancellation, never success, a new route, or permission to
        // control the joined manager. Its current driver/scheduler owns that.
        return true;
    }
}

public sealed partial class GslHost
{
    private bool CompiledAiRequestOwnerAlive91(CompiledAiRequest83 request)
    {
        var native=NativeServiceWorld?.NativeWorld??throw new InvalidOperationException("AI manager lifetime has no canonical native world.");
        if(native.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==request.ManagerIdentity))return true;
        // Own-target coupling already has a source-backed joined/reached path;
        // let that command consume its real Coupled message before retiring it.
        return inProcessDriverDomains83.TryGetValue(request.DriverKey,out var domain)&&
            domain.Request==request.Id&&DirectDriverCouplingJoined83(domain);
    }
}
