using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Operation-local indexes for repeated authored-path validation. Create
/// inside one immutable topology/style batch, never retain across source edits or
/// scenes. Paths, endpoints, styles and lengths are still validated on every call;
/// no resolved path or owner permission is cached.</summary>
public sealed class SourceLinkEdgeIndex88
{
    private readonly SceneAssets _assets;
    private readonly Dictionary<uint,LinkHandle> _handles = new();
    private readonly Dictionary<TrackData,(List<SplineStyleRun> Styles,
        Dictionary<(int,int),int> Pairs,string?[] StyleAt)> _sources = new();

    public SourceLinkEdgeIndex88(SceneAssets assets)
    {
        _assets=assets;
        // The original linear lookup selects the first matching handle.
        foreach(var handle in assets.LinkHandles)_handles.TryAdd(handle.Handle,handle);
    }

    internal LinkHandle? Find(SceneAssets assets,uint handle)
    {
        if(!ReferenceEquals(_assets,assets))
            throw new InvalidOperationException("Source edge index belongs to another scene owner.");
        return _handles.GetValueOrDefault(handle);
    }

    internal (Dictionary<(int,int),int> Pairs,string?[] StyleAt) For(
        TrackData source,List<SplineStyleRun> styles)
    {
        if(_sources.TryGetValue(source,out var prior))
        {
            if(!ReferenceEquals(prior.Styles,styles))
                throw new InvalidOperationException("Source edge index styles changed during its operation.");
            return (prior.Pairs,prior.StyleAt);
        }
        var pairs=new Dictionary<(int,int),int>();
        var styleAt=new string?[source.VertexCount];
        foreach(var run in styles)
            for(int v=run.VertexStart;v<run.VertexStart+run.VertexCount;v++)styleAt[v]=run.Kuid;
        // Preserve the original last-edge-wins rule for duplicate endpoint pairs.
        for(int e=0;e<source.EdgeCount;e++)
        {
            int x=(int)source.Edges[2*e],y=(int)source.Edges[2*e+1];
            pairs[(Math.Min(x,y),Math.Max(x,y))]=e;
        }
        _sources.Add(source,(styles,pairs,styleAt));
        return (pairs,styleAt);
    }
}
