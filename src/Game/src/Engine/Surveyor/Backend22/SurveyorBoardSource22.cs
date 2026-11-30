#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend22;

public sealed class SurveyorBoardCheckpoint22
{
    internal SurveyorBoardContext22 Context{get;}
    internal string GroundHash{get;}
    internal IReadOnlyDictionary<(int X,int Y),string> Mapping{get;}
    public string Key{get;}
    internal SurveyorBoardCheckpoint22(SurveyorBoardContext22 context,string ground,IReadOnlyDictionary<(int,int),string> map)
    {Context=context;GroundHash=ground;Mapping=new System.Collections.ObjectModel.ReadOnlyDictionary<(int,int),string>(new Dictionary<(int,int),string>(map));Key=SurveyorBoardConstruction22.StateKey(context,ground,Mapping);}
}
public sealed record SurveyorBoardEdit22(byte[] NativeGround,SurveyorBoardCheckpoint22 Construction);

/// <summary>Real native board edits plus actual donor dependency ownership.
/// Checkpoints include provenance, not just GND hashes: two identical native
/// boards can have DIFFERENT genuine source colours/topology. Cold import occurs
/// BEFORE any initial terrain surface construction.</summary>
public sealed partial class SurveyorBoardSource22
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorBoardContext22 _context;
    private readonly string _baselineGroundHash;
    private readonly Dictionary<string,SurveyorBoardConstruction22.Donor> _donors=new(StringComparer.Ordinal);
    private readonly Dictionary<(int X,int Y),string> _original=new();
    private SurveyorBoardCheckpoint22 _active;
    public long Revision{get;private set;}
    public string StateKey22=>_active.Key;
    public SurveyorBoardSource22(string actualCanonicalContext,byte[] actualOriginalTrk,SurveyorNativeGround actualOriginalGround,TerrainData actualOriginalTerrain,IReadOnlyDictionary<string,byte[]> currentNativeFiles,byte[]? actualCompanion,string? verifiedPackagedOriginalNativeFingerprint)
        : this(actualCanonicalContext,actualOriginalTrk,actualOriginalGround,actualOriginalTerrain,
            currentNativeFiles,actualCompanion,verifiedPackagedOriginalNativeFingerprint,out _) { }

    internal SurveyorBoardSource22(string actualCanonicalContext,byte[] actualOriginalTrk,SurveyorNativeGround actualOriginalGround,
        TerrainData actualOriginalTerrain,IReadOnlyDictionary<string,byte[]> currentNativeFiles,byte[]? actualCompanion,
        string? verifiedPackagedOriginalNativeFingerprint,out SurveyorTerrainSnapshot initialSurface)
        : this(actualCanonicalContext,actualOriginalTrk,actualOriginalGround,actualOriginalTerrain,
            currentNativeFiles,actualCompanion,verifiedPackagedOriginalNativeFingerprint,out initialSurface,out _) { }

    internal SurveyorBoardSource22(string actualCanonicalContext,byte[] actualOriginalTrk,SurveyorNativeGround actualOriginalGround,
        TerrainData actualOriginalTerrain,IReadOnlyDictionary<string,byte[]> currentNativeFiles,byte[]? actualCompanion,
        string? verifiedPackagedOriginalNativeFingerprint,out SurveyorTerrainSnapshot initialSurface,
        out SurveyorTerrainSurface originalSurface)
    {
        _context=new(actualCanonicalContext,SurveyorBoardConstruction22.Hash(actualOriginalTrk),SurveyorBoardConstruction22.Hash(actualOriginalGround.Encode()),SurveyorTerrainSurface.TerrainHash(actualOriginalTerrain));
        originalSurface=new SurveyorTerrainSurface(actualOriginalGround,actualOriginalTerrain,_context.OriginalGndSha256,_context.OriginalTerrainSha256);
        foreach(var section in actualOriginalTerrain.Sections)
        {
            float[] vertices=actualOriginalTerrain.Vertices.AsSpan(section.VertexStart*9,section.VertexCount*9).ToArray();
            uint[] indices=actualOriginalTerrain.Indices.AsSpan(section.IndexStart,72*72*6).ToArray();
            for(int i=0;i<indices.Length;i++){if(indices[i]<section.VertexStart||indices[i]>=section.VertexStart+section.VertexCount)throw new InvalidDataException("Actual donor triangles cross source section ownership.");indices[i]-=(uint)section.VertexStart;}
            var heights=Enumerable.Range(0,76*76).Select(n=>actualOriginalGround.HeightBitsAt97f11(section.H,section.V,n%76,n/76)).ToArray();
            var donor=new SurveyorBoardConstruction22.Donor(section.H,section.V,section.WorldX,section.WorldY,vertices,indices,heights,actualOriginalGround.WaterAt(section.H,section.V).ToArray());
            string id=donor.Id;_donors.Add(id,donor);_original.Add((section.H,section.V),id);
        }
        var native=SurveyorBoardConstruction22.NativeFiles(currentNativeFiles);var current=new SurveyorNativeGround(native["route/mapfile.gnd"]);_baselineGroundHash=SurveyorBoardConstruction22.Hash(current.Encode());
        if(actualCompanion is not null)
        {
            var doc = SurveyorBoardConstruction22.Decode(actualCompanion, native, _donors);
            if (doc.Context != _context)
                throw new InvalidDataException("Saved donor construction belongs to another actual canonical source context.");
            _active=new(_context,_baselineGroundHash,doc.Mapping);
        }
        else
        {
            // This is identity binding for a PROVEN byte-exact original bundle,
            // not donor inference for an edited file with coincident native bytes.
            if(verifiedPackagedOriginalNativeFingerprint is null||SurveyorBoardConstruction22.NativeFingerprint(native)!=verifiedPackagedOriginalNativeFingerprint||_baselineGroundHash!=_context.OriginalGndSha256)throw new InvalidDataException("Construction provenance is absent and this native bundle is not the verified packaged original. No donor fallback is permitted.");
            _active=new(_context,_baselineGroundHash,current.Sections.ToDictionary(s=>(s.X,s.Y),s=>_original.TryGetValue((s.X,s.Y),out var id)?id:throw new InvalidDataException("Original board has no actual original donor.")));
        }
        initialSurface=Build(current,_active);
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Board construction source requires its owning editor thread.");}

    internal SurveyorBoardConstruction22 DecodeReopen97f11(byte[] companion, IReadOnlyDictionary<string, byte[]> files)
    {
        Owner();
        var decoded = SurveyorBoardConstruction22.Decode(companion, files, _donors);
        if (decoded.Context != _context)
            throw new InvalidDataException("Saved donor construction belongs to another actual canonical source context.");
        return decoded;
    }

    internal void ValidateReopen97f11(SurveyorBoardConstruction22 doc,
        SurveyorNativeGround ground, SurveyorTerrainSnapshot live)
    {
        Owner();
        if (doc.Context != _context)
            throw new InvalidDataException("Saved donor construction belongs to another actual canonical source context.");
        var checkpoint = new SurveyorBoardCheckpoint22(_context, SurveyorBoardConstruction22.Hash(ground.Encode()), doc.Mapping);
        Validate(ground, checkpoint);
        if (_active.Key != checkpoint.Key || live.CurrentGndSha256 != checkpoint.GroundHash)
            _ = Build(ground, checkpoint);
    }
    public SurveyorBoardCheckpoint22 Capture22(){Owner();return new(_context,_active.GroundHash,_active.Mapping);}
    private void Validate(SurveyorNativeGround ground,SurveyorBoardCheckpoint22 state)
    {
        if(state.Context!=_context||state.GroundHash!=SurveyorBoardConstruction22.Hash(ground.Encode())||ground.Sections.Count>SurveyorBoardConstruction22.MaxBoards||ground.Sections.Any(s=>s.X<short.MinValue||s.X>short.MaxValue||s.Y<short.MinValue||s.Y>short.MaxValue)||!state.Mapping.Keys.ToHashSet().SetEquals(ground.Sections.Select(s=>(s.X,s.Y)))||state.Mapping.Values.Any(id=>!_donors.ContainsKey(id)))throw new InvalidDataException("Native ground and actual construction checkpoint differ.");
    }
    public SurveyorTerrainSnapshot Prepare(SurveyorNativeGround ground,SurveyorBoardCheckpoint22? exactConstruction=null)
    {
        Owner();var state=exactConstruction;
        if(state is null)
        {
            if(!_active.Mapping.Keys.ToHashSet().SetEquals(ground.Sections.Select(s=>(s.X,s.Y))))throw new InvalidDataException("Board membership changed without an actual construction checkpoint.");
            state=new(_context,SurveyorBoardConstruction22.Hash(ground.Encode()),_active.Mapping);
        }
        Validate(ground,state);var snapshot=Build(ground,state);if(_active.Key!=state.Key)Revision++;_active=new(_context,state.GroundHash,state.Mapping);return snapshot;
    }
    public void Restore22(SurveyorNativeGround ground,SurveyorBoardCheckpoint22 exactState){Owner();Validate(ground,exactState);if(_active.Key!=exactState.Key)Revision++;_active=new(_context,exactState.GroundHash,exactState.Mapping);}
    public SurveyorBoardEdit22 Duplicate(SurveyorNativeGround ground,int sourceX,int sourceY,int x,int y)
    {
        Owner();Validate(ground,_active);var operations=new SurveyorGroundOperations18(ground.Encode());operations.DuplicateBoard(sourceX,sourceY,x,y);
        if(!_active.Mapping.TryGetValue((sourceX,sourceY),out var donor))throw new InvalidDataException("Copied source board has no actual generation provenance.");
        var map=new Dictionary<(int,int),string>(_active.Mapping){{(x,y),donor}};byte[] result=operations.Encode();var state=new SurveyorBoardCheckpoint22(_context,SurveyorBoardConstruction22.Hash(result),map);_=Build(new(result),state);return new(result,state);
    }
    public SurveyorBoardEdit22 Remove(SurveyorNativeGround ground,int x,int y,IReadOnlyCollection<(int X,int Y)> actualReferences)
    {
        Owner();Validate(ground,_active);var operations=new SurveyorGroundOperations18(ground.Encode());operations.RemoveBoard(x,y,actualReferences);
        var map=new Dictionary<(int,int),string>(_active.Mapping);map.Remove((x,y));byte[] result=operations.Encode();var state=new SurveyorBoardCheckpoint22(_context,SurveyorBoardConstruction22.Hash(result),map);_=Build(new(result),state);return new(result,state);
    }
    public void ValidateSave(byte[] actualLoadedBaseline,byte[] current)
    {Owner();if(SurveyorBoardConstruction22.Hash(actualLoadedBaseline)!=_baselineGroundHash)throw new InvalidDataException("Ground save baseline is not the actually imported bundle.");Validate(new(current),_active);}
    public SurveyorBoardSave22 CaptureSave22(IReadOnlyDictionary<string,byte[]> actualCurrentNativeFiles)
    {Owner();var native=SurveyorBoardConstruction22.NativeFiles(actualCurrentNativeFiles);Validate(new(native["route/mapfile.gnd"]),_active);var doc=SurveyorBoardConstruction22.Create(_context,_donors,_active.Mapping,native);return new(this,Capture22(),doc.Encode(),SurveyorBoardConstruction22.NativeFingerprint(native));}
    internal SurveyorBoardSave22 CaptureMinimapSave98(byte[] sourceGround, IReadOnlyDictionary<string,byte[]> output)
    {
        Owner();
        Validate(new(sourceGround),_active);
        var doc=SurveyorBoardConstruction22.Create(_context,_donors,_active.Mapping,output);
        return new(this,Capture22(),doc.Encode(),SurveyorBoardConstruction22.NativeFingerprint(output),doc.GndHash);
    }
    internal void AssertSave22(SurveyorBoardCheckpoint22 state,string nativeHash,IReadOnlyDictionary<string,byte[]> current,string? derivedGroundHash)
    {
        Owner();
        if(state.Key!=_active.Key||nativeHash!=SurveyorBoardConstruction22.NativeFingerprint(current))
            throw new InvalidOperationException("Actual board construction/native source changed after save preparation.");
        var expected=derivedGroundHash is null ? state : new SurveyorBoardCheckpoint22(_context,derivedGroundHash,state.Mapping);
        Validate(new(current["route/mapfile.gnd"]),expected);
    }
    // build96: replaced by the cached per-board builder in SurveyorBoardSource22.Fast96.cs (identical output).
    private SurveyorTerrainSnapshot BuildSlow22(SurveyorNativeGround ground,SurveyorBoardCheckpoint22 state)
    {
        Validate(ground,state);var vertices=new List<float>();var indices=new List<uint>();var sections=new List<SectionInfo>();var boards=new Dictionary<uint,NativeTerrainBoard>();var water=new List<SurveyorTerrainWaterPacket>();
        foreach(var section in ground.Sections)
        {
            var donor=_donors[state.Mapping[(section.X,section.Y)]];int start=vertices.Count/9,indexStart=indices.Count;float low=float.PositiveInfinity,high=float.NegativeInfinity;
            var heights=Enumerable.Range(0,76*76).Select(n=>BitConverter.UInt32BitsToSingle(ground.VertexAt(section.X,section.Y,n%76,n/76).HeightBits)).ToArray();if(heights.Any(h=>!float.IsFinite(h)))throw new InvalidDataException("Nonfinite current native board.");
            for(int i=0;i<donor.Vertices.Length;i+=9)
            {
                float[] v=donor.Vertices.AsSpan(i,9).ToArray();int x=(int)MathF.Round((v[0]-donor.X*720f)/10)+2,y=(int)MathF.Round((-v[2]-donor.Y*720f)/10)+2;
                v[0]+=(section.X-donor.X)*720f;v[2]-=(section.Y-donor.Y)*720f;v[1]=heights[y*76+x];bool dirty=false;
                foreach(var (dx,dy) in new[]{(-1,0),(1,0),(0,-1),(0,1)})if(ground.VertexAt(section.X,section.Y,x+dx,y+dy).HeightBits!=donor.Heights[(y+dy)*76+x+dx])dirty=true;
                if(dirty){var normal=Vector3.Normalize(new Vector3(heights[y*76+x-1]-heights[y*76+x+1],20,heights[(y+1)*76+x]-heights[(y-1)*76+x]));v[3]=normal.X;v[4]=normal.Y;v[5]=normal.Z;}
                vertices.AddRange(v);low=MathF.Min(low,v[1]);high=MathF.Max(high,v[1]);
            }
            foreach(uint index in donor.Indices)indices.Add(checked((uint)start+index));
            sections.Add(new(){H=section.X,V=section.Y,WorldX=donor.WorldX+(section.X-donor.X)*720f,WorldY=donor.WorldY+(section.Y-donor.Y)*720f,VertexStart=start,VertexCount=73*73,IndexStart=indexStart,HeightMin=low,HeightMax=high});
            boards.Add((uint)(ushort)(short)section.X|((uint)(ushort)(short)section.Y<<16),new(heights));
            foreach(var group in ground.WaterAt(section.X,section.Y).GroupBy(c=>c.HeightBits))
            {
                float h=BitConverter.UInt32BitsToSingle(group.Key);if(!float.IsFinite(h)||group.Any(c=>c.X<0||c.X>=36||c.Y<0||c.Y>=36))throw new InvalidDataException("Invalid native board water.");
                var cells=group.Select(c=>new WaterCell(section.X,section.Y,c.X,c.Y,h)).ToArray();var geometry=WaterData.Geometry(cells);water.Add(new(section.X,section.Y,group.Key,geometry.Vertices,geometry.Indices,new(cells.Average(c=>c.Origin.X)+10,h,cells.Average(c=>c.Origin.Z)-10)));
            }
        }
        if(sections.Count==0)throw new InvalidDataException("No current native board.");var terrain=new TerrainData{Vertices=vertices.ToArray(),Indices=indices.ToArray(),Sections=sections,HeightMin=sections.Min(s=>s.HeightMin),HeightMax=sections.Max(s=>s.HeightMax)};
        var gpu=new float[terrain.VertexCount*12];for(int s=0;s<sections.Count;s++)for(int i=0;i<73*73;i++){int vertex=sections[s].VertexStart+i,at=vertex*9;Array.Copy(terrain.Vertices,at,gpu,vertex*12,9);float x=(terrain.Vertices[at]-sections[s].H*720f)/10,y=(-terrain.Vertices[at+2]-sections[s].V*720f)/10;gpu[vertex*12+9]=(x+.5f)/73;gpu[vertex*12+10]=(y+.5f)/73;gpu[vertex*12+11]=s;}
        return new(_context.OriginalGndSha256,state.GroundHash,terrain,gpu,boards,water,ground.Sections.Select(s=>(s.X,s.Y)).ToArray());
    }
}

