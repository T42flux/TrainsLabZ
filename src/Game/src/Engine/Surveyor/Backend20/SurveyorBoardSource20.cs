#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend19;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend20;

/// <summary>Actual board donor provenance follows exact GND generations through
/// the existing terrain/global journal. Undo never guesses a donor from nearest
/// geometry or reuses a later generation's colour/topology provenance.</summary>
public sealed class SurveyorBoardSource20
{
    private readonly SurveyorBoardSurface20 _surface;
    private readonly byte[] _original;
    private readonly HashSet<(int,int)> _originalBoards;
    private readonly Dictionary<string,Dictionary<(int,int),(int,int)>> _generations=new(StringComparer.Ordinal);
    private Dictionary<(int,int),(int,int)> _active=new();
    private HashSet<(int,int)> _topology;
    public SurveyorBoardSource20(SurveyorNativeGround original,TerrainData actualSourceTerrain)
    {
        _original=original.Encode();_surface=new(original,actualSourceTerrain);_originalBoards=original.Sections.Select(s=>(s.X,s.Y)).ToHashSet();_topology=_originalBoards.ToHashSet();
        _generations.Add(NativeBytes.Hash(_original),new());
    }
    private Dictionary<(int,int),(int,int)> Donors(SurveyorNativeGround current)
    {
        string hash=NativeBytes.Hash(current.Encode());if(_generations.TryGetValue(hash,out var known))return new(known);
        var topology=current.Sections.Select(s=>(s.X,s.Y)).ToHashSet();
        if(!topology.SetEquals(_topology))throw new InvalidDataException("Board membership has no actual owning construction/removal generation.");return new(_active);
    }
    public SurveyorTerrainSnapshot Prepare(SurveyorNativeGround current)
    {
        var donors=Donors(current);var snapshot=_surface.Build(current,donors);_generations[NativeBytes.Hash(current.Encode())]=new(donors);
        _active=donors;_topology=current.Sections.Select(s=>(s.X,s.Y)).ToHashSet();return snapshot;
    }
    public byte[] Duplicate(SurveyorNativeGround current,int sourceX,int sourceY,int x,int y)
    {
        var donors=Donors(current);var operations=new SurveyorGroundOperations18(current.Encode());operations.DuplicateBoard(sourceX,sourceY,x,y);
        var source=(sourceX,sourceY);if(!_originalBoards.Contains(source)&&!donors.ContainsKey(source))throw new InvalidDataException("Source board has no actual original donor.");
        donors[(x,y)]=donors.TryGetValue(source,out var original)?original:source;
        byte[] bytes=operations.Encode();_= _surface.Build(new(bytes),donors);_generations[NativeBytes.Hash(bytes)]=donors;return bytes;
    }
    public byte[] Remove(SurveyorNativeGround current,int x,int y,IReadOnlyCollection<(int X,int Y)> actualReferences)
    {
        var donors=Donors(current);var operations=new SurveyorGroundOperations18(current.Encode());operations.RemoveBoard(x,y,actualReferences);donors.Remove((x,y));
        byte[] bytes=operations.Encode();_=_surface.Build(new(bytes),donors);_generations[NativeBytes.Hash(bytes)]=donors;return bytes;
    }
    public void ValidateSave(byte[] actualOriginal,byte[] current)
    {
        if(!actualOriginal.AsSpan().SequenceEqual(_original)||!_generations.ContainsKey(NativeBytes.Hash(current)))throw new InvalidDataException("Ground save is not a real owning board/terrain generation.");
        _=new SurveyorNativeGround(current);
    }
}
#endif
