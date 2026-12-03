using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Typed current-source integration. Immutable packaged provenance is
/// checked against the ORIGINAL source; current geometry/identities come only
/// from the separately authenticated complete native contribution.</summary>
internal static class NativeCompletionBindings93
{
    internal static NativeRuntimeConversion93 Require(SceneAssets assets)
    {
        var c=assets.NativeCompletion93??throw new InvalidOperationException("Current native conversion is absent.");
        if(c.Original.MapId!=assets.MapId||!string.Equals(Path.GetFullPath(c.Original.AssetsDir),Path.GetFullPath(assets.AssetsDir),StringComparison.OrdinalIgnoreCase)||
            !ReferenceEquals(assets.AuthoredRoute,c.Geometry.Source)||!ReferenceEquals(assets.AuthoredTerrain,c.Terrain)||c.Geometry.TrkSha256!=c.Composition.GraphSha256||
            c.Composition.RouteSha256!=c.Snapshot.CurrentHashes["route/mapfile.trk"]||c.Composition.SessionSha256!=c.Snapshot.CurrentHashes["session/profile.trk"])
            throw new InvalidDataException("Current native consumers do not share the exact paired graph/source generation.");
        return c;
    }
    internal static IReadOnlyDictionary<uint,NativeSourceBridgeProjection> BridgeInputs(SceneAssets assets,SourceBridgeSpecifications specifications)
    {
        if(assets.NativeCompletion93 is null)return specifications.Bind(assets.MapId,assets.AuthoredRoute!,assets.UserTrackInput93);
        var c=Require(assets);
        if(!ReferenceEquals(specifications,c.Original.SourceBridgeSpecifications))throw new InvalidDataException("Current native source borrowed another BridgeSpec registry.");
        _=specifications.Bind(c.Original.MapId,c.Original.AuthoredRoute!); // original raw policy/hash remains original
        var result=new Dictionary<uint,NativeSourceBridgeProjection>();
        foreach(var link in c.Geometry.Source!.Links.Values.Where(l=>l.Kind=="rBkt"))
        {
            if(!specifications.Specifications.TryGetValue(link.Kuid,out var spec)||spec.Kind!="bridge")throw new InvalidDataException("Current bridge has no actual admitted typed resource specification.");
            result.Add(link.Id,new(spec.Height,true));
        }
        return result;
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, NativeJunctionSourceResult> BuiltinJunctions97f11 = new();

    internal static NativeJunctionSourceResult JunctionSources(SceneAssets assets,AuthoredRouteData source)
    {
        if(assets.NativeRemainingPlan93 is not null)return NativeJunctionSources.Load(assets,source);
        if (assets.NativeCompletion93 is null)
        {
            string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            if (PreparedGeometry97f11.IsImmutableDriver(assets) && ReferenceEquals(source, assets.AuthoredRoute))
                return BuiltinJunctions97f11.GetValue(assets, _ => NativeJunctionSources.Load(map, source));
            return NativeJunctionSources.Load(map, source);
        }
        var c=Require(assets);if(!ReferenceEquals(source,c.Geometry.Source))throw new InvalidDataException("Current junction source belongs to another graph.");
        return new(c.JunctionRecords,0,Array.Empty<string>());
    }
    internal static NativeJunctionScriptSources ScriptSources(SceneAssets assets,NativeJunctionController controller)
    {
        if(assets.NativeRemainingPlan93 is not null)return NativeJunctionScriptSources.Load(assets,controller);
        var original=NativeJunctionScriptSources.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId),controller);
        if(assets.NativeCompletion93 is null)return original;var c=Require(assets);
        return original.WithNativeCompletion93(controller,c.Snapshot,c.Junctions);
    }
}

public static partial class SplineBuilder
{
    private static SplineBuildStats BuildNativeCompletion93(SceneAssets assets)
    {
        var c=NativeCompletionBindings93.Require(assets);var packet=c.Geometry;
        var produced=packet.Meshes.Where(m=>m.Handle.HasValue).Select(m=>m.Handle!.Value).ToHashSet();
        foreach(var carried in packet.CarriedRenderOwners)
            if(!packet.Links.TryGetValue(carried.Key,out var parent)||carried.Value.Length==0||carried.Value.Any(h=>!parent.Children.Any(child=>child.Link==h)||!produced.Contains(h)&&!packet.HasSeparateMesh98(h)))
                throw new InvalidDataException("Current native carried render owner is incomplete.");
        if(packet.Links.Keys.Any(h=>!packet.HasPointLink97f11(h)&&!produced.Contains(h)&&!packet.HasSeparateMesh98(h)&&!packet.CarriedRenderOwners.ContainsKey(h)))
            throw new InvalidDataException("Current native spline has no generated or real external/carried render owner.");
        var actualExternal=TurntableRecord.LoadFromMap(assets.NativeRemainingPlan93 is null ? c.Original : assets)
            .Select(t=>unchecked((uint)t.DeckHandle)).ToHashSet();
        if(!actualExternal.SetEquals(packet.ExternallyRendered))throw new InvalidDataException("Current native external render population differs from actual retained turntable owners.");
        var stats=new SplineBuildStats();
        foreach(var mesh in packet.Meshes)
        {
            if(mesh.Material<0||mesh.Material>=assets.Materials.Count||mesh.Vertices.Length%8!=0||mesh.Indices.Any(i=>i>=mesh.Vertices.Length/8)||mesh.Vertices.Any(v=>!float.IsFinite(v)))
                throw new InvalidDataException("Current native spline mesh has an invalid original material/vertex owner.");
            if (!Scene.EditorLoad94 && mesh.Handle is uint sourceHandle &&
                packet.Links.TryGetValue(sourceHandle, out var sourceLink) &&
                assets.SplineAssets.TryGetValue(sourceLink.Kuid, out var style) && style.InvisibleInDriver98)
                continue;
            if(mesh.Handle is{}handle&&assets.NativeRemainingPlan93 is{}layers93)
            {
                uint owner=handle;bool visible=true;var seen=new HashSet<uint>();
                while(true)
                {
                    if(!seen.Add(owner))throw new InvalidDataException("Current native composite render ownership cycles.");
                    if(!layers93.TrackVisible(owner)){visible=false;break;}
                    if(!packet.Source!.CompositeParents.TryGetValue(owner,out uint parent))break;owner=parent;
                }
                if(!visible)continue;
            }
            if (mesh.Packed97f11 is { } packed)
            {
                stats.NativePackedMeshes97f11.Add((mesh.Material, packed));
                continue;
            }
            if(mesh.Indices.Length==0)continue;
            stats.BentMeshes.Add(new(){MaterialId=mesh.Material,Vertices=mesh.Vertices,Indices=mesh.Indices,Tangents98=mesh.Tangents98});
            if(mesh.Handle is null)stats.PortalTriangles+=mesh.Indices.Length/3;
        }
        stats.BridgeSpans=packet.Links.Values.Count(l=>l.Kind=="rBkt");
        stats.Notes.Add("Current authenticated native spline packet: "+packet.Links.Count+" source owners / "+stats.BentMeshes.Count+" material meshes; no stale TLTR bridge/style vertex joins.");
        return stats;
    }
}
