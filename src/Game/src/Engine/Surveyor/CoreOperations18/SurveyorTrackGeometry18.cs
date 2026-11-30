#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrackIntegration;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

public sealed record SurveyorCurrentTrack18(string TrkSha256,string GndSha256,IReadOnlyList<SurveyorTrackMeshPacket> Meshes,
    IReadOnlyDictionary<uint,Vector3> Points,IReadOnlyDictionary<uint,uint[]> CurveWords,IReadOnlyList<uint> UnpublishedShapeHandles);

/// <summary>Rebuild current source controls with existing real route-resource,
/// bridge-specification and original padded-terrain services. Every native curve
/// is retained as words for dependency comparison; no stored coefficients/chords,
/// manufactured loaded-shape bit or borrowed one-link fixture is used.</summary>
public static class SurveyorTrackGeometry18
{
    public static AuthoredTerrainData Terrain(SurveyorNativeGround ground,string routeHash)
    {
        using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))
        {
            writer.Write("NTH1"u8);writer.Write(1u);writer.Write(Convert.FromHexString(NativeBytes.Hash(ground.Encode())));writer.Write(Convert.FromHexString(routeHash));writer.Write((uint)ground.Sections.Count);
            foreach(var board in ground.Sections)
            {
                writer.Write((uint)(ushort)board.X|((uint)(ushort)board.Y<<16));
                for(int y=0;y<76;y++)for(int x=0;x<76;x++)writer.Write(ground.VertexAt(board.X,board.Y,x,y).HeightBits);
            }
        }
        byte[] data=bytes.ToArray();return AuthoredTerrainData.Read(data,NativeBytes.Hash(data),NativeBytes.Hash(ground.Encode()),routeHash);
    }
    public static SurveyorCurrentTrack18 Build(byte[] actualTrk,SurveyorNativeGround actualGround,SceneAssets actualAssets,IReadOnlySet<uint> actualPreferredHandles)
    {
        var links=new SurveyorNativeRecords(actualTrk,0,2);var points=new SurveyorNativeRecords(actualTrk,links.EndOffset);
        var native=new SurveyorNativeTrack(actualTrk);string hash=NativeBytes.Hash(actualTrk);
        var world=points.Records.ToDictionary(r=>r.Id,r=>
        {var p=native.ReadKnot(r.Id).Position;return new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));});
        if(links.Records.Count==0)
        {if(actualPreferredHandles.Count!=0)throw new InvalidDataException("Preferred handle remains in an empty actual graph.");return new(hash,NativeBytes.Hash(actualGround.Encode()),Array.Empty<SurveyorTrackMeshPacket>(),world,new Dictionary<uint,uint[]>(),Array.Empty<uint>());}
        var source=AuthoredRouteData.Read(actualTrk,hash);
        if(source.SerializedLinks98.Count!=links.Records.Count||source.Knots.Count!=points.Records.Count)throw new NotSupportedException("An opaque source graph class is not silently discarded by the curve owner.");
        var terrain=Terrain(actualGround,hash);
        var resources=new NativeRouteResourceOwner(source);var report=NativeRouteResourceAcquisition.Initialize(resources,actualAssets);
        if(!report.Complete)throw new InvalidDataException("Actual track shape/resource initialization is incomplete: "+string.Join(",",report.MissingKuids));
        IReadOnlyDictionary<uint,NativeSourceBridgeProjection> specs;
        if(source.Links.Values.Any(l=>l.Kind=="rBkt"))specs=(actualAssets.SourceBridgeSpecifications??throw new InvalidDataException("Actual original BridgeSpec definitions are missing.")).Bind(actualAssets.MapId,source);
        else specs=new Dictionary<uint,NativeSourceBridgeProjection>();
        var projection=new NativeSourceProjection(source,terrain,specs,terrain.Grids.Keys.ToHashSet());
        var bridges=source.Links.Values.ToDictionary(l=>l.Id,l=>new NativeBridgePortOwner(l.Kind=="rBkt"?specs[l.Id].Height:null,source.CompositeParents.TryGetValue(l.Id,out uint parent)?specs[parent].Height:null));
        var branch=NativeRouteJunctionOwner.ReadInitialBranches(source,actualTrk);
        var portLinks=source.Links.ToDictionary(p=>p.Key,p=>new NativePortLink(p.Key,p.Value.Start,p.Value.End,resources.Snapshot(p.Key)));
        var knots=source.Knots.ToDictionary(p=>p.Key,p=>p.Value with{SelectedBranch=branch[p.Key]});
        var catalog=new NativePortCurveCatalog(portLinks,knots,bridges,actualPreferredHandles,resources);
        var packets=new List<SurveyorTrackMeshPacket>();var words=new Dictionary<uint,uint[]>();var unpublished=new List<uint>();
        try
        {
            foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
            {
                var state=catalog.Build(link.Id);var curve=state.Curve??throw new InvalidDataException("Current native source curve did not initialize.");
                words.Add(link.Id,new[]{state.Sector,BitConverter.SingleToUInt32Bits(state.TraversalLength)}.Concat(curve.Coefficients.Select(BitConverter.SingleToUInt32Bits)).ToArray());
                if(!actualAssets.SplineAssets.TryGetValue(link.Kuid,out var asset)||asset.ChunkyTrack is not {} profile)
                {unpublished.Add(link.Id);continue;}
                if(profile.RailMaterialId<0||profile.BallastMaterialId<0||profile.RailMaterialId>=actualAssets.Materials.Count||profile.BallastMaterialId>=actualAssets.Materials.Count)throw new InvalidDataException("Current track profile material is not resolved in the real catalog.");
                float Project(Vector3 p){uint sector=state.Sector;return projection.Projection.Project(link.Id,ref sector,p).Z;}
                var generated=NativeChunkyTrack.Generate(curve,state.TraversalLength,profile.Period,profile.Profile,projection.Owners[link.Id].PreservesCurve?null:Project);
                void Add(NativeChunkyTrack.Surface surface,int material)
                {
                    float[] vertices=(float[])surface.Vertices.Clone();Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
                    float east=(short)state.Sector*720f,north=(short)(state.Sector>>16)*720f;
                    for(int i=0;i<vertices.Length;i+=8)
                    {
                        var v=surface.Vertices;Vector3 p=new((v[i]+generated.Origin.X)+east,v[i+2]+generated.Origin.Z,-((v[i+1]+generated.Origin.Y)+north));
                        vertices[i]=p.X;vertices[i+1]=p.Y;vertices[i+2]=p.Z;vertices[i+3]=v[i+3];vertices[i+4]=v[i+5];vertices[i+5]=-v[i+4];min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);
                    }
                    packets.Add(new(link.Id,material,vertices,(uint[])surface.Indices.Clone(),min,max));
                }
                Add(generated.Ballast,profile.BallastMaterialId);Add(generated.Rails,profile.RailMaterialId);
            }
        }
        finally
        {
            // References are actual retained scene-owner shapes; no fabricated
            // readiness token escapes a finished current-curve reconstruction.
            foreach(uint id in source.Links.Keys){var entry=resources[id];entry.Remove(entry.Asset,null);}
        }
        return new(hash,NativeBytes.Hash(actualGround.Encode()),packets.AsReadOnly(),world,words,unpublished.AsReadOnly());
    }
    public static IReadOnlyList<uint> ChangedDependencies(SurveyorCurrentTrack18 before,SurveyorCurrentTrack18 after)
        =>before.CurveWords.Keys.Union(after.CurveWords.Keys).Where(id=>!before.CurveWords.TryGetValue(id,out var a)||!after.CurveWords.TryGetValue(id,out var b)||!a.AsSpan().SequenceEqual(b)).Order().ToArray();
}
#endif
