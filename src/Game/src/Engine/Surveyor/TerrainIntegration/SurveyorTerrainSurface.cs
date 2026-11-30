using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

public sealed record SurveyorTerrainWaterPacket(int SectorX,int SectorY,uint HeightBits,float[] Vertices,uint[] Indices,Vector3 Centre);
public sealed record SurveyorTerrainHit(int SectorX,int SectorY,int Triangle,Vector3 Position,float Distance);
public sealed class SurveyorTerrainRenderGeometry
{
    private readonly (int X,int Y)[] _sectors;
    private readonly record struct TriangleRun08(int Section,int Start,int End,Vector3 Min,Vector3 Max,
        float[] Vertices,uint[] Indices);
    private readonly TriangleRun08[] _runs08;
    public SurveyorTerrainRenderGeometry(SurveyorTerrainSnapshot snapshot, float[] actualVertices, uint[] actualIndices, int stride)
        : this(snapshot, actualVertices, actualIndices, stride, takeOwnership: false) { }

    internal SurveyorTerrainRenderGeometry(SurveyorTerrainSnapshot snapshot, float[] actualVertices, uint[] actualIndices,
        int stride, bool takeOwnership)
    {
        if(stride!=12||actualVertices.Length%stride!=0||actualIndices.Length%3!=0||actualIndices.Any(i=>i>=actualVertices.Length/stride))throw new InvalidDataException("Invalid actual terrain renderer packet.");
        // Editor Update transfers its completed fit/cut buffers. The public
        // constructor receives caller-owned arrays and keeps its defensive copy.
        var vertices = takeOwnership ? actualVertices : (float[])actualVertices.Clone();
        var indices = takeOwnership ? actualIndices : (uint[])actualIndices.Clone();
        _sectors = snapshot.Terrain.Sections.Select(s => (s.H, s.V)).ToArray();
        for(int i=0;i<vertices.Length;i+=12)if(!float.IsFinite(vertices[i])||!float.IsFinite(vertices[i+1])||!float.IsFinite(vertices[i+2])||vertices[i+11]<0||vertices[i+11]>=_sectors.Length||vertices[i+11]!=MathF.Floor(vertices[i+11]))throw new InvalidDataException("Actual rendered terrain vertex/section is invalid.");
        _runs08 = BoundsBySection08(vertices,indices);
    }

    private SurveyorTerrainRenderGeometry((int X,int Y)[] sectors,TriangleRun08[] runs)
    {
        _sectors = sectors;
        _runs08 = runs;
    }

    internal SurveyorTerrainRenderGeometry? WithSplineCuts98(
        IReadOnlyDictionary<int,(float[] Vertices,uint[] Indices)> replacements)
    {
        var runs = (TriangleRun08[])_runs08.Clone();
        var remaining = replacements.Keys.ToHashSet();
        for (int i = 0; i < runs.Length; i++)
        {
            int section = runs[i].Section;
            if (!replacements.TryGetValue(section,out var cut)) continue;
            // The general path still handles non-contiguous section order,
            // missing runs and geometry that no longer belongs to one board.
            if (!remaining.Remove(section) || cut.Indices.Length == 0 ||
                cut.Indices.Any(index => index >= cut.Vertices.Length / 12 ||
                    cut.Vertices[checked((int)index * 12 + 11)] != section)) return null;
            runs[i] = BoundsBySection08(cut.Vertices,cut.Indices)[0];
        }
        return remaining.Count == 0 ? new(_sectors,runs) : null;
    }

    private static Vector3 Point08(float[] vertices,uint vertex)
    {
        int at = checked((int)vertex * 12);
        return new(vertices[at],vertices[at+1],vertices[at+2]);
    }

    private static TriangleRun08[] BoundsBySection08(float[] vertices,uint[] indices)
    {
        var runs = new List<TriangleRun08>();
        for (int start = 0; start < indices.Length;)
        {
            float sector = vertices[checked((int)indices[start] * 12 + 11)];
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            int end = start;
            do
            {
                for (int n = 0; n < 3; n++)
                {
                    Vector3 p = Point08(vertices,indices[end+n]);
                    min = Vector3.ComponentMin(min, p);
                    max = Vector3.ComponentMax(max, p);
                }
                end += 3;
            } while (end < indices.Length && vertices[checked((int)indices[end] * 12 + 11)] == sector);
            runs.Add(new((int)sector,start,end,min,max,vertices,indices));
            start = end;
        }
        return runs.ToArray();
    }

