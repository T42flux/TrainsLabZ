using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public enum SurveyorS1Tool {Select,Add,Move,Rotate,Delete}
public sealed record SurveyorS1Control(string Id,string Label,float X,float Y,float Width,float Height,bool Enabled,bool Selected)
{public bool Contains(float x,float y)=>x>=X&&y>=Y&&x<X+Width&&y<Y+Height;}

/// <summary>S1 desktop actions over the real source and owning-context Scene
/// publisher. Root routes real window rays and actual fitted-terrain hit results;
/// this class does not substitute a plane/pick sphere or the GUID prototype.
/// Layout is a desktop adapter, not original raster/input parity.</summary>
public sealed class SurveyorS1Desktop
{
    private readonly SurveyorS1Source _source;private readonly SurveyorS1ScenePublisher _publisher;
    private readonly SurveyorS1Catalog _catalog;private readonly Func<byte,byte> _flags;
    private readonly Dictionary<string,Action> _actions=new(StringComparer.Ordinal);
    private bool _pointer;
    public uint? Selection {get;private set;}
    public SurveyorNativeKuid? Asset {get;private set;}
    public byte ActiveLayer {get;private set;}
    public SurveyorS1Tool Tool {get;private set;}
    public string Search {get;set;}="";
    public event Action? SaveRequested;
    public event Action? ExitRequested;
    public IReadOnlyList<SurveyorS1Resource> Palette=>_catalog.Palette.Where(r=>r.Name.Contains(Search,StringComparison.OrdinalIgnoreCase)||r.Key.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase)).ToArray();
    public SurveyorS1Desktop(SurveyorS1Source source,SurveyorS1ScenePublisher publisher,SurveyorS1Catalog catalog,byte activeLayer)
    {if(!ReferenceEquals(publisher.Source,source)||!ReferenceEquals(source.Catalog,catalog))throw new InvalidOperationException("Desktop source/catalog/Scene owners differ.");_source=source;_publisher=publisher;_catalog=catalog;_flags=publisher.LayerFlags;SetActiveLayer(activeLayer);}
    private void Editable(byte layer){if((_flags(layer)&6)!=0)throw new InvalidOperationException("Original layer is hidden/locked.");}
    public void SetActiveLayer(byte layer){Cancel();Editable(layer);ActiveLayer=layer;}
    public void SelectAsset(SurveyorNativeKuid key){Cancel();_=_catalog.Resolve(key);Asset=key;Tool=SurveyorS1Tool.Add;}
    public void SetTool(SurveyorS1Tool tool){Cancel();Tool=tool;}
    private void Publish(){_publisher.Publish();if(Selection is {} id&&!_source.Snapshot().Records.Any(r=>r.Id==id))Selection=null;}
    public bool PointerDown(Vector3 origin,Vector3 direction,SurveyorNativeCoordinate? actualTerrainHit)
    {
        if(_pointer)throw new InvalidOperationException("An editor pointer stroke is already open.");
        if(Tool==SurveyorS1Tool.Add)
        {
            if(actualTerrainHit is not {} position||Asset is not {} key)return false;
            Editable(ActiveLayer);Selection=_source.Create(key,position,0,ActiveLayer);Publish();return true;
        }
        Selection=_source.SceneData.Pick(origin,direction,_flags);
        if(Selection is not {} id)return false;Editable(_source.Actor(id).Layer);
        if(Tool==SurveyorS1Tool.Delete){_source.Delete(id);Publish();return true;}
        if(Tool is SurveyorS1Tool.Move or SurveyorS1Tool.Rotate){_source.BeginStroke();_pointer=true;}
        return true;
    }
    public void Preview(SurveyorNativeCoordinate? actualTerrainHit,uint? requestedYawBits=null)
    {
        if(!_pointer||Selection is not {} id)throw new InvalidOperationException("No active S1 pointer stroke.");
        var actor=_source.Actor(id);Editable(actor.Layer);
        if(Tool==SurveyorS1Tool.Move&&actualTerrainHit is {} position)_source.SetPose(id,position);
        else if(Tool==SurveyorS1Tool.Rotate&&requestedYawBits is {} yaw)_source.SetPose(id,actor.Position,yaw);
        else return;
        Publish();
    }
    public void PointerUp(){if(!_pointer)return;_source.EndStroke();_pointer=false;}
    public void Cancel(){if(!_pointer)return;_source.CancelStroke();_pointer=false;Publish();}
    public void Undo(){Cancel();_source.Undo();Publish();}
    public void Redo(){Cancel();_source.Redo();Publish();}
    public uint DuplicateAt(SurveyorNativeCoordinate actualTerrainHit)
    {Cancel();uint id=Selection??throw new InvalidOperationException("Select an actor first.");Editable(_source.Actor(id).Layer);Editable(ActiveLayer);Selection=_source.Duplicate(id,actualTerrainHit,ActiveLayer);Publish();return Selection.Value;}
    public void MoveSelectionToLayer(byte layer)
    {Cancel();uint id=Selection??throw new InvalidOperationException("Select an actor first.");Editable(_source.Actor(id).Layer);Editable(layer);_source.SetPose(id,_source.Actor(id).Position,layer:layer);Publish();}
    public IReadOnlyList<SurveyorS1Control> Layout(float width,float height)
    {
        _actions.Clear();if(!float.IsFinite(width)||!float.IsFinite(height)||width<1||height<1)return Array.Empty<SurveyorS1Control>();
        float scale=MathF.Min(width/1258,height/600),left=width-240*scale;var rows=new List<SurveyorS1Control>();
        void Button(string id,string label,float x,float y,float w,Action action,bool enabled=true,bool selected=false)
        {rows.Add(new(id,label,x*scale,y*scale,w*scale,30*scale,enabled,selected));if(enabled)_actions.Add(id,action);}
        Button("s1-exit","Exit",8,4,80,()=>{Cancel();ExitRequested?.Invoke();});
        Button("s1-undo","Undo",100,4,80,Undo,_source.CanUndo);Button("s1-redo","Redo",188,4,80,Redo,_source.CanRedo);
        Button("s1-save","Save",276,4,80,()=>{_= _source.Encode();SaveRequested?.Invoke();},!_source.StrokeOpen);
        int row=0;foreach(var tool in Enum.GetValues<SurveyorS1Tool>())
        {var captured=tool;Button("s1-tool-"+tool,tool.ToString(),left/scale,44+row++*34,230,()=>SetTool(captured),true,Tool==tool);}
        row=0;foreach(var asset in Palette)
        {var captured=asset;Button("s1-asset-"+asset.Key,asset.Name,left/scale,240+row++*34,230,()=>SelectAsset(captured.Key),true,Asset==asset.Key);}
        return rows.AsReadOnly();
    }
    public bool Activate(string id){if(!_actions.TryGetValue(id,out var action))return false;action();return true;}
}
