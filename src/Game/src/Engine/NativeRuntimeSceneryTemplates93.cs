using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed class NativeRuntimeSceneryTemplates93
{
    private readonly Dictionary<SurveyorNativeKuid,SurveyorS1Resource> templates=new();
    public NativeRuntimeSceneryTemplates93(NativeDomainBundle93 source,SceneAssets original,string resourceRoot,string assemblyPath,string soundCataloguePath,IReadOnlyDictionary<string,string> authenticatedPins)
    {
        var keys=source.Obs.Added.Select(k=>source.Obs.Actors[k]).Where(a=>a.Tag==0x6d4f424a).Select(a=>a.Resource).Distinct().ToArray();if(keys.Length==0)return;
        byte[] Read(string path)
        {
            path=Path.GetFullPath(path);byte[] data=File.ReadAllBytes(path);
            if(!authenticatedPins.TryGetValue(path,out var hash)||!NativeDomainBytes93.Hash(data).Equals(hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Native resource template is not an authenticated original package member: "+path);
            return data;
        }
        string Safe(string relative)
        {
            relative=relative.Replace('\\','/');if(relative.StartsWith('/')||relative.Contains(':')||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe original native resource path.");return Path.Combine(resourceRoot,relative.Replace('/',Path.DirectorySeparatorChar));
        }
        using var assembly=JsonDocument.Parse(Read(assemblyPath));using var sound=JsonDocument.Parse(Read(soundCataloguePath));
        if(assembly.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1"||sound.RootElement.GetProperty("schema").GetString()!="original-placed-sound-scripts/1")throw new InvalidDataException("Original scenery/sound resource schemas differ.");
#if TRAINZLAB_SURVEYOR_90S1
        var installedAnimation = InstalledAnimatedScenery98.Resolve(original);
#endif
        foreach(var key in keys)
        {
#if TRAINZLAB_SURVEYOR_90S1
            if (installedAnimation.TryGetValue(key, out var animated))
            {
                templates.Add(key, animated);
                continue;
            }
#endif
            if (original.LocalAddons98.Scenery.TryGetValue(key, out var local98) &&
                SurveyorGlobalPalette97f10.Resource(local98, original.Meshes) is { } localResource98)
            {
                templates.Add(key, localResource98);
                continue;
            }
            // build97: resources that already have an original here (JBOm or compact sbom) borrow its drawing.
            bool borrowed97=source.Obs.OriginalActors.Values.Any(a=>a.Tag is 0x6d4f424a or 0x6d6f6273&&a.Resource==key);
            try{
            string kuid=NativeDomainBytes93.Kuid(key);if(!assembly.RootElement.GetProperty("assets").TryGetProperty(kuid,out var row))
            {
                // build97-fix10: placed from the Surveyor's global Objects list (another map's asset, same mesh catalog)
                if(SurveyorGlobalPalette97f10.TryGet(key,out var global97f10)&&SurveyorGlobalPalette97f10.BuiltInResource98(global97f10, original.Meshes, original.LocalAddons98.BuiltInMeshCount98) is{} drawn97f10){templates.Add(key,drawn97f10);continue;}
#if TRAINZLAB_SURVEYOR_90S1
                if (MissingSceneryOccurrence98.IsOrdinary(0x6d4f424a, key)) continue;
#endif
                throw new InvalidDataException("Current native simple actor resource is absent from original assembly: "+key);
            }
            string dir=row.GetProperty("directory").GetString()!;byte[] config=Read(Safe(dir+"/config.chump"));var meshes=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            foreach(var mesh in row.GetProperty("meshes").EnumerateArray()){string name=mesh.GetProperty("file").GetString()!;if(!meshes.ContainsKey(name))meshes.Add(name,Read(Safe(dir+"/"+name)));}
            JsonElement? soundAsset=sound.RootElement.GetProperty("assets").TryGetProperty(kuid,out var s)?s.Clone():null;
            templates.Add(key,SurveyorS1Resource.FromEditedDriver93(key,config,row,original.Meshes,meshes,soundAsset));
            }
            catch(Exception error)when(!borrowed97&&(error is NotSupportedException or InvalidDataException or IOException)&&SurveyorGlobalPalette97f10.TryGet(key,out var g97f10)&&SurveyorGlobalPalette97f10.BuiltInResource98(g97f10, original.Meshes, original.LocalAddons98.BuiltInMeshCount98) is{} d97f10&&templates.TryAdd(key,d97f10))
            {
                // build97-fix10: the editor placed it from its day meshes; the Driver draws it the same way.
            }
            catch(Exception error)when(borrowed97&&(error is NotSupportedException or InvalidDataException or IOException))
            {
                // Existing advanced actors retain their original complete
                // occurrence/lifecycle owner; they are transported, not rebuilt.
            }
        }
    }
    public bool TryResolve(SurveyorNativeKuid key,out SurveyorS1Resource resource)=>templates.TryGetValue(key,out resource!);
    public NativeSceneryTemplateSet93 CaptureSet()=>new(templates.Values);
}