    public SurveyorTerrainHit? Pick(SurveyorWorldRay input,float limit=100000)
    {
        var ray=input.Normalized();SurveyorTerrainHit? best=null;
        int nextTriangle = 0;
        foreach (var run in _runs08)
        {
            int firstTriangle = nextTriangle;
            nextTriangle += (run.End - run.Start) / 3;
            if (!SurveyorWideCatalog97.RayBoxEntry98(ray.Origin, ray.Direction, run.Min, run.Max, .05f, out _))
                continue;
            for (int i = run.Start; i < run.End; i += 3)
            {
                var a=Point08(run.Vertices,run.Indices[i]);var ab=Point08(run.Vertices,run.Indices[i+1])-a;var ac=Point08(run.Vertices,run.Indices[i+2])-a;var p=Vector3.Cross(ray.Direction,ac);float det=Vector3.Dot(ab,p);if(MathF.Abs(det)<1e-9f)continue;
                float inv=1/det;var offset=ray.Origin-a;float u=Vector3.Dot(offset,p)*inv;if(u<0||u>1)continue;var q=Vector3.Cross(offset,ab);float v=Vector3.Dot(ray.Direction,q)*inv;if(v<0||u+v>1)continue;
                float distance=Vector3.Dot(ac,q)*inv;if(distance<0||distance>limit||(best is not null&&distance>=best.Distance))continue;
                var s=_sectors[run.Section];best=new(s.X,s.Y,firstTriangle+(i-run.Start)/3,ray.Origin+ray.Direction*distance,distance);
            }
        }
        return best;
    }
}
public sealed record SurveyorTerrainSnapshot(string OriginalGndSha256,string CurrentGndSha256,TerrainData Terrain,float[] TerrainGpuVertices,
    IReadOnlyDictionary<uint,NativeTerrainBoard> NativeBoards,IReadOnlyList<SurveyorTerrainWaterPacket> Water,IReadOnlyList<(int X,int Y)> ChangedSectors);

