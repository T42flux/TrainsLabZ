using System.Security.Cryptography;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

/// <summary>Admission stage for a complete native graph/bOnj contribution.
/// Preparation is performed by Root's normal scene loader, never during the
/// package-pin reader or by substituting a stock world after edits.</summary>
public sealed class UserNativeTopologyInput93
{
    private readonly string sceneRoot,map;
    private readonly IReadOnlyDictionary<string,string> pins;
    public NativeEditedSnapshot93 Snapshot {get;}
    public NativeTrackComposition93 Composition {get;}
    public NativeRemainingSourceInput93? Remaining93 {get;}
    private Surveyor.TerrainIntegration.SurveyorTerrainSnapshot? editedSurface98;
    private byte[]? originalGround98;
    private string? originalSurfaceSha98;

    internal void BindBoardSurface98(Surveyor.TerrainIntegration.SurveyorTerrainSnapshot edited,byte[] originalGround,TerrainData originalTerrain)
    {
        if(editedSurface98 is not null || edited.CurrentGndSha256!=Snapshot.CurrentHashes["route/mapfile.gnd"] ||
           edited.OriginalGndSha256!=NativeEditedSnapshot93.Hash(originalGround))
            throw new InvalidDataException("Edited board surface differs from the authenticated native checkpoint.");
        editedSurface98=edited;
        originalGround98=originalGround;
        originalSurfaceSha98=Surveyor.TerrainIntegration.SurveyorTerrainSurface.TerrainHash(originalTerrain);
    }
    public UserNativeTopologyInput93(string authenticatedSceneRoot,string mapId,IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,IReadOnlyDictionary<string,string> authenticatedPins,NativeRemainingSourceInput93? remaining=null)
    {
        sceneRoot=Path.GetFullPath(authenticatedSceneRoot);map=mapId;pins=new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(authenticatedPins.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal));
        Snapshot=new(original,current,mapId==NativeRouteContent111.NewRoute97f1,remaining?.RouteOnly98 == true,admitInstalledBridges98:true);
        Composition=new(Snapshot.RouteTrack,Snapshot.SessionTrack);
        Remaining93=remaining;
        if(remaining is not null)
        {
            remaining.RequireCurrentNative93(current);
            var nativeHashes=remaining.Source.Hashes.Where(p=>p.Key!="port/surveyor-board-construction-v1.bin").ToArray();
            if(remaining.AssetsRoot!=sceneRoot||remaining.MapId!=map||nativeHashes.Length!=Snapshot.CurrentHashes.Count||nativeHashes.Any(p=>!Snapshot.CurrentHashes.TryGetValue(p.Key,out var hash)||hash!=p.Value))throw new InvalidDataException("Mixed native topology does not share its complete authenticated domain generation.");
            return;
        }
        var supported=new HashSet<string>(new[]{"route/mapfile.trk","session/profile.trk","route/mapfile.obs","session/profile.obs"},StringComparer.Ordinal);
        if(original.TryGetValue(SurveyorNativeBookmarks98.File,out var bookmarks))
        {
            SurveyorNativeBookmarks98.ValidateEdit(bookmarks,current[SurveyorNativeBookmarks98.File]);
            supported.Add(SurveyorNativeBookmarks98.File);
        }
        var physical=Snapshot.LayerMetadata?.PhysicalComparison(original,current.Where(p=>p.Key!="port/surveyor-board-construction-v1.bin").ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal))??original;
        foreach(var pair in physical)
            if(!pair.Value.AsSpan().SequenceEqual(current[pair.Key])&&!supported.Contains(pair.Key))throw new NotSupportedException("Native topology must compose with the actual runtime consumer for edited member: "+pair.Key);
    }
    public SceneAssets PrepareColdSource93(SceneAssets original, IReadOnlySet<uint> actualExternalRenderOwners)
        => PrepareColdSource93(original, actualExternalRenderOwners, null);

    internal SceneAssets PrepareColdSource93(SceneAssets original, IReadOnlySet<uint> actualExternalRenderOwners,
        RosworthEditorGeometry97f11? closedGeometry, bool retainLegacyFreshDwarfs98 = false)
    {
        if(Path.GetFullPath(original.AssetsDir)!=sceneRoot||original.MapId!=map||!original.NativeSplineIdentities)throw new InvalidDataException("Native topology source loader is not the authenticated original scene.");
#if TRAINZLAB_SURVEYOR_90S1
        Snapshot.RouteTrack.RequireInstalledBridges98(original);
        Snapshot.SessionTrack.RequireInstalledBridges98(original);
#endif
        string directory=Path.Combine(sceneRoot,"maps",map);
        byte[] Read(string name)
        {
            string path=Path.GetFullPath(Path.Combine(directory,name));byte[] bytes=File.ReadAllBytes(path);
            if(!pins.TryGetValue(path,out string? expected)||!NativeEditedSnapshot93.Hash(bytes).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original topology source is not the pinned metadata: "+name);
            return bytes;
        }
        byte[] scenery=Read("source_scenery.json"),attachments=Read("source_attachments.json"),trackside=Read("trackside_scripts.json");
        string assembly=Path.Combine(directory,"scenery_assembly.json");_=Read("scenery_assembly.json");
        bool constructsJunction = Snapshot.RouteJunctions.Actors.Concat(Snapshot.SessionJunctions.Actors).Any(actor => !actor.Original);
        var resource = constructsJunction
            ? SurveyorJunctionResource27.InspectNativeRuntime93(Snapshot.Member("route/config.chump"),
                Path.Combine(directory, "surveyor", "resources"), assembly, original.Meshes)
            : null;
        var ground=new SurveyorNativeGround(Snapshot.Member("route/mapfile.gnd"));
        bool changedBuiltInGround=map!=NativeRouteContent111.NewRoute97f1 && Snapshot.ChangedMembers.Contains("route/mapfile.gnd");
        GroundData? painted=null;
        if(changedBuiltInGround)
        {
            if(editedSurface98 is null || originalGround98 is null ||
               originalSurfaceSha98!=Surveyor.TerrainIntegration.SurveyorTerrainSurface.TerrainHash(original.Terrain))
                throw new InvalidDataException("The runtime needs the same authenticated original and edited board surfaces.");
            var textures=new Surveyor.CoreOperations18.SurveyorGroundTextures18(new SurveyorNativeGround(originalGround98),original);
            painted=textures.Build(ground,editedSurface98.Terrain);
            if(editedSurface98.Water.Count>0 && original.Water?.Opacity is null)
                throw new InvalidDataException("Edited water needs the route's installed water material.");
        }
        bool isRosworth = map == NativeRouteContent111.Rosworth;
        string? reuseMismatch = closedGeometry is null ? "editor packet unavailable" : null;
#if TRAINZLAB_SURVEYOR_90S1
        var freshDecks98 = NativeObsSceneProjection93.FreshDriverTurntableDecks98(Snapshot.RemainingDomains93, original, directory);
        if (freshDecks98.Count != 0)
        {
            var external = actualExternalRenderOwners.ToHashSet();
            foreach (uint deck in freshDecks98)
                if (!external.Add(deck)) throw new InvalidDataException("Fresh turntable deck aliases an original external owner.");
            actualExternalRenderOwners = external;
            closedGeometry = null;
            reuseMismatch = "fresh turntable deck owners";
        }
#endif
        var geometry=new SurveyorSourceGeometry20(original,ground,editedSurface98?.Terrain??original.Terrain,actualExternalRenderOwners);
#if TRAINZLAB_SURVEYOR_90S1
        var freshOwners98 = NativeObsSceneProjection93.FreshCompoundShapeOwners98(Snapshot.RemainingDomains93, original, directory);
        geometry.BindFreshCompoundShapes98(freshOwners98);
        if (freshOwners98.Count > 0)
        {
            closedGeometry = null;
            reuseMismatch = "fresh compound shape owners";
        }
#endif
        var graph = Composition.CaptureGraphBytes();
        SurveyorSourcePacket20? meshBasis = null;
        if (isRosworth && closedGeometry is not null)
        {
            using var timing = new LoadTiming("Rosworth Driver editor spline reuse proof");
            reuseMismatch = geometry.ReuseMismatch98(graph,closedGeometry.Packet);
            if (reuseMismatch is null or "composed native track digest")
            {
                if (!closedGeometry.SourceDigest.AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(original)))
                    reuseMismatch = "prepared spline source digest";
                else if (closedGeometry.SplineInputs is not { } pinnedInputs ||
                    RosworthEditorGeometry97f11.CaptureSplineInputs98(original) is not { } actualInputs ||
                    !pinnedInputs.AsSpan().SequenceEqual(actualInputs))
                    reuseMismatch = "loaded spline catalog";
                else if (reuseMismatch is null || closedGeometry.ProvesReorderedTrack98(graph))
                    meshBasis = closedGeometry.Packet;
            }
        }
        SurveyorSourcePacket20 packet;
        if (meshBasis is not null)
        {
            using var timing = new LoadTiming("Rosworth Driver canonical spline refit");
            packet = geometry.BuildDriverWithEditorMeshes98(graph,meshBasis);
        }
        else
        {
            if (isRosworth) Console.WriteLine($"loading: Rosworth Driver editor spline reuse skipped ({reuseMismatch})");
            using var timing = isRosworth ? new LoadTiming("Rosworth Driver authored spline fallback") : null;
            packet = geometry.BuildRuntime98(graph);
        }
        // Until the corresponding owner projections are composed, do not let
        // a broad topology admission silently leave attached stock/objects on
        // old curves. This is the EXISTING authenticated owner-footprint law,
        // applied to actual changed/retired original curves, not to new handles.
        var route=original.AuthoredRoute??throw new InvalidDataException("Actual original native source is absent.");
        var terrain=original.AuthoredTerrain??throw new InvalidDataException("Actual original native terrain is absent.");
        byte[] originalTrack=Read("authored_route.trk");
        if(NativeEditedSnapshot93.Hash(originalTrack)!=route.Sha256)throw new InvalidDataException("Original native curve proof belongs to another source graph.");
        if (map == NativeRouteContent111.Rosworth) GpuUploadQueue.CollectCompletedBuildPhase();
        var footprint = new UserTrackMetadataFootprint93(sceneRoot, map, pins, collectCurveOwners: Remaining93 is null,
            routeOnly98: Remaining93?.RouteOnly98 == true);
        if(Remaining93 is null)
        {
            var baseline=UserTrackCurveBuilder93.Build(original,route,terrain,originalTrack);
            var changed=baseline.Where(p=>!packet.CurveWords.TryGetValue(p.Key,out var words)||!p.Value.Words.SequenceEqual(words)).Select(p=>p.Key).ToHashSet();
            footprint.RequireUnchangedCurves(changed,route);
        }
        // Original document/resource identities remain pinned even when the
        // concrete remaining-domain projection owns current attached positions.
        footprint.RequireUnchanged();
        var conversion=new NativeRuntimeConversion93(Snapshot,original,packet,resource,scenery,attachments,trackside);
        if (meshBasis?.Projection is { } oldProjection && packet.Projection is { } currentProjection &&
            meshBasis.CurveWords.Count == packet.CurveWords.Count &&
            meshBasis.CurveWords.All(row => packet.CurveWords.TryGetValue(row.Key,out var words) &&
                row.Value.AsSpan().SequenceEqual(words)) &&
            oldProjection.Owners.Count == currentProjection.Owners.Count &&
            oldProjection.Owners.All(row => currentProjection.Owners.TryGetValue(row.Key,out var owner) && row.Value == owner))
            conversion.ReusableEditorTerrain97f11 = closedGeometry!.Terrain;
        if(editedSurface98 is not null)
            conversion.BindEditedSurface98(editedSurface98);
        var view=original.WithNativeCompletion93(conversion,painted);
        if(Remaining93 is null)return view;
        var binding=NativeSourceSplineGeometry.RequireCurrentSourceBinding93(view);
        return Remaining93.PrepareScene93(original,view,binding,Path.Combine(sceneRoot,"sounds/scenery",NativeRouteContent111.SceneryFile(map)),
            retainLegacyFreshDwarfs98);
    }
    public void RequireNative93(IReadOnlyDictionary<string,byte[]> files)
    {
        var raw=files.Where(p=>p.Key!="port/surveyor-board-construction-v1.bin").ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        if(raw.Count!=Snapshot.CurrentHashes.Count||raw.Any(p=>!Snapshot.CurrentHashes.TryGetValue(p.Key,out var hash)||NativeEditedSnapshot93.Hash(p.Value)!=hash))throw new InvalidDataException("Topology contribution changed after complete native admission.");
    }
}
