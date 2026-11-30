using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Owning-editor capability for two original sound-bearing ordinary
/// resources. Preserves their complete configs but activates NO script/voice.
/// Never used by Driver admission or as a mesh-only lifecycle waiver.</summary>
public sealed class SurveyorDormantSceneryScope26 : IDisposable
{
    private readonly object _assets;
    private readonly Func<bool> _actualEditorExclusive;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private bool _retired;
    private readonly Dictionary<SurveyorNativeKuid,byte[]> _configs=new();
    private readonly HashSet<SurveyorNativeKuid> _verified=new();
    internal SurveyorDormantSceneryScope26(object actualAssets,Func<bool> actualEditorExclusive)
    {_assets=actualAssets??throw new ArgumentNullException(nameof(actualAssets));_actualEditorExclusive=actualEditorExclusive??throw new ArgumentNullException(nameof(actualEditorExclusive));RequireActive();}
    internal void RequireActive()
    {
        if(_retired)throw new ObjectDisposedException(nameof(SurveyorDormantSceneryScope26));
        if(Environment.CurrentManagedThreadId!=_thread||!_actualEditorExclusive())throw new InvalidOperationException("Dormant resource needs its actual exclusive editor owner; Driver activation is not authorized.");
    }
    internal void RequireAssets(object? actualAssets){RequireActive();if(!ReferenceEquals(_assets,actualAssets))throw new InvalidOperationException("Foreign editor asset cohort.");}
    internal bool Allows(SurveyorNativeKuid key)=>key.PackedUser==uint.MaxValue&&key.Content is 31 or 37;
    internal bool HasAdmittedWire(string wire)
    {RequireActive();return _verified.Any(k=>$"{unchecked((int)k.PackedUser)}:{k.Content}"==wire);}
    internal void RequireOriginal(SurveyorNativeKuid key,byte[] config,JsonElement assembly,IReadOnlyDictionary<string,byte[]> originals)
    {
        RequireActive();if(!Allows(key))throw new NotSupportedException("No dormant lifecycle contract for this full original resource key.");
        string expected=key.Content==31?"db31ed88c2b66aff526dc23f4cd2d2d8e5fb34147e72fe39fe15160b2d17637c":"f2f6dc95505ce97b78a088270475e7bf5828b664577e748ea4066d2df38f99d6";
        if(NativeBytes.Hash(config)!=expected)throw new InvalidDataException("Original dormant resource config identity differs.");
        var parsed=new SurveyorNativeConfig(config);
        if(parsed.ReadText("kind")!="scenery"||!parsed.Fields.Any(f=>f.Name=="soundscript"))throw new InvalidDataException("Original dormant sound definition is absent.");
        string directory=key.Content==31?"hash-1F/kuid _1 31":"hash-25/kuid _1 37",file=key.Content==31?"hilux.im":"jetta.im";
        if(assembly.GetProperty("directory").GetString()!=directory||assembly.GetProperty("archive").GetString()?.Replace('\\','/')!="builtin/mobile-1.ja"||
            assembly.GetProperty("meshTable").ValueKind!=JsonValueKind.Null||assembly.GetProperty("nightMode").GetString()!="none"||assembly.GetProperty("attachmentEntries").GetArrayLength()!=0||assembly.GetProperty("onDemand").GetArrayLength()!=0)
            throw new NotSupportedException("Dormant resource has no advanced/attachment/night/on-demand contract.");
        string rawHash=key.Content==31?"3b0f80771232b252e2fd35a530cdd9dce945a24ea2a2d40ec6319afeda76f85a":"f7e2e8c7c0facd1057ee8c09a0149cea43e960cd4e56b2357e75aa295503b642";
        if(originals.Count!=1||!originals.TryGetValue(file,out var bytes)||NativeBytes.Hash(bytes)!=rawHash)throw new InvalidDataException("Original dormant native mesh identity differs.");
        _configs[key]=(byte[])config.Clone();
    }
    internal void RequireGeometry(SurveyorNativeKuid key,IEnumerable<string> actualGeometryHashes)
    {
        RequireActive();if(!_configs.ContainsKey(key))throw new InvalidOperationException("Dormant config/native mesh was not verified.");
        string[] expected=key.Content==31?new[]{"cc0a17573f76291a6e62e833a00aa5b0a1a3e80596153efe4ff2632dfa37188a","bbd94c4d8923a9445b40a9f989951411a22eae04e389cb9ec7fdea344e59af09"}:
            new[]{"4793ce00644a717db641df1d94c060b45ea9568eab009fead3cddf3113cb74b6"};
        if(!expected.Order(StringComparer.Ordinal).SequenceEqual(actualGeometryHashes.Order(StringComparer.Ordinal)))throw new InvalidDataException("Actual dormant converted geometry/material identity differs.");
        _verified.Add(key);
    }
    internal byte[] OriginalConfig(SurveyorNativeKuid key)
    {RequireActive();if(!_verified.Contains(key))throw new InvalidOperationException("Resource is not fully verified.");return (byte[])_configs[key].Clone();}
    public void Dispose(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Retire dormant resources on owning thread.");_retired=true;_verified.Clear();_configs.Clear();}
}
