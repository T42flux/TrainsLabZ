#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed record SurveyorJunctionFrame28(bool Session,uint Id,SurveyorNativeKuid Asset,SurveyorNativeCoordinate Position,uint YawBits,byte Layer,uint Handle,uint DistanceBits,bool Forward,string NativeRecordSha256);
public sealed record SurveyorProtectedJunction28(bool Session,uint Id,SurveyorNativeKuid Asset,byte Layer,uint Handle,uint DistanceBits,bool Forward,bool HasPrimaryWindow,uint InnerRangeBits,uint OuterRangeBits,byte Policy,byte SecondaryPolicy,string NativeRecordSha256);

public sealed partial class SurveyorJunctionResource27
{
    internal bool TryFactoryFrame28(byte[] row,bool session,out SurveyorJunctionFrame28 frame)
    {
        RequireActive();frame=null!;
        // This is constructor proof, NOT an asset-wide mojo/script/radius waiver.
        // A noncanonical original remains protected with its complete native bytes.
        try{ValidateCreated(row);}catch(Exception e)when(e is InvalidDataException or NotSupportedException or ArgumentException){return false;}
        var wire=SurveyorJunctionWire25.Read(row);var p=wire.MapObjectPrefix;
        if(session?p[38]<128||p[38]>=192:p[38]>=64)return false;
        frame=new(session,wire.Id,new(wire.Content,wire.PackedUser),SurveyorNativeCoordinate.Read(p,10),NativeBytes.U32(p,26),p[38],wire.Handle,wire.DistanceBits,wire.Forward,NativeBytes.Hash(row));return true;
    }
    internal SurveyorJunctionFrame28 RequireFactoryFrame28(byte[] row,bool session)
    {if(!TryFactoryFrame28(row,session,out var frame))throw new NotSupportedException("Native bOnj lacks this exact resource/constructor/radius/policy owner.");return frame;}
}

/// <summary>Cold native source proof plus exact original Scene occurrence joins.
/// Does not impersonate a script registry, start sound or reinterpret bOnj as JBOm.</summary>
internal sealed class SurveyorJunctionRecovery28
{
    private readonly object _assets;private readonly SurveyorJunctionResource27 _resource;
    private readonly SurveyorS1Source _route,_session;
    private readonly Dictionary<uint,(int Offset,string Wire)> _soundRows=new();
    private readonly HashSet<int> _sceneClaims=new();
    private bool _retired;
    internal SurveyorJunctionRecovery28(object actualAssets,SurveyorJunctionResource27 resource,SurveyorS1Source route,SurveyorS1Source session)
    {_assets=actualAssets;_resource=resource;_route=route;_session=session;route.BindJunctionFactory27(resource,false);session.BindJunctionFactory27(resource,true);}
    internal void RequireActive(){if(_retired)throw new ObjectDisposedException(nameof(SurveyorJunctionRecovery28));_resource.RequireActive();}
    internal void RequireAssets(object? assets){RequireActive();if(!ReferenceEquals(assets,_assets))throw new InvalidOperationException("Foreign Scene assets in junction recovery.");}
    internal IReadOnlyDictionary<int,int> SceneClaims28(object actualAssets,SurveyorSceneBindings bindings,byte[] actualSceneObs,IReadOnlyList<int> placementMeshes)
    {
        RequireAssets(actualAssets);if(bindings.ObsSha256!=NativeBytes.Hash(actualSceneObs))throw new InvalidDataException("Cold junction Scene/OBS metadata identity mismatch.");
        var original=new SurveyorNativeRecords(actualSceneObs,0,9);var rows=original.Records.ToDictionary(r=>r.Id);var result=new Dictionary<int,int>();
        var canonical=_route.FactoryJunctions28(false).ToDictionary(r=>r.Id);
        foreach(var binding in bindings.LayerOccurrences26.Where(b=>!b.Key.Session&&b.Tag==0x6a6e4f62&&canonical.ContainsKey(b.Key.Id)))
        {
            if(!rows.TryGetValue(binding.Key.Id,out var row)||row.Tag!=binding.Tag||row.Asset!=binding.Asset)throw new InvalidDataException("Cold junction occurrence has foreign native identity.");
            var raw=actualSceneObs.AsSpan(row.Offset,20+row.PayloadLength).ToArray();
            var sceneFrame=_resource.RequireFactoryFrame28(raw,false);
            if(sceneFrame.Id!=binding.Key.Id||sceneFrame.Asset!=canonical[sceneFrame.Id].Asset)throw new InvalidDataException("Cold junction is not the original Scene resource constructor.");
            foreach(int index in binding.PlacementIndices)
            {
                if(index<0||index>=placementMeshes.Count||!_resource.Modes.Any(m=>m.MeshId==placementMeshes[index])||!result.TryAdd(index,placementMeshes[index]))throw new InvalidDataException("Cold junction mode/occurrence join is missing, duplicate or foreign.");
                _sceneClaims.Add(index);
            }
            if(binding.PlacementIndices.Length==0)throw new InvalidDataException("Rendered cold junction has no original occurrence coverage.");
            _soundRows.Add(row.Id,(row.Offset+4,$"{unchecked((int)row.Asset.PackedUser)}:{row.Asset.Content}"));
        }
        return result;
    }
    internal bool ReplacesSoundRow28(JsonElement row)
    {
        RequireActive();uint id=row.GetProperty("recordId").GetUInt32();if(!_soundRows.TryGetValue(id,out var proof))return false;
        if(row.GetProperty("recordOffset").GetInt32()!=proof.Offset||row.GetProperty("tag").GetString()!="bOnj"||row.GetProperty("kuid").GetString()!=proof.Wire)throw new InvalidDataException("Recovered junction sound row has a foreign source identity.");return true;
    }
    internal IReadOnlyList<SurveyorJunctionFrame28> Current28()
    {RequireActive();return _route.FactoryJunctions28(false).Concat(_session.FactoryJunctions28(true)).ToArray();}
    internal IReadOnlyList<SurveyorProtectedJunction28> Protected28()
    {RequireActive();return _route.ProtectedJunctions28(false).Concat(_session.ProtectedJunctions28(true)).ToArray();}
    internal void Retire(){_resource.RequireActive();_retired=true;}
}
#endif
