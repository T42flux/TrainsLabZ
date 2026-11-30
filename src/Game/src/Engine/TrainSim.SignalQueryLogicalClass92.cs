namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeSignalQueryLogicalClass92? signalQueryLogicalClasses92;
    internal void BindSignalQueryLogicalClasses92(NativeSignalQueryLogicalClass92 actualSource)
    {
        ArgumentNullException.ThrowIfNull(actualSource);
        if(signalQueryLogicalClasses92 is not null)throw new InvalidOperationException("Actual query GS class owner is already bound.");
        signalQueryLogicalClasses92=actualSource;queryPeerCache83=null;queryPeerCacheVersion83=-1;
    }
    private string SignalQueryGsClass92(string key,ulong nativeFlags)
        =>signalQueryLogicalClasses92?.Classify(key,nativeFlags)??NativeSignalQueryLogicalClass92.HeaderClass(nativeFlags);
}

public sealed partial class GslHost
{
    internal NativeSignalQueryLogicalClass92 PrepareSignalQueryLogicalClasses92()
        =>NativeSignalQueryLogicalClass92.Create(compiledSignalMapDir83,
            InProcessRegistry83??throw new InvalidOperationException("No actual registered query source."),Signals,RouteObjects,
            _defaultSignalBindings83??throw new InvalidOperationException("No actual typed default source provenance."));
}
