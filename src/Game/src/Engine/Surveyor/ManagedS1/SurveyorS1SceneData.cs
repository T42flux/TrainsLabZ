using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed record SurveyorS1Instance(uint ActorId,SurveyorNativeKuid Resource,int MeshId,MeshData Geometry,Matrix4 Model,Vector3 Min,Vector3 Max,byte Layer,bool Night)
{
#if TRAINZLAB_SURVEYOR_90S1
    internal SurveyorSceneryPart97f11? Animation97f11 { get; init; }
#endif
}

/// <summary>Actual current-membership CPU instances/bounds/picking, prepared from
/// canonical OBS and resolved catalog, never borrowed placement IDs. Root Scene
/// must publish these models using its existing mesh/material/GPU ownership.</summary>
public sealed partial class SurveyorS1SceneData
{
    public long Generation {get;}
    public IReadOnlyList<SurveyorS1Instance> Instances {get;}
    private SurveyorS1SceneData(long generation,List<SurveyorS1Instance> rows){Generation=generation;Instances=rows.AsReadOnly();}
    internal static SurveyorS1SceneData Build(SurveyorNativeRecords doc,SurveyorS1Catalog catalog,long generation,bool routeBank97=false)
    {
        if(catalog.ClaimedRouteActors97 is not null)return BuildWide97(doc,catalog,generation,routeBank97);
        var rows=new List<SurveyorS1Instance>();
        foreach(var record in doc.Records)
        {
            if(record.Tag!=0x6d4f424a||!catalog.Palette.Any(r=>r.Key==record.Asset))continue;
            var actor=doc.ReadActor(record.Id);var resource=catalog.Resolve(actor.Asset);resource.ValidateResolved();
            if(actor.Rotation1Bits!=0||actor.Rotation2Bits!=0)throw new NotSupportedException("S1 pitch/roll transform requires its original consumer contract.");
            float yaw=BitConverter.UInt32BitsToSingle(actor.YawBits);NativeBytes.Finite(yaw);
            var p=actor.Position;NativeBytes.Finite(p.X);NativeBytes.Finite(p.Y);NativeBytes.Finite(p.Z);
            var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
            var model=Matrix4.CreateRotationY(yaw)*Matrix4.CreateTranslation(world);
            foreach(var piece in resource.Pieces)
            {
                SurveyorS1Resource.Validate(piece.Mesh);Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
                // Exact transformed vertices; does not assume stale authored AABBs.
                for(int i=0;i<piece.Mesh.Vertices.Length;i+=MeshData.VertexStrideFloats)
                {var v=Vector3.TransformPosition(new(piece.Mesh.Vertices[i],piece.Mesh.Vertices[i+1],piece.Mesh.Vertices[i+2]),model);min=Vector3.ComponentMin(min,v);max=Vector3.ComponentMax(max,v);}
                rows.Add(new(actor.Id,actor.Asset,piece.MeshId,piece.Mesh,model,min,max,actor.Layer,piece.Night));
            }
        }
        return new(generation,rows);
    }
    /// <summary>build97: JBOm and compact sbom objects of the wide catalog. Route-bank originals the Scene still draws
    /// (read-only ones) are skipped; parts use their resource's local transforms; bounds come from cached mesh boxes.</summary>
    private static SurveyorS1SceneData BuildWide97(SurveyorNativeRecords doc,SurveyorS1Catalog catalog,long generation,bool routeBank)
    {
        var rows=new List<SurveyorS1Instance>();
        byte[] bytes=doc.Encode();var validated=new HashSet<SurveyorNativeKuid>();
        foreach(var record in doc.Records)
            AppendWideActor98(bytes,record,catalog,routeBank,rows,validated);
        return new(generation,rows);
    }

