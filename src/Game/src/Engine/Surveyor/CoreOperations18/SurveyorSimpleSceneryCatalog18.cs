#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Backend;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

/// <summary>Real original-config/static-mesh intake across the loaded map's
/// simple JBOm population. Advanced/script/animated classes remain separately
/// identified, not replaced with a Hilux resource or a successful empty catalog.</summary>
public static class SurveyorSimpleSceneryCatalog18
{
    public sealed record Unsupported(SurveyorNativeKuid Key,string Reason);
    public sealed record Result(SurveyorS1Catalog Catalog,IReadOnlyList<Unsupported> UnsupportedResources);
    private static string Safe(string root,string relative)
    {
        relative=relative.Replace('\\','/');if(relative.StartsWith('/')||relative.Contains(':')||relative.Split('/').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Unsafe source resource member.");
        return Path.Combine(Path.GetFullPath(root),relative.Replace('/',Path.DirectorySeparatorChar));
    }
    public static Result LoadPackaged(string originalResourceRoot,string originalAssemblyFile,
        SurveyorNativeRecords actualRouteObjects,SurveyorNativeRecords actualSessionObjects,IReadOnlyList<MeshData> actualMeshes)
    {
        return Load(originalAssemblyFile,actualRouteObjects,actualSessionObjects,actualMeshes,(archive,directory,name)=>File.ReadAllBytes(Safe(originalResourceRoot,directory+"/"+name)));
    }
    public static Result LoadPackagedDormantEditor26(string originalResourceRoot,string originalAssemblyFile,
        SurveyorNativeRecords actualRouteObjects,SurveyorNativeRecords actualSessionObjects,IReadOnlyList<MeshData> actualMeshes,
        TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDormantSceneryScope26 owningEditor,SurveyorWideInputs97? wide97=null)
    {
        return LoadVerifiedPackagedDormantEditor98(originalResourceRoot,originalAssemblyFile,actualRouteObjects,
            actualSessionObjects,actualMeshes,owningEditor,wide97,null);
    }
    internal static Result LoadVerifiedPackagedDormantEditor98(string originalResourceRoot,string originalAssemblyFile,
        SurveyorNativeRecords actualRouteObjects,SurveyorNativeRecords actualSessionObjects,IReadOnlyList<MeshData> actualMeshes,
        TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDormantSceneryScope26 owningEditor,SurveyorWideInputs97? wide97,
        IReadOnlyDictionary<string,byte[]>? verifiedResources98)
    {
        ArgumentNullException.ThrowIfNull(owningEditor);owningEditor.RequireActive();
        int verifiedReads98 = 0, looseReads98 = 0;
        long start98 = System.Diagnostics.Stopwatch.GetTimestamp();
        byte[] Read(string archive, string directory, string name)
        {
            string path = Safe(originalResourceRoot,directory+"/"+name);
            if (verifiedResources98 is not null && verifiedResources98.TryGetValue(path, out var bytes))
            {
                verifiedReads98++;
                return bytes;
            }
            looseReads98++;
            return File.ReadAllBytes(path);
        }
        try
        {
            return Load(originalAssemblyFile,actualRouteObjects,actualSessionObjects,actualMeshes,Read,owningEditor,wide97);
        }
        finally
        {
            if (verifiedResources98 is not null)
                Console.WriteLine($"loading: Surveyor palette construction: {System.Diagnostics.Stopwatch.GetElapsedTime(start98).TotalMilliseconds:F1} ms; {verifiedReads98} verified reads, {looseReads98} loose read attempts");
        }
    }
    public static Result LoadArchives(string actualOriginalRoot,string originalAssemblyFile,
        SurveyorNativeRecords actualRouteObjects,SurveyorNativeRecords actualSessionObjects,IReadOnlyList<MeshData> actualMeshes)
    {
        var opened=new Dictionary<string,JaArchive>(StringComparer.OrdinalIgnoreCase);
        try
        {
            byte[] Read(string path,string directory,string name)
            {
                if(!opened.TryGetValue(path,out var archive)){archive=new(Safe(actualOriginalRoot,path));opened.Add(path,archive);}
                string member=directory.Replace('\\','/')+"/"+name.Replace('\\','/');
                var entry=archive.Find(member)??throw new FileNotFoundException("Original scenery source member missing: "+member,path);
                if(entry.StoredSize>32*1024*1024||entry.UncompressedSize>32*1024*1024)throw new InvalidDataException("Source scenery member exceeds supported intake size.");
                var extracted=archive.Extract(entry);if(!extracted.Complete||archive.Check(entry,extracted.Data)!=true)throw new InvalidDataException("Original scenery source CRC/extent failed: "+member);return extracted.Data;
            }
            return Load(originalAssemblyFile,actualRouteObjects,actualSessionObjects,actualMeshes,Read);
        }
        finally{foreach(var archive in opened.Values)archive.Dispose();}
    }
    private static Result Load(string originalAssemblyFile,SurveyorNativeRecords route,SurveyorNativeRecords session,
        IReadOnlyList<MeshData> meshes,Func<string,string,string,byte[]> actualRead,
        TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDormantSceneryScope26? dormant26=null,SurveyorWideInputs97? wide97=null)
    {
        using var document=JsonDocument.Parse(File.ReadAllBytes(originalAssemblyFile));
        if(document.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1")throw new InvalidDataException("Unknown original scenery assembly schema.");
        var assets=document.RootElement.GetProperty("assets");var result=new List<SurveyorS1Resource>();var unsupported=new List<Unsupported>();
        // Full native record keys/version bits are the authority, not guessed
        // versions reconstructed from a name or a shortened displayed KUID.
        foreach(var key in route.Records.Concat(session.Records).Where(r=>r.Tag==0x6d4f424a).Select(r=>r.Asset).Distinct())
        {
            // Both all-one KUID words are the original null-resource
            // marker. Keep its OBS record without listing it as a resource.
            if (key.IsNullResource97f11) continue;
            string rawKey=$"{unchecked((int)key.PackedUser)}:{key.Content}";
            if(!assets.TryGetProperty(rawKey,out var asset)){unsupported.Add(new(key,"No exact original assembly/key join."));continue;}
            try
            {
                string archive=asset.GetProperty("archive").GetString()??throw new InvalidDataException("Missing original source archive.");
                string directory=asset.GetProperty("directory").GetString()??throw new InvalidDataException("Missing original source directory.");
                byte[] config=actualRead(archive,directory,"config.chump");var parsed=new SurveyorNativeConfig(config);
                if(parsed.ReadText("kind")!="scenery")throw new NotSupportedException("Asset is not an original simple scenery definition.");
                bool dormantKnown26=dormant26 is not null&&dormant26.Allows(key);
                if(!dormantKnown26)TrainzLab.Engine.Surveyor.Backend24.SurveyorStaticResourceAdmission24.RequireMeshOnly(parsed,asset);
                if(asset.GetProperty("meshTable").ValueKind!=JsonValueKind.Null||asset.GetProperty("nightMode").GetString()!="none"||asset.GetProperty("attachmentEntries").GetArrayLength()!=0||asset.GetProperty("onDemand").GetArrayLength()!=0)throw new NotSupportedException("Mesh-table/attachment/night lifecycle needs its own actual owner.");
                foreach(var field in parsed.Fields)
                    if(field.Name is "script" or "class" or "snapgrid" or "snapmode" or "rotate-yz" or "attached-track" or "animation-loop-speed")throw new NotSupportedException("Authored advanced scenery field requires its native/current contract: "+field.Name);
                var files=asset.GetProperty("meshes").EnumerateArray().Select(r=>r.GetProperty("file").GetString()??throw new InvalidDataException("Missing original mesh filename.")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if(files.Length==0)throw new NotSupportedException("No actual source mesh occurrences.");
                var originals=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach(string file in files)originals.Add(file,actualRead(archive,directory,file));
                // The factory validates actual original identity/config, every
                // assembly occurrence and exact live converted geometry hashes.
                result.Add(dormantKnown26
                    ?SurveyorS1Resource.FromOriginalDormantEditor26(key,config,asset,meshes,originals,dormant26!)
                    :SurveyorS1Resource.FromOriginalSimple18(key,config,asset,meshes,originals));
            }
            catch(Exception error)when(error is NotSupportedException||wide97 is not null&&(error is InvalidDataException||error is IOException||error is KeyNotFoundException)){unsupported.Add(new(key,error.Message));}
        }
        if(wide97 is not null)
        {
            // build97: every plain scenery object of the route, not only the few mesh-only ones (an empty palette still opens).
            var claimed97=new HashSet<uint>();var templates97=new List<SurveyorTracksideTemplate97>();result=SurveyorWideCatalog97.Extend(result,route,session,assets,wide97,meshes,actualRead,unsupported,claimed97,templates97);
            var catalog97=new SurveyorS1Catalog(result);catalog97.SetRoute97(claimed97,NativeBytes.Hash(route.Encode()),wide97.SceneRouteIds);catalog97.SetTrackside97(templates97,wide97.SceneSessionIds);
            catalog97.SetNamedScenery98(wide97.LocalSceneryNames98);
            SurveyorWideCatalog97.BindOriginalScenery98(catalog97, claimed97, wide97, meshes);
            return new(catalog97,unsupported.AsReadOnly());
        }
        if(result.Count==0)throw new InvalidDataException("No actual simple scenery resource was admitted; editor catalog is not ready.");
        return new(new(result),unsupported.AsReadOnly());
    }
}
#endif
