using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.SceneIntegration;

/// <summary>Root's real Scene construction/desktop handoff context. Holds the
/// SAME original OBS object supplied by a native route bundle, so root's full
/// original-format export observes edits without copying to a second editor.
/// Does not create Scene/World/GL, install assets, or infer a resource mapping.</summary>
public sealed class SurveyorSceneSource
{
    private readonly SurveyorNativeRecords _objects;
    private readonly SurveyorNativeLayers _routeLayers;
    private readonly SurveyorNativeLayers? _sessionLayers;
    private readonly bool _session;
    private readonly SurveyorActorKey[]? _scope;
    public SurveyorSceneBindings Bindings {get;}
    /// <summary>Original builtin asset configs may encode 'kuid' as a scalar
    /// content ID (kind1), NOT saved-route kind13. Require the already admitted
    /// original archive-directory/resource key; never invent user/version from
    /// the scalar. Only the observed builtin user-1 case is supported here.</summary>
    public static void ValidateOriginalAssetIdentity(SurveyorNativeConfig config,SurveyorNativeKuid admittedOriginalDirectoryKey)
    {
        var key=config.Fields.Single(f=>f.Name=="kuid");
        if(key.Kind==13)
        {if(config.ReadKuid("kuid")!=admittedOriginalDirectoryKey)throw new InvalidDataException("Original asset config and resource directory KUID disagree.");return;}
        if(key.Kind==1&&key.Value.Length==4&&admittedOriginalDirectoryKey.PackedUser==uint.MaxValue&&System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(key.Value)==admittedOriginalDirectoryKey.Content)return;
        throw new NotSupportedException("Original scalar/typed asset KUID needs its explicit admitted directory context; unsupported type/user is not guessed.");
    }
    public SurveyorSceneSource(SurveyorNativeRecords originalObjects,byte[] sourceMapping,string originalObsSha256,string sourceMappingSha256,SurveyorNativeLayers routeLayers,SurveyorNativeLayers? sessionLayers=null,bool session=false,IEnumerable<uint>? explicitActorIds=null,byte[]? originalGeometryObs=null)
    {
        if(routeLayers.Bank!=1||(sessionLayers is not null&&sessionLayers.Bank!=2))throw new InvalidDataException("Original layer banks do not match source route/session scope.");
        _objects=originalObjects;_routeLayers=routeLayers;_sessionLayers=sessionLayers;_session=session;
        Bindings=new(originalGeometryObs??originalObjects.Encode(),sourceMapping,originalObsSha256,sourceMappingSha256,session);
        Bindings.ValidateCompatiblePoseObjects(originalObjects);
        _scope=explicitActorIds?.Select(id=>new SurveyorActorKey(session,id)).ToArray();
    }
    public byte EffectiveLayerFlags(byte originalSlot)
    {
        if(originalSlot<64)
        {
            var row=_routeLayers.Layers.SingleOrDefault(l=>l.Slot==originalSlot)??throw new InvalidDataException("Missing ORIGINAL route layer slot "+originalSlot);
            var overwrite=_sessionLayers?.Overrides.SingleOrDefault(o=>o.Slot==originalSlot);
            // Original bank2version2 stores/applies ONLY route visibility0x04,
            // retaining other route flags including original lock0x02.
            return overwrite is null?row.Flags:(byte)((row.Flags&~4)|(overwrite.Flags&4));
        }
        if(originalSlot>=128&&originalSlot<192)
            return _sessionLayers?.Layers.SingleOrDefault(l=>l.Slot==originalSlot)?.Flags??throw new InvalidDataException("Missing ORIGINAL session layer slot "+originalSlot);
        throw new InvalidDataException("Actor references invalid ORIGINAL layer slot "+originalSlot);
    }
    /// <summary>Call on actual Scene-construction thread. Supply this context's
    /// EffectiveLayerFlags delegate to Scene's proposed optional ctor parameter.</summary>
    public SurveyorSceneryScene CreateSceneConsumer()=>new(Bindings,_scope);
    /// <summary>After root awaits construction AND explicitly adopts publication
    /// ownership, create controller on actual desktop/window owning thread.</summary>
    public SurveyorSceneController CreateController(SurveyorSceneryScene actualSceneConsumer)
    {
        if(Bindings.Actors.Any(a=>(_scope is null||_scope.Contains(a.Key))&&!actualSceneConsumer.Contains(a.Key)))throw new InvalidDataException("Loaded Scene does not contain source editor actor cohort.");
        return new(_objects,Bindings,actualSceneConsumer,EffectiveLayerFlags,_session);
    }
}