/// <summary>Bind actual imported73x73 render topology to original76x76 padded
/// GND heights. Preserve original terrain X/Z, indices, RGB and all unknown GND
/// bytes. Only height/water edits are admitted; paint needs its material owner.</summary>
public sealed class SurveyorTerrainSurface
{
    private readonly TerrainData _baseline;
    private readonly SurveyorNativeGround _original;
    private readonly (int X,int Y,int PadX,int PadY)[] _points;
    public string OriginalGndSha256 {get;}
    public string OriginalTerrainSha256 {get;}
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public static string TerrainHash(TerrainData data)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(data.Vertices.AsSpan()));
        RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(data.Indices.AsSpan()));
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    public SurveyorTerrainSurface(SurveyorNativeGround original,TerrainData actualSourceSurface,string expectedOriginalGndHash,string expectedOriginalTerrainHash)
    {
        OriginalGndSha256=Hash(original.Encode());OriginalTerrainSha256=TerrainHash(actualSourceSurface);
        if(OriginalGndSha256!=expectedOriginalGndHash||OriginalTerrainSha256!=expectedOriginalTerrainHash)throw new InvalidDataException("Original GND/render surface source fingerprints disagree.");
        _original=new(original.Encode());_baseline=Clone(actualSourceSurface);_points=new (int,int,int,int)[_baseline.VertexCount];
        if(_baseline.Vertices.Length%9!=0||_baseline.Indices.Length%3!=0||_baseline.Indices.Any(i=>i>=_baseline.VertexCount))throw new InvalidDataException("Invalid actual terrain topology.");
        var occupied = new System.Collections.BitArray(_points.Length);
        int occupiedCount = 0;
        var sectors=_original.Sections.Select(s=>(s.X,s.Y)).ToHashSet();
        foreach(var section in _baseline.Sections)
        {
            if(section.VertexCount!=73*73||!sectors.Contains((section.H,section.V)))throw new InvalidDataException("Render section has no matching original classic board.");
            for(int i=section.VertexStart;i<section.VertexStart+section.VertexCount;i++)
            {
                if (i < 0 || i >= _points.Length || occupied[i])
                    throw new InvalidDataException("Overlapping/missing actual terrain vertex ownership.");
                occupied[i] = true;
                occupiedCount++;
                int p=i*9;float east=(_baseline.Vertices[p]-section.H*720f)/10,north=(-_baseline.Vertices[p+2]-section.V*720f)/10;
                int x=(int)MathF.Round(east),y=(int)MathF.Round(north);
                if(x<0||x>72||y<0||y>72||MathF.Abs(x-east)>.0001f||MathF.Abs(y-north)>.0001f)throw new InvalidDataException("Terrain vertex is not on its original10-unit grid.");
                float h=BitConverter.UInt32BitsToSingle(_original.HeightBitsAt97f11(section.H,section.V,x+2,y+2));
                if(!float.IsFinite(h)||_baseline.Vertices[p+1]!=h)throw new InvalidDataException("Actual render height does not match original padded GND source.");
                _points[i]=(section.H,section.V,x+2,y+2);
            }
        }
        if(occupiedCount!=_points.Length)throw new InvalidDataException("Unowned terrain vertices.");
    }
    private static TerrainData Clone(TerrainData source)=>new()
    {Vertices=(float[])source.Vertices.Clone(),Indices=(uint[])source.Indices.Clone(),Sections=source.Sections.Select(s=>new SectionInfo{H=s.H,V=s.V,WorldX=s.WorldX,WorldY=s.WorldY,VertexStart=s.VertexStart,VertexCount=s.VertexCount,IndexStart=s.IndexStart,HeightMin=s.HeightMin,HeightMax=s.HeightMax}).ToList(),HeightMin=source.HeightMin,HeightMax=source.HeightMax};
    private static uint Sector(int x,int y)
    {if(x<short.MinValue||x>short.MaxValue||y<short.MinValue||y>short.MaxValue)throw new NotSupportedException("Original signed16board admission cannot be truncated.");return (ushort)(short)x|((uint)(ushort)(short)y<<16);}
    public SurveyorTerrainSnapshot Build(SurveyorNativeGround current,TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundTextures18? materials18=null)
    {
        if(!_original.Sections.Select(s=>(s.X,s.Y)).SequenceEqual(current.Sections.Select(s=>(s.X,s.Y))))throw new NotSupportedException("Board topology changed: original allocation/retirement consumer is required.");
        if(materials18 is not null)_=materials18.Build(current,_baseline);
        var changed=new HashSet<(int,int)>();var boards=new Dictionary<uint,NativeTerrainBoard>();
        foreach(var s in current.Sections)
        {
            var originalPalette=_original.PaletteAt(s.X,s.Y);if(materials18 is null&&!originalPalette.SequenceEqual(current.PaletteAt(s.X,s.Y)))throw new NotSupportedException("Ground palette resource changes need the original material consumer.");
            var heights=new float[76*76];bool dirty=false;
            for(int y=0;y<76;y++)for(int x=0;x<76;x++)
            {
                var v=current.VertexAt(s.X,s.Y,x,y);var old=_original.VertexAt(s.X,s.Y,x,y);
                if(materials18 is null&&!v.Materials.SequenceEqual(old.Materials))throw new NotSupportedException("Ground material/rotation change needs a splat-texture consumer, not stale copied colours.");
                float h=BitConverter.UInt32BitsToSingle(v.HeightBits);if(!float.IsFinite(h))throw new NotSupportedException("Nonfinite original height cannot be silently rendered as finite terrain.");
                heights[y*76+x]=h;if(v.HeightBits!=old.HeightBits)dirty=true;
            }
            if(dirty||!_original.WaterAt(s.X,s.Y).SequenceEqual(current.WaterAt(s.X,s.Y)))changed.Add((s.X,s.Y));
            boards.Add(Sector(s.X,s.Y),new NativeTerrainBoard(heights));
        }
        var vertices=(float[])_baseline.Vertices.Clone();
        for(int i=0;i<_points.Length;i++)
        {
            var p=_points[i];int at=i*9;vertices[at+1]=BitConverter.UInt32BitsToSingle(current.VertexAt(p.X,p.Y,p.PadX,p.PadY).HeightBits);
            // Preview normals use the SAME original padded neighbour heights.
            // Native packed-normal/raster parity is not asserted; untouched
            // source normals/RGB/indices stay bit-exact.
            bool normalDirty=false;
            foreach(var (dx,dy) in new[]{(-1,0),(1,0),(0,-1),(0,1)})if(current.VertexAt(p.X,p.Y,p.PadX+dx,p.PadY+dy).HeightBits!=_original.VertexAt(p.X,p.Y,p.PadX+dx,p.PadY+dy).HeightBits)normalDirty=true;
            if(normalDirty)
            {
                float H(int x,int y)=>BitConverter.UInt32BitsToSingle(current.VertexAt(p.X,p.Y,x,y).HeightBits);
                var normal=Vector3.Normalize(new Vector3(H(p.PadX-1,p.PadY)-H(p.PadX+1,p.PadY),20,H(p.PadX,p.PadY+1)-H(p.PadX,p.PadY-1)));
                vertices[at+3]=normal.X;vertices[at+4]=normal.Y;vertices[at+5]=normal.Z;
            }
        }
        var sections=_baseline.Sections.Select(s=>
        {
            var heights=Enumerable.Range(s.VertexStart,s.VertexCount).Select(i=>vertices[i*9+1]);return new SectionInfo{H=s.H,V=s.V,WorldX=s.WorldX,WorldY=s.WorldY,VertexStart=s.VertexStart,VertexCount=s.VertexCount,IndexStart=s.IndexStart,HeightMin=heights.Min(),HeightMax=heights.Max()};
        }).ToList();
        var terrain=new TerrainData{Vertices=vertices,Indices=(uint[])_baseline.Indices.Clone(),Sections=sections,HeightMin=sections.Min(s=>s.HeightMin),HeightMax=sections.Max(s=>s.HeightMax)};
        var gpu=new float[terrain.VertexCount*12];
        for(int section=0;section<sections.Count;section++)for(int local=0;local<73*73;local++)
        {int vertex=sections[section].VertexStart+local;Array.Copy(vertices,vertex*9,gpu,vertex*12,9);gpu[vertex*12+9]=(local%73+.5f)/73;gpu[vertex*12+10]=(local/73+.5f)/73;gpu[vertex*12+11]=section;}
        var water=new List<SurveyorTerrainWaterPacket>();
        foreach(var s in current.Sections)
        foreach(var group in current.WaterAt(s.X,s.Y).GroupBy(c=>c.HeightBits))
        {
            float height=BitConverter.UInt32BitsToSingle(group.Key);
            if(!float.IsFinite(height)||group.Any(c=>c.X<0||c.X>=36||c.Y<0||c.Y>=36))throw new NotSupportedException("Invalid original classic water cell cannot be drawn by guessed bounds.");
            var cells=group.Select(c=>new WaterCell(s.X,s.Y,c.X,c.Y,height)).ToArray();var geometry=WaterData.Geometry(cells);
            water.Add(new(s.X,s.Y,group.Key,geometry.Vertices,geometry.Indices,new(cells.Average(c=>c.Origin.X)+10,height,cells.Average(c=>c.Origin.Z)-10)));
        }
        return new(OriginalGndSha256,Hash(current.Encode()),terrain,gpu,boards,water,changed.OrderBy(p=>p.Item1).ThenBy(p=>p.Item2).ToArray());
    }
    internal SurveyorTerrainSnapshot BuildMaterial18(SurveyorNativeGround current,TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundTextures18 owner)=>Build(current,owner);
    public static SurveyorTerrainHit? Pick(SurveyorTerrainSnapshot source,SurveyorWorldRay input,float limit=100000)
    {
        var ray=input.Normalized();SurveyorTerrainHit? best=null;var t=source.Terrain;
        foreach(var section in t.Sections)
        {
            float minX=section.H*720f,maxX=minX+720,minZ=-(section.V+1)*720f,maxZ=-section.V*720f;
            float enter=0,exit=best?.Distance??limit;bool inside=true;
            for(int axis=0;axis<3;axis++)
            {
                float min=axis==0?minX:axis==1?section.HeightMin:minZ,max=axis==0?maxX:axis==1?section.HeightMax:maxZ,o=ray.Origin[axis],d=ray.Direction[axis];
                if(MathF.Abs(d)<1e-9f){if(o<min||o>max)inside=false;continue;}
                float a=(min-o)/d,b=(max-o)/d;if(a>b)(a,b)=(b,a);enter=MathF.Max(enter,a);exit=MathF.Min(exit,b);if(enter>exit)inside=false;
            }
            if(!inside)continue;
            Vector3 P(uint i){int at=checked((int)i*9);return new(t.Vertices[at],t.Vertices[at+1],t.Vertices[at+2]);}
            for(int index=section.IndexStart;index<section.IndexStart+72*72*6;index+=3)
            {
                var a=P(t.Indices[index]);var ab=P(t.Indices[index+1])-a;var ac=P(t.Indices[index+2])-a;var cross=Vector3.Cross(ray.Direction,ac);float det=Vector3.Dot(ab,cross);if(MathF.Abs(det)<1e-9f)continue;
                float inverse=1/det;var q=ray.Origin-a;float u=Vector3.Dot(q,cross)*inverse;if(u<0||u>1)continue;var v=Vector3.Cross(q,ab);float w=Vector3.Dot(ray.Direction,v)*inverse;if(w<0||u+w>1)continue;
                float distance=Vector3.Dot(ac,v)*inverse;if(distance<0||distance>limit||(best is not null&&distance>=best.Distance))continue;best=new(section.H,section.V,(index-section.IndexStart)/3,ray.Origin+ray.Direction*distance,distance);
            }
        }
        return best;
    }
}
