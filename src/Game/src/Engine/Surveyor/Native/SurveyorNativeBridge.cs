using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeChange(string RelativeFile,string BeforeSha256,string AfterSha256);

/// <summary>ROOT integration boundary only. Implement on the owning desktop
/// Scene/World thread; decode/validate source identities/resources first. No
/// implementation here fakes native graph, resource, renderer or actor services.</summary>
public interface ISurveyorNativeSceneBridge
{
    void ValidateImport(SurveyorNativeRoute route,IReadOnlyList<SurveyorNativeKuid> missingResources);
    void BeginEdit(IReadOnlyList<SurveyorNativeChange> changes);
    void ApplyActorPose(uint originalActorId,SurveyorNativeActor actor,bool session);
    void ApplyTrackPoint(uint originalPointId,SurveyorNativeKnot knot);
    void RebuildGroundSection(int originalSectorX,int originalSectorY,SurveyorNativeGround originalGround);
    void CommitEdit();
    void CancelEdit();
}

/// <summary>Source-native byte snapshots for undo/redo, isolated from the first
/// handoff's GUID/JSON editor model. Does not invoke the bridge automatically.</summary>
public sealed class SurveyorNativeWorkspace
{
    private readonly SurveyorNativeCatalog _catalog;
    private SurveyorNativeRoute _route;
    private readonly List<(string Label,IReadOnlyDictionary<string,byte[]> Before,IReadOnlyDictionary<string,byte[]> After)> _undo=new(),_redo=new();
    public SurveyorNativeRoute Route=>_route;
    public bool CanUndo=>_undo.Count>0;
    public bool CanRedo=>_redo.Count>0;
    public SurveyorNativeWorkspace(SurveyorNativeRoute route,SurveyorNativeCatalog catalog){_catalog=catalog;_route=new(route.EncodeFiles(),catalog);}
    public IReadOnlyList<SurveyorNativeChange> Edit(string label,Action<SurveyorNativeRoute> edit)
    {
        var before=_route.EncodeFiles();
        try{edit(_route);var after=_route.EncodeFiles();_route=new(after,_catalog);
            var changes=after.Where(p=>!p.Value.AsSpan().SequenceEqual(before[p.Key])).Select(p=>new SurveyorNativeChange(p.Key,NativeBytes.Hash(before[p.Key]),NativeBytes.Hash(p.Value))).ToArray();
            if(changes.Length>0){_undo.Add((label,before,after));if(_undo.Count>64)_undo.RemoveAt(0);_redo.Clear();}return changes;
        }
        catch{_route=new(before,_catalog);throw;}
    }
    public bool Undo(){if(!CanUndo)return false;var h=_undo[^1];_undo.RemoveAt(_undo.Count-1);_route=new(h.Before,_catalog);_redo.Add(h);return true;}
    public bool Redo(){if(!CanRedo)return false;var h=_redo[^1];_redo.RemoveAt(_redo.Count-1);_route=new(h.After,_catalog);_undo.Add(h);return true;}
}
