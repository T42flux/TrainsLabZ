#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend24;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed partial class SurveyorS1Resource
{
    /// <summary>Normal cold Driver resource broker. No editor-exclusive grant is
    /// fabricated. The normal sound owner consumes the exact joined config;
    /// all other advanced lifecycle contracts retain their existing admission.</summary>
    public static SurveyorS1Resource FromEditedDriver93(SurveyorNativeKuid key,byte[] config,JsonElement assembly,IReadOnlyList<MeshData> meshes,IReadOnlyDictionary<string,byte[]> nativeMeshes,JsonElement? actualSoundAsset)
    {
        var typed=new SurveyorNativeConfig(config);
        void RequireRuntimeOwners()
        {
            var missing=SurveyorStaticResourceAdmission24.MissingOwners(typed).Where(m=>m.Field!="soundscript").ToArray();
            if(missing.Length!=0)throw new NotSupportedException("Current ordinary scenery needs actual additional native owners: "+string.Join(",",missing.Select(m=>m.Field)));
            if(assembly.GetProperty("meshTable").ValueKind!=JsonValueKind.Null||assembly.GetProperty("nightMode").GetString()!="none"||assembly.GetProperty("attachmentEntries").GetArrayLength()!=0||assembly.GetProperty("onDemand").GetArrayLength()!=0)throw new NotSupportedException("Current ordinary scenery needs its actual advanced assembly lifecycle broker.");
            if(typed.Fields.Any(f=>f.Name=="soundscript"))
            {
                if(actualSoundAsset is not{}sound||sound.GetProperty("kind").GetString()!="scenery"||sound.GetProperty("configSource").GetProperty("sha256").GetString()!=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(config)).ToLowerInvariant()||sound.GetProperty("missingSamples").GetArrayLength()!=0)throw new InvalidDataException("Current scenery SoundScript has no exact normal-runtime source/sample owner.");
            }
        }
        return FromOriginalSimpleCore26(key,config,assembly,meshes,nativeMeshes,RequireRuntimeOwners);
    }
}
#endif
