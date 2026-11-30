using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeJunctionTargetOwner83? sourceJunctionTargets83;
    private NativeMapObjectIdentityMap? signalQueryMap83;
    internal void BindSourceJunctionTargets83(SceneAssets assets,NativeTrackObjectIdentities identities,
        NativeMapObjectIdentityMap map)
    {
        signalQueryMap83=map;
        if(SourceTrackGraph is not{HasJunctionContext:true} graph)return;
        if(sourceJunctionTargets83 is not null)throw new InvalidOperationException("Junction primary targets are already bound to this world.");
        sourceJunctionTargets83=new(assets,graph,identities,map);
    }
    /// <summary>Transport probe: would the live junction peer path resolve this key?
    /// This is the exact pre-condition of the reference peer's GslError.</summary>
    internal bool HasSourceJunctionTarget83(string routeId)
    {
        try
        {
            return TryResolveSourceJunctionTarget83(routeId,out _);
        }
        catch(InvalidOperationException)
        {
            return false;
        }
        catch(KeyNotFoundException)
        {
            return false;
        }
        catch(ArgumentException)
        {
            return false;
        }
    }

    private bool TryResolveSourceJunctionTarget83(string routeId,out NativeMapObjectIdentityMap.Entry entry)
    {
        entry=default;
        if(SourceTrackGraph is not{HasJunctionContext:true})return false;
        entry=(sourceJunctionTargets83??throw new InvalidOperationException("No current original Junction primary-object owner.")).Resolve(routeId);
        return true;
    }
}
