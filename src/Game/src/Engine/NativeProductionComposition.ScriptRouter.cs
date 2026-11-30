namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeScriptRouter? sourcePostedRouter;
    private readonly List<NativePostedMessages.Sender> sourcePostedSenders=[];
    public NativeScriptRouter? SourcePostedRouter=>sourcePostedRouter;

    /// <summary>Register the actual sender object closed over by a production
    /// service. It follows the one GSContext router on explicit source startup.
    /// Legacy scene/save contexts retain their original router topology.</summary>
    public void BindSourcePostedSender(NativePostedMessages.Sender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);
        if(!sourcePostedSenders.Contains(sender))sourcePostedSenders.Add(sender);
        if(sourcePostedRouter is {} owner)sender.Router=owner.Posted;
    }

    public NativeScriptRouter InitializeSourcePostedRouter(NativeScriptRouter.State? restored=null)
    {
        if(sourcePostedRouter is not null)
            throw new InvalidOperationException("The current world already owns its source script router.");
        // Switching contexts cannot invent an ordering between old separate
        // queues. Refuse populated topology instead of dropping/moving packets.
        var old=sourcePostedSenders.Select(s=>s.Router)
            .Concat(_messageRoutersPosted.Values).Concat(_cloneMessageRoutersPosted.Values)
            .Concat(_messageEndpoints.Values.Select(e=>e.Mail))
            .Append(_worldMessageRouter).Where(r=>r is not null).Distinct();
        if(old.Any(r=>r!.ReadyCount!=0||r.DelayedCount!=0))
            throw new InvalidOperationException("A populated legacy posted queue cannot be relabeled as the source global router.");
        var owner=restored is null?new NativeScriptRouter():NativeScriptRouter.Restore(restored);
        sourcePostedRouter=owner;
        foreach(var sender in sourcePostedSenders)sender.Router=owner.Posted;
        foreach(var train in _messageRouters.Keys.ToArray())_messageRouters[train]=owner.Names;
        foreach(var train in _messageRoutersPosted.Keys.ToArray())_messageRoutersPosted[train]=owner.Posted;
        foreach(var clone in _cloneMessageRouters.Keys.ToArray())_cloneMessageRouters[clone]=owner.Names;
        foreach(var clone in _cloneMessageRoutersPosted.Keys.ToArray())_cloneMessageRoutersPosted[clone]=owner.Posted;
        foreach(var endpoint in _messageEndpoints.Values)endpoint.BindSourceRouter(owner.Names,owner.Posted);
        _worldMessageRouterOwner=owner.Names;_worldMessageRouter=owner.Posted;
        return owner;
    }

    /// <summary>Root application outer-loop hook; do not call per manager or
    /// per fixed substep. This does not run compiled receiver lifecycle.</summary>
    public int AdvanceSourcePostedRouter(float actualOuterElapsed)
        =>sourcePostedRouter?.AdvancePostedPackets(actualOuterElapsed)??0;

    public void DisposeSourcePostedRouter()
    {sourcePostedRouter?.Dispose();sourcePostedRouter=null;}

    private NativeVehicleMessageEndpoint CreateSourceVehicleEndpoint(uint identity)
    {
        var endpoint=new NativeVehicleMessageEndpoint(identity);
        if(sourcePostedRouter is {} owner)endpoint.BindSourceRouter(owner.Names,owner.Posted);
        return endpoint;
    }
}
