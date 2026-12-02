using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend22;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

public sealed record SurveyorTerrainBrushResult(int CandidateLogicalPoints,int AdmittedLogicalPoints,int ChangedLogicalPoints,int ChangedPhysicalPeers,int SectorX,int SectorY,float East,float North,float Radius);

/// <summary>Original-GND-backed height/water tool consumer. Every successful dab
/// publishes a full CPUterrain/water/native-board snapshot. A completed stroke is
/// one exact byte-history item; cancelled strokes restore every original byte.
/// Root merges EncodeOriginalGround into its current native bundle on save.</summary>
public sealed partial class SurveyorTerrainController
{
// Add to composed-r2 SurveyorTerrainController. Existing CPUterrain journal owns
// these changes; session global journal continues to replay Domain.Terrain once.
private TrainzLab.Engine.Surveyor.Backend22.SurveyorBoardSource22? _boards20;
internal void BindBoardSource20(TrainzLab.Engine.Surveyor.Backend22.SurveyorBoardSource22 actualSource)
{Owner();_boards20=actualSource??throw new ArgumentNullException(nameof(actualSource));}
internal void ApplyBoardBytes20(SurveyorBoardEdit22 actualPrepared)
{
    Editable();if(InStroke)throw new InvalidOperationException("Finish the terrain stroke before board construction.");
    var before=_ground.Encode();var constructionBefore22=_boards20?.Capture22();
    Publish(new SurveyorNativeGround(actualPrepared.NativeGround),actualPrepared.Construction);Remember(before,constructionBefore22);
}
private byte[]? _groundOriginal20;
internal void BindOriginalGround20(byte[] actualOriginal){Owner();_groundOriginal20=(byte[])actualOriginal.Clone();}



// ROOT guarded member additions to SurveyorTerrainController. No actual source
// controller snapshot is replaced by supplied fixture/GPU-success buffers.
private TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundTextures18? _materials18;
internal void BindMaterialOwner18(TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundTextures18 actualOwner)
{Owner();_materials18=actualOwner??throw new ArgumentNullException(nameof(actualOwner));}
public void PaintAtRay18(SurveyorWorldRay actualRay,SurveyorNativeKuid actualMaterial,float radius,byte rotation)
{
    Editable();var materials=_materials18??throw new InvalidOperationException("Actual loaded ground resource owner is not bound.");materials.Require(actualMaterial);
    if(!float.IsFinite(radius)||radius<=0||radius>80)throw new ArgumentException("Use the actual original brush radius at most80.");
    var hit=_scene.Pick(actualRay)??throw new InvalidOperationException("No actual fitted terrain triangle under paint pointer.");
    var logical=new HashSet<(long X,long Y)>();
    var points=new List<(int,int,int,int)>();
    long minX=(long)Math.Floor(((double)hit.Position.X-radius)/10d);
    long maxX=(long)Math.Ceiling(((double)hit.Position.X+radius)/10d);
    long minY=(long)Math.Floor((-(double)hit.Position.Z-radius)/10d);
    long maxY=(long)Math.Ceiling((-(double)hit.Position.Z+radius)/10d);
    foreach (var section in _ground.Sections)
    {
        long left=(long)section.X*72-2, top=(long)section.Y*72-2;
        int x0=(int)Math.Clamp(minX-left,0,76), x1=(int)Math.Clamp(maxX-left+1,0,76);
        int y0=(int)Math.Clamp(minY-top,0,76), y1=(int)Math.Clamp(maxY-top+1,0,76);
        for (int y=y0;y<y1;y++)
        for (int x=x0;x<x1;x++)
        {
            long wx=left+x, wy=top+y;
            double dx=wx*10d-hit.Position.X, dy=wy*10d+hit.Position.Z;
            if (dx*dx+dy*dy>radius*radius || !logical.Add((wx,wy))) continue;
            points.Add((section.X,section.Y,x,y));
        }
    }
    if (points.Count==0) return;
    var before=_ground.Encode();
    var constructionBefore22=InStroke ? null : _boards20?.Capture22();
    var next=TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundOperations18.Paint98(_ground,points,actualMaterial,rotation);
    if (next is not null) Publish(next);
    if (!InStroke) Remember(before,constructionBefore22);
}



