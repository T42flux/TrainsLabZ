using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.SceneIntegration;

/// <summary>Scenery3-D selection/drag/rotate/history backed DIRECTLY by the
/// caller's original OBS container (e.g. NativeRoute.RouteObjects). Native
/// unknown payloads/IDs remain untouched; caller's full bundle save sees edits.
/// No fake World, alternate JSON editor state, GL or native-actor service.</summary>
public sealed class SurveyorSceneController
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorNativeRecords _objects;
    private readonly bool _session;
    private readonly SurveyorSceneryScene _scene;
    private readonly SurveyorSceneBindings _bindings;
    private readonly Func<byte,byte> _layerFlags;
    private sealed record Entry(SurveyorNativeActor Before,SurveyorNativeActor After);
    private readonly List<Entry> _undo=new(),_redo=new();
    private sealed record Drag(SurveyorSceneHit Hit,SurveyorNativeActor Before,Vector3 PlaneNormal,Vector3 Start);
    private Drag? _drag;
    public SurveyorActorKey? Selection {get;private set;}
    public bool Dragging=>_drag is not null;
    public bool CanUndo=>!Dragging&&_undo.Count>0;
    public bool CanRedo=>!Dragging&&_redo.Count>0;
    public SurveyorSceneController(SurveyorNativeRecords originalObjects,SurveyorSceneBindings bindings,SurveyorSceneryScene scene,Func<byte,byte> effectiveOriginalLayerFlags,bool session=false)
    {
        bindings.ValidateCompatiblePoseObjects(originalObjects);
        if(scene.OriginalObsSha256!=bindings.ObsSha256||scene.OriginalMappingSha256!=bindings.MappingSha256)throw new InvalidDataException("Actual Scene and original editor source cohorts differ.");
        if(bindings.Actors.Any(a=>a.Key.Session!=session))throw new InvalidDataException("Original route/session actor scope mismatch.");
        _objects=originalObjects;_bindings=bindings;_scene=scene;_layerFlags=effectiveOriginalLayerFlags;_session=session;
        var loadedPoses=bindings.Actors.Where(a=>scene.Contains(a.Key)).Select(a=>{var pose=originalObjects.ReadActor(a.Key.Id);return(a.Key,pose,effectiveOriginalLayerFlags(pose.Layer));}).ToArray();
        scene.Stage(loadedPoses).Commit();
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Surveyor input/publication must run on its owning scene thread.");}
    private SurveyorNativeActor Read(uint id)=>_objects.ReadActor(id);
    private void Editable(SurveyorNativeActor actor)
    {byte flags=_layerFlags(actor.Layer);if((flags&2)!=0||(flags&4)!=0)throw new InvalidOperationException("Original actor layer is locked or hidden.");}
    public SurveyorSceneHit? Select(SurveyorWorldRay ray)
    {Owner();if(Dragging)throw new InvalidOperationException("Finish/cancel current drag.");var hit=_scene.Pick(ray);Selection=hit?.Actor;return hit;}
    private void Publish(SurveyorNativeActor pose)
    {
        Owner();var before=Read(pose.Id);var key=new SurveyorActorKey(_session,pose.Id);
        var staged=_scene.Stage(new[]{(key,pose,_layerFlags(pose.Layer))});
        // Same-size known original pose fields only. Prevalidation/staging
        // completes before either source bytes or any Scene slot is published.
        _objects.SetActorPose(pose.Id,pose.Position,pose.YawBits,pose.Layer);
        try{staged.Commit();}
        catch{_objects.SetActorPose(before.Id,before.Position,before.YawBits,before.Layer);throw;}
    }
    private void Remember(SurveyorNativeActor before,SurveyorNativeActor after)
    {
        if(before.Position==after.Position&&before.YawBits==after.YawBits&&before.Layer==after.Layer)return;
        _undo.Add(new(before,after));if(_undo.Count>64)_undo.RemoveAt(0);_redo.Clear();
    }
    public void MoveByNativeDelta(Vector3 originalXyzDelta)
    {
        Owner();if(Dragging)throw new InvalidOperationException("Drag owns the current edit.");
        if(Selection is not {} selected)throw new InvalidOperationException("Select an original actor.");
        var before=Read(selected.Id);Editable(before);var after=Moved(before,originalXyzDelta);Publish(after);Remember(before,after);
    }
    private static SurveyorNativeActor Moved(SurveyorNativeActor original,Vector3 delta)
    {
        if(!SurveyorWorldRay.Finite(delta))throw new ArgumentException("Non-finite drag delta.");
        float x=original.Position.X+delta.X,y=original.Position.Y+delta.Y,z=original.Position.Z+delta.Z;
        if(x<0||x>=720||y<0||y>=720)throw new NotSupportedException("Cross-sector movement needs the original coordinate-normalizer/sector owner; no guessed serialization normalization.");
        return original with{Position=SurveyorNativeCoordinate.FromLocal(original.Position.SectorX,original.Position.SectorY,x,y,z)};
    }
    public void RotateYaw(float deltaRadians)
    {
        Owner();if(Dragging)throw new InvalidOperationException("Drag owns the current edit.");if(Selection is not {} selected)throw new InvalidOperationException("Select an original actor.");
        var before=Read(selected.Id);Editable(before);if(!float.IsFinite(deltaRadians))throw new ArgumentException("Non-finite yaw.");
        float yaw=BitConverter.UInt32BitsToSingle(before.YawBits)+deltaRadians;if(!float.IsFinite(yaw))throw new ArgumentException("Yaw overflow.");
        var after=before with{YawBits=BitConverter.SingleToUInt32Bits(yaw)};Publish(after);Remember(before,after);
    }
    private static Vector3? Plane(SurveyorWorldRay input,Vector3 point,Vector3 normal)
    {var ray=input.Normalized();float denominator=Vector3.Dot(ray.Direction,normal);if(MathF.Abs(denominator)<1e-7f)return null;float t=Vector3.Dot(point-ray.Origin,normal)/denominator;return t>=0?ray.Origin+ray.Direction*t:null;}
    public bool BeginDrag(SurveyorWorldRay ray,Vector3 planeNormal)
    {
        Owner();if(Dragging)throw new InvalidOperationException("Already dragging.");var hit=Select(ray);if(hit is null)return false;
        var actor=Read(hit.Actor.Id);Editable(actor);if(!SurveyorWorldRay.Finite(planeNormal)||planeNormal.LengthSquared<1e-12f)throw new ArgumentException("Invalid original-view drag plane.");
        var normal=Vector3.Normalize(planeNormal);var start=Plane(ray,hit.Position,normal);if(start is null)return false;_drag=new(hit,actor,normal,start.Value);return true;
    }
    public bool MoveDrag(SurveyorWorldRay ray)
    {
        Owner();if(_drag is not {} drag)return false;Editable(Read(drag.Before.Id));var point=Plane(ray,drag.Hit.Position,drag.PlaneNormal);if(point is null)return false;
        var delta=point.Value-drag.Start;
        // Port/asset source basis only: GL(x,y,z) -> original(x,-z,y).
        Publish(Moved(drag.Before,new(delta.X,-delta.Z,delta.Y)));return true;
    }
    public void EndDrag()
    {Owner();if(_drag is not {} drag)return;_drag=null;Remember(drag.Before,Read(drag.Before.Id));}
    public void CancelDrag()
    {Owner();if(_drag is not {} drag)return;Publish(drag.Before);_drag=null;}
    public bool Undo()
    {Owner();if(!CanUndo)return false;var e=_undo[^1];Publish(e.Before);_undo.RemoveAt(_undo.Count-1);_redo.Add(e);return true;}
    public bool Redo()
    {Owner();if(!CanRedo)return false;var e=_redo[^1];Publish(e.After);_redo.RemoveAt(_redo.Count-1);_undo.Add(e);return true;}
    public void RefreshOriginalLayers()
    {
        Owner();var poses=_bindings.Actors.Where(a=>_scene.Contains(a.Key)).Select(a=>{var actor=Read(a.Key.Id);return(a.Key,actor,_layerFlags(actor.Layer));}).ToArray();_scene.Stage(poses).Commit();
        if(Selection is {} key&&(_layerFlags(Read(key.Id).Layer)&4)!=0)Selection=null;
    }
    public byte[] EncodeOriginalObjects(){Owner();if(Dragging)throw new InvalidOperationException("Finish/cancel drag before saving.");return _objects.Encode();}
}
