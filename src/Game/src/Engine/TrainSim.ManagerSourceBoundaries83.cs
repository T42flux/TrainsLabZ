namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private bool managerSourceBoundaries83;
    private IReadOnlyList<NativeSignalQuerySources83.Auxiliary>? managerBoundarySources83;
    private IReadOnlyDictionary<uint,string[]>? managerBoundaryMembers83;
    private readonly Dictionary<NativeTrackObjectRegistry,NativeSignalQueryMetadata83> managerBoundaryMetadata83=[];

    internal IReadOnlyDictionary<string,ulong> BindManagerSourceBoundaries83()
    {
        if(managerSourceBoundaries83)throw new InvalidOperationException("Source manager boundaries are already bound.");
        var auxiliaries=sourceQueryAuxiliary83??throw new InvalidOperationException("Manager boundaries need their actual primary object sources.");
        auxiliaries.Activate();managerBoundarySources83=auxiliaries.Sources;
        managerBoundaryMembers83=NativeSignalQuerySources83.Members(auxiliaries.Sources);
        managerSourceBoundaries83=true;
        return auxiliaries.Sources.ToDictionary(p=>p.Key,p=>p.Flags,StringComparer.Ordinal);
    }

    internal NativeSignalQueryMetadata83? ManagerSourceBoundaryMetadata83(NativeTrackObjectRegistry registry)
    {
        if(!managerSourceBoundaries83)return null;
        if(!managerBoundaryMetadata83.TryGetValue(registry,out var metadata))
        {
            metadata=new(AuthoredGeometry!.Route,managerBoundarySources83!,managerBoundaryMembers83!,SourceTrackGraph!,registry,SourceMapTargetRegistryVersion83);
            managerBoundaryMetadata83.Add(registry,metadata);
        }
        metadata.ValidateRegistry();return metadata;
    }
}
