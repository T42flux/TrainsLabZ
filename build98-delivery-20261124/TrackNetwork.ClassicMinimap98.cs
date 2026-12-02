using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    private HashSet<int>? _mapHiddenRail98;

    internal bool MapShowsRail98(int edge) =>
        _edges[edge].Class == 0 && _mapHiddenRail98?.Contains(edge) != true;

    private void BindDriverMapVisibility98(SceneAssets assets)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.VisibleOnMinimap98 == false)) return;

        bool Hidden(string key) => assets.SplineAssets.TryGetValue(key, out var asset) &&
            asset.VisibleOnMinimap98 == false;

        if (assets.NativeCompletion93 is { } completion)
        {
            foreach (var (handle, edges) in completion.Rail.PathEdges)
                if (Hidden(completion.Geometry.Links[handle].Kuid)) Hide(edges);
            return;
        }

        SourceLinkEdgeIndex88? index = null;
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != "rail" || !Hidden(link.Kuid)) continue;
            Hide(ResolveHandleSourceEdges(assets, link.Handle, out _, index ??= new(assets)));
        }

        void Hide(int[] edges)
        {
            foreach (int edge in edges)
                (_mapHiddenRail98 ??= new()).Add(_sourceEdgeUnion[(0, edge)]);
        }
    }
}