    private readonly int _thread=Environment.CurrentManagedThreadId;
    private SurveyorNativeGround _ground;
    private readonly SurveyorTerrainScene _scene;
    private readonly Func<bool> _editable;
    private sealed record Entry22(byte[] Before,byte[] After,SurveyorBoardCheckpoint22? BeforeConstruction,SurveyorBoardCheckpoint22? AfterConstruction);
    private readonly List<Entry22> _undo=new(),_redo=new();
    private SurveyorBoardCheckpoint22? _strokeConstruction22;
    private byte[]? _stroke;
    public bool InStroke=>_stroke is not null;
    internal byte[] SnapshotOriginalGround18(){Owner();return _ground.Encode();}
    public bool CanUndo=>!InStroke&&_undo.Count>0;
    public bool CanRedo=>!InStroke&&_redo.Count>0;
    public SurveyorTerrainController(SurveyorNativeGround source,SurveyorTerrainScene scene,Func<bool> actualOriginalLayerAllowsEdit)
    {
        _ground=new(source.Encode());_scene=scene;_editable=actualOriginalLayerAllowsEdit;
        if(SurveyorTerrainSurface.Hash(_ground.Encode())!=scene.Current.CurrentGndSha256)throw new InvalidDataException("Original GND and actual terrain preview cohorts differ.");
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Terrain source and preview edits require one owning editor thread.");}
    private void Editable(){Owner();if(!_editable())throw new InvalidOperationException("Actual original layer/context does not permit terrain editing.");}
    private void Publish(SurveyorNativeGround candidate,SurveyorBoardCheckpoint22? exactConstruction22=null)
    {
        long revision=_scene.Revision;var before=_boards20?.Capture22();
        try
        {
            var snapshot=_boards20 is not null?_boards20.Prepare(candidate,exactConstruction22):(_materials18 is null?_scene.Prepare(candidate):_scene.PrepareMaterial18(candidate,_materials18));
            _materials18?.RequireGroundCapacity98(candidate, snapshot.Terrain);
            _scene.Publish(snapshot,revision);_ground=candidate;
        }
        catch{if(before is not null)_boards20!.Restore22(_ground,before);throw;}
    }
    private void Remember(byte[] before,SurveyorBoardCheckpoint22? constructionBefore22)
    {
        byte[] after=_ground.Encode();var current=_boards20?.Capture22();
        if(before.AsSpan().SequenceEqual(after)&&constructionBefore22?.Key==current?.Key)return;
        _undo.Add(new(before,after,constructionBefore22,current));if(_undo.Count>64)_undo.RemoveAt(0);_redo.Clear();
    }
    public void BeginStroke(){Editable();if(InStroke)throw new InvalidOperationException("Terrain stroke already active.");_stroke=_ground.Encode();_strokeConstruction22=_boards20?.Capture22();}
    public void EndStroke(){Owner();if(_stroke is null)throw new InvalidOperationException("No terrain stroke.");var before=_stroke;var construction=_strokeConstruction22;_stroke=null;_strokeConstruction22=null;Remember(before,construction);}
    public void CancelStroke(){Owner();if(_stroke is null)return;Publish(new(_stroke),_strokeConstruction22);_stroke=null;_strokeConstruction22=null;}
    public SurveyorTerrainBrushResult AdjustHeight(int sx,int sy,float east,float north,float radius,float scale)
    {
        Editable();if(!float.IsFinite(east)||!float.IsFinite(north)||east<0||east>720||north<0||north>720||!float.IsFinite(radius)||radius<=0||radius>80||!float.IsFinite(scale))throw new ArgumentException("Use a finite original loaded-board request and source UIradius at most80.");
        if(!_ground.Sections.Any(s=>s.X==sx&&s.Y==sy))throw new InvalidDataException("Original brush owner board is not loaded.");
        byte[] before=_ground.Encode();var constructionBefore22=_boards20?.Capture22();var candidate=new SurveyorNativeGround(before);
        // One coordinate per logical point; padded aliases must NOT apply the
        // same weighted operation twice. The original setter follows peer rings.
        var logical=new Dictionary<(long X,long Y),(int X,int Y,int PadX,int PadY)>();
        var sections = _ground.Sections;
        var sectors = sections.Select(section => (section.X,section.Y)).ToHashSet();
        double pad = radius + 20d;
        double wx = sx * 720d + east, wy = sy * 720d + north;
        foreach (var section in sections)
        {
            int x0 = (int)Math.Clamp(Math.Floor((wx-pad)/10d)-section.X*72d+2,0,76);
            int x1 = (int)Math.Clamp(Math.Ceiling((wx+pad)/10d)-section.X*72d+3,0,76);
            int y0 = (int)Math.Clamp(Math.Floor((wy-pad)/10d)-section.Y*72d+2,0,76);
            int y1 = (int)Math.Clamp(Math.Ceiling((wy+pad)/10d)-section.Y*72d+3,0,76);
            for (int y=y0;y<y1;y++)
            for (int x=x0;x<x1;x++)
                logical.TryAdd(((long)section.X*72+x-2,(long)section.Y*72+y-2),(section.X,section.Y,x,y));
        }
        int collected=0,admitted=0,changed=0,physical=0;
        foreach(var entry in logical.OrderByDescending(p=>p.Key.Y).ThenByDescending(p=>p.Key.X))
        {
            var p=entry.Value;float dx=SurveyorTerrainKernel.Difference((p.PadX-2)*10,p.X,east,sx),dy=SurveyorTerrainKernel.Difference((p.PadY-2)*10,p.Y,north,sy);
            if(MathF.Abs(dx)>radius+10||MathF.Abs(dy)>radius+10)continue;collected++;
            var weight=SurveyorTerrainKernel.Weight(dx,dy,radius);if(weight is null)continue;admitted++;
            int ownerX=checked((int)Math.Floor(entry.Key.X/72d)),ownerY=checked((int)Math.Floor(entry.Key.Y/72d));
            if(!sectors.Contains((ownerX,ownerY)))throw new NotSupportedException("Brush crosses an unadmitted original loaded-board owner; no invented cold/edge accessor resolution.");
            uint old=_ground.VertexAt(p.X,p.Y,p.PadX,p.PadY).HeightBits,result=SurveyorTerrainKernel.Adjust(old,weight.Value,scale);
            if(result==old)continue;
            physical+=candidate.SetHeightWithPeers(p.X,p.Y,p.PadX,p.PadY,BitConverter.UInt32BitsToSingle(result));changed++;
        }
        if(changed>0)Publish(candidate);if(!InStroke)Remember(before,constructionBefore22);
        return new(collected,admitted,changed,physical,sx,sy,east,north,radius);
    }
    public SurveyorTerrainBrushResult AdjustAtRay(SurveyorWorldRay ray,float radius,float scale)
    {
        Editable();var hit=_scene.Pick(ray)??throw new InvalidOperationException("No actual terrain triangle under the pointer.");
        // build96: same kernel, one file pass (was one full re-parse per changed vertex).
        return AdjustHeightFast96(hit.SectorX,hit.SectorY,hit.Position.X-hit.SectorX*720f,-hit.Position.Z-hit.SectorY*720f,radius,scale);
    }
    public void SetWaterCell(int sx,int sy,short x,short y,float? height)
    {
        Editable();var before=_ground.Encode();var constructionBefore22=_boards20?.Capture22();var candidate=new SurveyorNativeGround(before);candidate.SetWater(sx,sy,x,y,height);
        if(!candidate.Encode().AsSpan().SequenceEqual(before))Publish(candidate);if(!InStroke)Remember(before,constructionBefore22);
    }
    public void SetWaterAtRay(SurveyorWorldRay ray,float? height)
    {
        Editable();
        var (sx,sy,x,y)=WaterCellAtRay98(ray);
        SetWaterCell(sx,sy,x,y,height);
    }
    internal float StartWaterAtRay98(SurveyorWorldRay ray,float height)
    {
        Editable();
        var (sx,sy,x,y)=WaterCellAtRay98(ray);
        // The original Add Water press adopts a wet cell's height. Subsequent
        // samples use that same brush height as the player extends its shore.
        if (_ground.WaterLookup06(sx,sy) is { } water && water.TryGetValue((x,y),out float existing))
            return existing;
        SetWaterCell(sx,sy,x,y,height);
        return height;
    }
    private (int SectorX,int SectorY,short CellX,short CellY) WaterCellAtRay98(SurveyorWorldRay ray)
    {
        var hit=_scene.Pick(ray)??throw new InvalidOperationException("No actual terrain triangle under water tool.");
        int sx=(int)MathF.Floor(hit.Position.X/720),sy=(int)MathF.Floor(-hit.Position.Z/720);
        short x=(short)MathF.Floor((hit.Position.X-sx*720f)/20),y=(short)MathF.Floor((-hit.Position.Z-sy*720f)/20);
        return (sx,sy,x,y);
    }
    public bool Undo(){Owner();if(!CanUndo)return false;var e=_undo[^1];Publish(new(e.Before),e.BeforeConstruction);_undo.RemoveAt(_undo.Count-1);_redo.Add(e);return true;}
    public bool Redo(){Owner();if(!CanRedo)return false;var e=_redo[^1];Publish(new(e.After),e.AfterConstruction);_redo.RemoveAt(_redo.Count-1);_undo.Add(e);return true;}
    public byte[] EncodeOriginalGround(){Owner();if(InStroke)throw new InvalidOperationException("Finish/cancel terrain stroke before original-format save.");return _ground.Encode();}
}
