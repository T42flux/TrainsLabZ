using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.TerrainIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>One current graph/junction generation for all runtime readers.
/// Authoring banks remain complete and separately identified for native saves.</summary>
public sealed class NativeRuntimeConversion93
{
    public NativeEditedSnapshot93 Snapshot {get;}
    public NativeTrackComposition93 Composition {get;}
    public SurveyorSourcePacket20 Geometry {get;}
    public AuthoredTerrainData Terrain {get;}
    public IReadOnlyDictionary<string,NativeTopologyGraph93> Graphs {get;}
    public NativeTopologyGraph93 Rail=>Graphs["rail"];
    public NativeJunctionProjection93 Junctions {get;}
    public NativeTopologyVertexMap93 Vertices {get;}
    public SceneAssets Original {get;}
    public List<LinkHandle> LinkHandles {get;}
    public List<SceneryPlacementData> Placements {get;}
    public IReadOnlyDictionary<string,List<SplineStyleRun>> Styles {get;}
    public Dictionary<uint,int[]> SourceLinkPaths {get;}
    public IReadOnlyList<TrackNetwork.LinkBinding> LinkBindings {get;}
    public IReadOnlyList<NativeJunctionRecord> JunctionRecords {get;}
    internal RosworthEditorTerrain97f11? ReusableEditorTerrain97f11 { get; set; }
    private SurveyorTerrainInputs21? terrainInputs93;
    internal SurveyorTerrainSnapshot? EditedSurface98 {get; private set;}
    internal void BindEditedSurface98(SurveyorTerrainSnapshot surface)
    {
        if(EditedSurface98 is not null || terrainInputs93 is not null || surface.CurrentGndSha256!=Geometry.GndSha256 ||
           SurveyorTerrainSurface.TerrainHash(surface.Terrain)!=Geometry.TerrainSha256)
            throw new InvalidDataException("Edited board geometry differs from the source used by the native curves.");
        EditedSurface98=surface;
    }

