using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.LayerIntegration;

public enum SurveyorLayerOperation { Rename,RawFlags,Lock,Visibility,RouteVisibilityOverride }
public sealed record SurveyorLayerSnapshot(byte[] RouteBytes,byte[] SessionBytes,IReadOnlyList<SurveyorLayerRow> Route,IReadOnlyList<SurveyorLayerRow> Session);
public sealed record SurveyorLayerIntent(SurveyorLayerOperation Operation,byte Slot,uint? OriginalFlagsArgument,byte[]? OriginalNameBytes);

/// <summary>ROOT actual intern/layer registry/populated membership/spatial/
/// resource receiver. Preparing may stage work; Commit must publish actual
/// effects or fail, Cancel must restore its owned staged/partial state. A mock
/// success is not original native publication or native type9history.</summary>
public interface ISurveyorLayerPreparedPublication
{
    void Commit();
    void Cancel();
}
public interface ISurveyorLayerPublication
{
    ISurveyorLayerPreparedPublication Prepare(SurveyorLayerSnapshot before,SurveyorLayerSnapshot after,bool replay,SurveyorLayerIntent? originalIntent);
}

/// <summary>Existing-layer original bytes/APIsemantics +exact managed history.
/// Actual publication and UIname/layer permissions remain explicit ROOT owners.
/// No native stable object ID/intern handle/history frame is invented.</summary>
public sealed class SurveyorLayerController
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private SurveyorLayerDocument _document;
    private readonly Func<SurveyorLayerOperation,byte,byte[]?,bool> _permission;
    private readonly ISurveyorLayerPublication _publication;
    private sealed record History(SurveyorLayerSnapshot Before,SurveyorLayerSnapshot After,SurveyorLayerIntent Intent);
    private readonly List<History> _undo=new(),_redo=new();
    public long Revision {get;private set;}
    public bool CanUndo=>_undo.Count>0;
    public bool CanRedo=>_redo.Count>0;
    public SurveyorLayerController(SurveyorLayerDocument original,Func<SurveyorLayerOperation,byte,byte[]?,bool> actualUiPermission,ISurveyorLayerPublication actualPublication)
    {_document=new(original.Encode(1),original.Encode(2));_permission=actualUiPermission??throw new ArgumentNullException(nameof(actualUiPermission));_publication=actualPublication??throw new ArgumentNullException(nameof(actualPublication));}
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Original layer edits/publication require owning editor thread.");}
    private static SurveyorLayerSnapshot Snapshot(SurveyorLayerDocument d)=>new(d.Encode(1),d.Encode(2),d.Rows(1),d.Rows(2));
    private void Publish(SurveyorLayerDocument candidate,bool replay,SurveyorLayerIntent? intent)
    {
        var copiedIntent=intent is null?null:intent with{OriginalNameBytes=intent.OriginalNameBytes is null?null:(byte[])intent.OriginalNameBytes.Clone()};
        var stage=_publication.Prepare(Snapshot(_document),Snapshot(candidate),replay,copiedIntent)??throw new InvalidOperationException("Actual original layer publication owner returned no stage.");
        try{stage.Commit();}catch(Exception commitError){try{stage.Cancel();}catch(Exception cancelError){throw new AggregateException("Actual layer publication and rollback both failed; preserve both failures.",commitError,cancelError);}throw;}_document=candidate;Revision++;
    }
    private bool Edit(SurveyorLayerOperation operation,byte slot,byte[]? name,Func<SurveyorLayerDocument,bool> change,uint? originalFlagsArgument=null)
    {
        Owner();if(!_permission(operation,slot,name is null?null:(byte[])name.Clone()))throw new InvalidOperationException("Actual original UI/layer owner rejects this operation.");
        var candidate=new SurveyorLayerDocument(_document.Encode(1),_document.Encode(2));var before=Snapshot(_document);bool record=change(candidate);
        if(!record)return false;var intent=new SurveyorLayerIntent(operation,slot,originalFlagsArgument,name is null?null:(byte[])name.Clone());Publish(candidate,false,intent);_undo.Add(new(before,Snapshot(_document),intent));if(_undo.Count>64)_undo.RemoveAt(0);_redo.Clear();return true;
    }
    public bool Rename(byte slot,byte[] exactOriginalName)
    {var bytes=(byte[])exactOriginalName.Clone();return Edit(SurveyorLayerOperation.Rename,slot,bytes,d=>d.Rename(slot,bytes));}
    public bool SetRawFlags(byte slot,uint argument)=>Edit(SurveyorLayerOperation.RawFlags,slot,null,d=>d.SetRawFlags(slot,argument),argument);
    public bool SetLocked(byte slot,bool locked)=>Edit(SurveyorLayerOperation.Lock,slot,null,d=>{if(!d.TryRow(slot,out var row))return false;byte old=row!.Flags;return d.SetRawFlags(slot,locked?(uint)(old|2):(uint)(old&~2));});
    public bool SetVisible(byte slot,bool visible,bool routeVisibilityInSessionScope)=>Edit(SurveyorLayerOperation.Visibility,slot,null,d=>
    {
        if(slot<64&&routeVisibilityInSessionScope)return d.SetExistingRouteVisibilityOverride(slot,!visible);
        if(!d.TryRow(slot,out var row))return false;byte old=row!.Flags;return d.SetRawFlags(slot,visible?(uint)(old&~4):(uint)(old|4));
    });
    public bool SetRouteVisibilityOverride(byte routeSlot,bool hidden)=>Edit(SurveyorLayerOperation.RouteVisibilityOverride,routeSlot,null,d=>d.SetExistingRouteVisibilityOverride(routeSlot,hidden));
    public byte EffectiveFlags(byte slot){Owner();return _document.EffectiveFlags(slot);}
    public byte[] EncodeOriginal(int bank){Owner();return _document.Encode(bank);}
    public bool Undo(){Owner();if(!CanUndo)return false;var h=_undo[^1];Publish(new(h.Before.RouteBytes,h.Before.SessionBytes),true,h.Intent);_undo.RemoveAt(_undo.Count-1);_redo.Add(h);return true;}
    public bool Redo(){Owner();if(!CanRedo)return false;var h=_redo[^1];Publish(new(h.After.RouteBytes,h.After.SessionBytes),true,h.Intent);_redo.RemoveAt(_redo.Count-1);_undo.Add(h);return true;}
}