    private static void AppendWideActor98(byte[] bytes, SurveyorNativeRecord record, SurveyorS1Catalog catalog,
        bool routeBank, List<SurveyorS1Instance> rows, HashSet<SurveyorNativeKuid> validated)
    {
            var claimed=catalog.ClaimedRouteActors97!;var sceneIds=catalog.SceneRouteIds97;
            bool admitted = record.Tag is 0x6d4f424a or 0x6d6f6273 or 0x73674f62 or 0x74734f32;
#if TRAINZLAB_SURVEYOR_90S1
            admitted |= SurveyorCompositeObs98.IsSupportedTag(record.Tag) ||
                EditorIntegration.SurveyorManualJunctionWire98.IsRecord(bytes,record) &&
                catalog.TracksideTemplates97.ContainsKey(record.Asset) &&
                (routeBank ? catalog.SceneRouteIds97 : catalog.SceneSessionIds97)?.Contains(record.Id) != true;
#endif
            if (!admitted || !catalog.TryResolve97(record.Asset, out var resource)) return;
            if(routeBank&&sceneIds is not null&&sceneIds.Contains(record.Id)&&!claimed.Contains(record.Id))return;
            if (!SurveyorWideCatalog97.TryPose(bytes, record, out var p, out uint yawBits, out uint r1, out uint r2, out byte layer)) return;
#if TRAINZLAB_SURVEYOR_90S1
            if (routeBank && catalog.OriginalScenery98.TryGetValue(record.Id, out var original))
            {
                bool moved = p != original.Actor.Position || yawBits != original.Actor.YawBits ||
                    r1 != original.Actor.Rotation1Bits || r2 != original.Actor.Rotation2Bits;
                var pose = original.Actor with { Position = p, YawBits = yawBits,
                    Rotation1Bits = r1, Rotation2Bits = r2 };
                Matrix4 delta = moved ? Matrix4.Invert(SurveyorWideCatalog97.ActorModel(original.Actor)) *
                    SurveyorWideCatalog97.ActorModel(pose) : Matrix4.Identity;
                foreach (var part in original.Parts)
                {
                    var transform = moved ? part.Part.Base * delta : part.Part.Base;
                    var (min, max) = SurveyorWideCatalog97.Bounds(part.Mesh, transform);
                    rows.Add(new SurveyorS1Instance(record.Id, record.Asset, part.MeshId, part.Mesh, transform,
                        min, max, layer, part.Part.Night)
                        { Animation97f11 = part.Part.Kin98 is not null || part.Part.Frames is { Length: > 0 }
                            ? part.Part : null });
                }
                return;
            }
#endif
            bool authoredHeight = SurveyorNativeActor.IsCargoShipHeightOffset97f11(record.Tag, record.Asset, r1, r2);
#if TRAINZLAB_SURVEYOR_90S1
            authoredHeight |= resource.AllowsCrossingHeight98(record.Tag, r2);
#endif
            if (r1 != 0 || r2 != 0 && !authoredHeight) return;
            float yaw=BitConverter.UInt32BitsToSingle(yawBits);
            if(!float.IsFinite(yaw)||!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))return;
            if(validated.Add(record.Asset))resource.ValidateResolved();
            var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
            var model=Matrix4.CreateRotationY(yaw)*Matrix4.CreateTranslation(world);var locals=resource.Locals97;
            for(int k=0;k<resource.Pieces.Count;k++)
            {
                var piece=resource.Pieces[k];var m=locals is null?model:locals[k]*model;var (min,max)=SurveyorWideCatalog97.Bounds(piece.Mesh,m);
                var instance = new SurveyorS1Instance(record.Id,record.Asset,piece.MeshId,piece.Mesh,m,min,max,layer,piece.Night);
#if TRAINZLAB_SURVEYOR_90S1
                if (resource.AnimatedParts97f11?[k] is { } part && (part.Kin98 is not null || part.Frames is not null))
                    instance = instance with { Animation97f11 = part };
#endif
                rows.Add(instance);
            }
    }
    public uint? Pick(Vector3 origin,Vector3 direction,Func<byte,byte> layerFlags,float maximum=100000)
    {
        if(!Finite(origin)||!Finite(direction)||direction.LengthSquared<1e-16f||!float.IsFinite(maximum)||maximum<=0)throw new ArgumentException("Invalid editor ray.");
        direction=Vector3.Normalize(direction);uint? best=null;float distance=maximum;
        foreach(var row in Instances)
        {
            if((layerFlags(row.Layer)&6)!=0||row.Night)continue;var inv=Matrix4.Invert(row.Model);
            var o=Vector3.TransformPosition(origin,inv);var d=Vector3.TransformVector(direction,inv);var mesh=row.Geometry;
            Vector3 Vertex(uint i){int p=checked((int)i*MeshData.VertexStrideFloats);return new(mesh.Vertices[p],mesh.Vertices[p+1],mesh.Vertices[p+2]);}
            for(int i=0;i<mesh.Indices.Length;i+=3)
            {
                var a=Vertex(mesh.Indices[i]);var e1=Vertex(mesh.Indices[i+1])-a;var e2=Vertex(mesh.Indices[i+2])-a;var cross=Vector3.Cross(d,e2);float det=Vector3.Dot(e1,cross);if(MathF.Abs(det)<1e-8f)continue;
                float inverse=1/det;var t=o-a;float u=Vector3.Dot(t,cross)*inverse;if(u<0||u>1)continue;var q=Vector3.Cross(t,e1);float v=Vector3.Dot(d,q)*inverse;if(v<0||u+v>1)continue;
                float hit=Vector3.Dot(e2,q)*inverse;if(hit>=0&&hit<distance){distance=hit;best=row.ActorId;}
            }
        }
        return best;
    }
    private static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
}