    internal SurveyorTerrainInputs21 TerrainInputs93
    {
        get
        {
            if(terrainInputs93 is not null)return terrainInputs93;
            var rotaryCuts = ClassicSceneryGroundOpening98.TerrainCuts(Original, Snapshot.RemainingDomains93.Obs.Actors.Values);
            var retainedTables = TurntableRecord.LoadFromMap(Original);
            if(EditedSurface98 is { } edited)
                return terrainInputs93=new(Original,Geometry,edited,retainedTables,null,rotaryCuts);
            var current=new SurveyorNativeGround(Snapshot.Member("route/mapfile.gnd"));
            var surface=new SurveyorTerrainSurface(current,Original.Terrain,Snapshot.CurrentHashes["route/mapfile.gnd"],SurveyorTerrainSurface.TerrainHash(Original.Terrain));
            var snapshot=surface.Build(current);
            return terrainInputs93=new(Original,Geometry,snapshot,retainedTables,null,rotaryCuts);
        }
    }
    public NativeRuntimeConversion93(NativeEditedSnapshot93 snapshot,SceneAssets original,SurveyorSourcePacket20 current,NativeRuntimeJunctionResource93? resource,byte[] originalScenery,byte[] originalAttachments,byte[] originalTrackside)
    {
        Snapshot=snapshot;Original=original;Composition=new(snapshot.RouteTrack,snapshot.SessionTrack);Geometry=current;
        if(current.TrkSha256!=Composition.GraphSha256||current.GndSha256!=snapshot.CurrentHashes["route/mapfile.gnd"])throw new InvalidDataException("Current geometry packet belongs to a different complete native graph/ground generation.");
        var ground=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeGround(snapshot.Member("route/mapfile.gnd"));
        using(var stream=new MemoryStream())
        {
            using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
            {
                writer.Write("NTH1"u8);writer.Write(1u);writer.Write(Convert.FromHexString(current.GndSha256));writer.Write(Convert.FromHexString(current.TrkSha256));writer.Write((uint)ground.Sections.Count);
                foreach(var board in ground.Sections){writer.Write((uint)(ushort)board.X|((uint)(ushort)board.Y<<16));for(int y=0;y<76;y++)for(int x=0;x<76;x++)writer.Write(ground.VertexAt(board.X,board.Y,x,y).HeightBits);}
            }
            byte[] rawTerrain=stream.ToArray();Terrain=AuthoredTerrainData.Read(rawTerrain,NativeEditedSnapshot93.Hash(rawTerrain),current.GndSha256,current.TrkSha256);
        }
        var raw=Composition.CaptureGraphBytes();
        Graphs=new System.Collections.ObjectModel.ReadOnlyDictionary<string,NativeTopologyGraph93>(new[]{"rail","road","fence","wire","trees"}.ToDictionary(c=>c,c=>new NativeTopologyGraph93(original,raw,current,c),StringComparer.Ordinal));
        Vertices=new(Rail.Track,Rail.NativeVertexOwners);Junctions=new(snapshot,Rail,original,resource,originalScenery,originalAttachments,originalTrackside);
        LinkHandles=Rail.Handles.ToList();Placements=Junctions.Placements.ToList();Styles=new System.Collections.ObjectModel.ReadOnlyDictionary<string,List<SplineStyleRun>>(Graphs.ToDictionary(p=>p.Key,p=>p.Value.Styles.ToList(),StringComparer.Ordinal));
        SourceLinkPaths=Graphs.Values.SelectMany(g=>g.Paths).ToDictionary(p=>p.Key,p=>p.Value);
        var bindings=new List<TrackNetwork.LinkBinding>();
        foreach(var policy in original.LinkVerdicts)
        {
            if(!current.Links.TryGetValue(policy.Handle,out var link))continue;
            if(link.Kuid!=policy.Kuid||!original.SplineAssets.TryGetValue(link.Kuid,out var asset)||NativeTopologyGraph93.SourceClass93(original,link,asset)!=policy.Class||!Graphs.TryGetValue(policy.Class,out var graph)||!graph.PathEdges.TryGetValue(policy.Handle,out var edges))throw new InvalidDataException("Current native route policy has no exact original resource/class/source path owner.");
            bindings.Add(new(){Handle=policy.Handle,Class=policy.Class,Kuid=policy.Kuid,Verdict=policy.Verdict,SourceEdges=edges});
        }
        foreach(var legacy in original.RailLinkOverrides)
        {
            var range=Enumerable.Range(legacy.VertexStart,legacy.VertexCount).ToArray();
            var handles=original.SourceLinkPaths.Where(p=>p.Value.SequenceEqual(range)||p.Value.Reverse().SequenceEqual(range)).Select(p=>p.Key).Where(id=>original.LinkHandles.Any(h=>h.Handle==id&&h.Class==legacy.Class&&h.Kuid==legacy.Kuid)).ToArray();
            if(handles.Length!=1)throw new InvalidDataException("Original legacy rail policy needs its exact original native-handle/source-path join.");
            uint handle=handles[0];if(!current.Links.TryGetValue(handle,out var link))continue;
            if(link.Kuid!=legacy.Kuid||!Graphs.TryGetValue(legacy.Class,out var graph)||!graph.PathEdges.TryGetValue(handle,out var edges))throw new InvalidDataException("Current legacy rail policy lost its original source resource/handle.");
            if(bindings.Any(b=>b.Handle==handle))throw new InvalidDataException("Original route has conflicting duplicate native/legacy policy owners.");
            bindings.Add(new(){Handle=handle,Class=legacy.Class,Kuid=legacy.Kuid,Verdict="rail",SourceEdges=edges});
        }
        LinkBindings=bindings.AsReadOnly();
        // Geometry owns visual-only splines and childless bridge parents.
        // Only typed network paths belong to this conversion.
        if (SourceLinkPaths.Count != LinkHandles.Count(link => link.Class != "other"))
            throw new InvalidDataException("Current source graph contains an unconsumed spline class/path.");
        JunctionRecords=Rail.KnotVertices.Where(p=>current.Source!.Knots[p.Key].Handles.Count(h=>h!=uint.MaxValue)>=3).Select(p=>new NativeJunctionRecord("junction:knot:"+p.Key,p.Value,p.Key,Enumerable.Range(0,Rail.Track.EdgeCount).Where(e=>Rail.NativeVertexOwners[(int)Rail.Track.Edges[e*2]]==p.Key||Rail.NativeVertexOwners[(int)Rail.Track.Edges[e*2+1]]==p.Key).ToArray(),Rail.Track.Vertex(p.Value))).ToArray();
        foreach (var actor in snapshot.RouteJunctions.Actors.Concat(snapshot.SessionJunctions.Actors))
        {
            if (current.Links.ContainsKey(actor.Handle)) continue;
            var obs = snapshot.RemainingDomains93.Obs;
            var key = new NativeDomainKey93(actor.Session ? "session/profile.obs" : "route/mapfile.obs", actor.Id);
            if (!obs.Actors.TryGetValue(key, out var trackside) ||
                !obs.IsDormantCarriedTrackside98(trackside, current.Source!))
                throw new InvalidDataException("Current topology retired a handle still owned by a native primary junction.");
        }
    }
}