public sealed class SurveyorBoardSave22
{
    private readonly SurveyorBoardSource22 _owner;private readonly SurveyorBoardCheckpoint22 _state;private readonly byte[] _bytes;private readonly string _nativeHash;
    private readonly string? _derivedGroundHash98;
    internal SurveyorBoardSave22(SurveyorBoardSource22 owner,SurveyorBoardCheckpoint22 state,byte[] bytes,string nativeHash,string? derivedGroundHash=null)
    {_owner=owner;_state=state;_bytes=bytes;_nativeHash=nativeHash;_derivedGroundHash98=derivedGroundHash;}
    public byte[] Encode(){return (byte[])_bytes.Clone();}
    internal bool MatchesEncodedBytes98(ReadOnlySpan<byte> submitted) => submitted.SequenceEqual(_bytes);
    public void VerifyCurrent(IReadOnlyDictionary<string,byte[]> actualNativeFiles)=>_owner.AssertSave22(_state,_nativeHash,SurveyorBoardConstruction22.NativeFiles(actualNativeFiles),_derivedGroundHash98);
    internal void VerifyNativePlan98(IReadOnlyDictionary<string,byte[]> nativePlan)
        => _owner.AssertSave22(_state,_nativeHash,nativePlan,_derivedGroundHash98);
    public void VerifyReadback(IReadOnlyDictionary<string,byte[]> actualHandoff)
    {if(!actualHandoff.TryGetValue(SurveyorBoardConstruction22.RelativeFile,out var bytes)||!bytes.AsSpan().SequenceEqual(_bytes))throw new IOException("Actual construction dependency was not published byte-exactly with the native bundle.");_=SurveyorBoardConstruction22.Decode(bytes,SurveyorBoardConstruction22.NativeFiles(actualHandoff));}
}
#endif
