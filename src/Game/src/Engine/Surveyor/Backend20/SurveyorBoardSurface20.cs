#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend20;

/// <summary>Current board membership to source render geometry. A newly copied
/// board names its actual original donor, whose topology/colour data is retained.
/// This is not a guessed blank-board native serializer. Root's existing terrain
/// publisher must still perform the real post-fit/post-cut upload and bounds.</summary>
public sealed class SurveyorBoardSurface20
{
    private readonly SurveyorNativeGround _original;
    private readonly TerrainData _surface;
    private readonly Dictionary<(int X,int Y),SectionInfo> _sections;
    private readonly string _originalHash;
    public SurveyorBoardSurface20(SurveyorNativeGround original,TerrainData actualSourceSurface)
    {
        _original=new(original.Encode());_originalHash=SurveyorTerrainSurface.Hash(original.Encode());
        // Reuse the existing exact padded-GND/render-grid admission, not a
        // donor chosen from a nearby mesh or inferred board dimensions.
        _=new SurveyorTerrainSurface(original,actualSourceSurface,_originalHash,SurveyorTerrainSurface.TerrainHash(actualSourceSurface));
        _surface=new(){Vertices=(float[])actualSourceSurface.Vertices.Clone(),Indices=(uint[])actualSourceSurface.Indices.Clone(),Sections=actualSourceSurface.Sections.ToList(),HeightMin=actualSourceSurface.HeightMin,HeightMax=actualSourceSurface.HeightMax};
        _sections=_surface.Sections.ToDictionary(s=>(s.H,s.V));
    }
    public SurveyorTerrainSnapshot Build(SurveyorNativeGround current,IReadOnlyDictionary<(int X,int Y),(int X,int Y)> actualCopiedBoardDonors)
    {
        if(current.Sections.Count==0)throw new InvalidDataException("Current original terrain has no board.");
        var vertices=new List<float>();var indices=new List<uint>();var sections=new List<SectionInfo>();
        var boards=new Dictionary<uint,NativeTerrainBoard>();var water=new List<SurveyorTerrainWaterPacket>();var changed=new HashSet<(int,int)>();
        foreach(var board in current.Sections)
        {
            var key=(board.X,board.Y);var donor=key;
            if(actualCopiedBoardDonors.TryGetValue(key,out var explicitDonor)){donor=explicitDonor;changed.Add(key);}
            else if(!_sections.ContainsKey(key))throw new InvalidDataException("New board has no actual source topology donor.");
            if(!_sections.TryGetValue(donor,out var original))throw new InvalidDataException("Board donor is not an admitted original section.");
            if(board.X<short.MinValue||board.X>short.MaxValue||board.Y<short.MinValue||board.Y>short.MaxValue)throw new InvalidDataException("Board sector cannot be truncated.");
            var heights=new float[76*76];
            for(int y=0;y<76;y++)for(int x=0;x<76;x++)
            {
                var value=current.VertexAt(board.X,board.Y,x,y);float height=BitConverter.UInt32BitsToSingle(value.HeightBits);
                if(!float.IsFinite(height))throw new InvalidDataException("Nonfinite source board height.");heights[y*76+x]=height;
                var old=_original.VertexAt(donor.Item1,donor.Item2,x,y);
                if(old.HeightBits!=value.HeightBits||!old.Materials.SequenceEqual(value.Materials))changed.Add(key);
            }
            uint sector=(ushort)(short)board.X|((uint)(ushort)(short)board.Y<<16);boards.Add(sector,new NativeTerrainBoard(heights));
            int vertexStart=vertices.Count/9,indexStart=indices.Count;float min=float.PositiveInfinity,max=float.NegativeInfinity;
            for(int local=0;local<original.VertexCount;local++)
            {
                int at=(original.VertexStart+local)*9;float[] vertex=_surface.Vertices.AsSpan(at,9).ToArray();
                int x=local%73+2,y=local/73+2;float h=heights[y*76+x];
                vertex[0]+=(board.X-donor.Item1)*720f;vertex[2]-=(board.Y-donor.Item2)*720f;vertex[1]=h;
                bool dirty=false;
                foreach(var delta in new[]{(-1,0),(1,0),(0,-1),(0,1)})
                    if(current.VertexAt(board.X,board.Y,x+delta.Item1,y+delta.Item2).HeightBits!=_original.VertexAt(donor.Item1,donor.Item2,x+delta.Item1,y+delta.Item2).HeightBits)dirty=true;
                if(dirty)
                {
                    var normal=Vector3.Normalize(new Vector3(heights[y*76+x-1]-heights[y*76+x+1],20,heights[(y+1)*76+x]-heights[(y-1)*76+x]));
                    vertex[3]=normal.X;vertex[4]=normal.Y;vertex[5]=normal.Z;
                }
                vertices.AddRange(vertex);min=MathF.Min(min,h);max=MathF.Max(max,h);
            }
            for(int i=original.IndexStart;i<original.IndexStart+72*72*6;i++)
            {
                long local=(long)_surface.Indices[i]-original.VertexStart;
                if(local<0||local>=original.VertexCount)throw new InvalidDataException("Donor triangle crosses original section ownership.");indices.Add(checked((uint)(vertexStart+local)));
            }
            sections.Add(new(){H=board.X,V=board.Y,WorldX=board.X*720f,WorldY=board.Y*720f,VertexStart=vertexStart,VertexCount=original.VertexCount,IndexStart=indexStart,HeightMin=min,HeightMax=max});
            foreach(var group in current.WaterAt(board.X,board.Y).GroupBy(c=>c.HeightBits))
            {
                float h=BitConverter.UInt32BitsToSingle(group.Key);
                if(!float.IsFinite(h)||group.Any(c=>c.X<0||c.X>=36||c.Y<0||c.Y>=36))throw new InvalidDataException("Invalid original water cell.");
                var cells=group.Select(c=>new WaterCell(board.X,board.Y,c.X,c.Y,h)).ToArray();var geometry=WaterData.Geometry(cells);
                water.Add(new(board.X,board.Y,group.Key,geometry.Vertices,geometry.Indices,new(cells.Average(c=>c.Origin.X)+10,h,cells.Average(c=>c.Origin.Z)-10)));
            }
            if(!_original.WaterAt(donor.Item1,donor.Item2).SequenceEqual(current.WaterAt(board.X,board.Y)))changed.Add(key);
        }
        foreach(var old in _sections.Keys)if(!current.Sections.Any(s=>(s.X,s.Y)==old))changed.Add(old);
        var terrain=new TerrainData{Vertices=vertices.ToArray(),Indices=indices.ToArray(),Sections=sections,HeightMin=sections.Min(s=>s.HeightMin),HeightMax=sections.Max(s=>s.HeightMax)};
        var gpu=new float[terrain.VertexCount*12];
        for(int section=0;section<sections.Count;section++)for(int local=0;local<73*73;local++)
        {int vertex=sections[section].VertexStart+local;Array.Copy(terrain.Vertices,vertex*9,gpu,vertex*12,9);gpu[vertex*12+9]=(local%73+.5f)/73;gpu[vertex*12+10]=(local/73+.5f)/73;gpu[vertex*12+11]=section;}
        return new(_originalHash,SurveyorTerrainSurface.Hash(current.Encode()),terrain,gpu,boards,water,changed.OrderBy(p=>p.Item1).ThenBy(p=>p.Item2).ToArray());
    }
}
#endif
