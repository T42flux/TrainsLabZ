#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Backend;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Production file/JA intake. Uses actual configured content roots and
/// the existing managed JA/CFIL/CRC decoder; no research-artifact runtime path,
/// supplied native result, package install or VM dependency. Resource support is
/// restricted to the original S1 contract that the runtime actually implements.</summary>
public static class SurveyorEditorContent
{
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Member(string root,string relative)
    {
        relative=relative.Replace('\\','/');
        if(relative.StartsWith('/')||relative.Contains(':')||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe original archive/assembly member path.");
        string fullRoot=Path.GetFullPath(root),path=Path.GetFullPath(Path.Combine(fullRoot,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!path.StartsWith(fullRoot.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original member escapes its configured content root.");
        return path;
    }
    private static byte[] Entry(JaArchive archive,string name,string expectedSha256)
    {
        var entry=archive.Find(name)??throw new FileNotFoundException("Original editor resource entry is missing: "+name,archive.Path);
        if(entry.UncompressedSize>1024*1024||entry.StoredSize>1024*1024)throw new InvalidDataException("S1 resource entry exceeds its supported intake extent.");
        var extracted=archive.Extract(entry);
        if(!extracted.Complete||archive.Check(entry,extracted.Data)!=true||Hash(extracted.Data)!=expectedSha256)throw new InvalidDataException("Original editor resource CRC/content identity mismatch: "+name);
        return extracted.Data;
    }
    private static void NoLinkedAncestors(string path)
    {
        for(var info=new DirectoryInfo(Path.GetFullPath(path));info is not null;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Editor resource cache cannot traverse linked directories.");
    }
    private static string CacheOriginalConfig(string explicitCacheDirectory,byte[] config)
    {
        string directory=Path.GetFullPath(explicitCacheDirectory);NoLinkedAncestors(directory);Directory.CreateDirectory(directory);NoLinkedAncestors(directory);
        string path=Path.Combine(directory,Hash(config)+".chump");
        if(File.Exists(path))
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||!File.ReadAllBytes(path).AsSpan().SequenceEqual(config))throw new IOException("Existing original resource cache entry is not exact; preserve it.");
            return path;
        }
        // Content-keyed cache only. The hash is NOT a map-object/resource ID.
        // Do not replace any existing cache, content, save or original archive.
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(config);file.Flush(true);}
        if(!File.ReadAllBytes(path).AsSpan().SequenceEqual(config))throw new IOException("Original resource cache readback mismatch.");return path;
    }
    public static SurveyorS1Catalog LoadResources(string actualOriginalResourcesRoot,string convertedMapDirectory,
        IReadOnlyList<MeshData> actualLoadedMeshes,string explicitCacheDirectory)
    {
        string assemblyFile=Path.Combine(Path.GetFullPath(convertedMapDirectory),"scenery_assembly.json");
        using var assembly=JsonDocument.Parse(File.ReadAllBytes(assemblyFile));
        if(assembly.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1")throw new InvalidDataException("Unknown original scenery assembly schema.");
        if(!assembly.RootElement.GetProperty("assets").TryGetProperty("-1:31",out var asset))throw new NotSupportedException("This converted map has no admitted S1 Hilux resource assembly.");
        string relativeArchive=asset.GetProperty("archive").GetString()??throw new InvalidDataException("Missing actual original resource archive.");
        string directory=asset.GetProperty("directory").GetString()??throw new InvalidDataException("Missing actual original resource directory.");
        // LoadHilux additionally validates original config bytes, assembly shape,
        // geometry/material hashes and both real converted mesh occurrences.
        using var archive=new JaArchive(Member(actualOriginalResourcesRoot,relativeArchive));
        byte[] config=Entry(archive,directory.Replace('\\','/')+"/config.chump","db31ed88c2b66aff526dc23f4cd2d2d8e5fb34147e72fe39fe15160b2d17637c");
        _=Entry(archive,directory.Replace('\\','/')+"/hilux.im","3b0f80771232b252e2fd35a530cdd9dce945a24ea2a2d40ec6319afeda76f85a");
        string configPath=CacheOriginalConfig(explicitCacheDirectory,config);
        return new(new[]{SurveyorS1Resource.LoadHilux(configPath,assemblyFile,actualLoadedMeshes)});
    }
    /// <summary>Self-contained desktop/APK content path. Root packages the exact
    /// original config/mesh bytes once; the final player does not depend on a
    /// research directory, Downloads, another application's data or a JA install.</summary>
    public static SurveyorS1Catalog LoadPackagedResources(string actualPackagedOriginalDirectory,string convertedMapDirectory,IReadOnlyList<MeshData> actualLoadedMeshes)
    {
        string config=Member(actualPackagedOriginalDirectory,"config.chump"),mesh=Member(actualPackagedOriginalDirectory,"hilux.im");
        if(Hash(File.ReadAllBytes(config))!="db31ed88c2b66aff526dc23f4cd2d2d8e5fb34147e72fe39fe15160b2d17637c"||Hash(File.ReadAllBytes(mesh))!="3b0f80771232b252e2fd35a530cdd9dce945a24ea2a2d40ec6319afeda76f85a")throw new InvalidDataException("Packaged original S1 resource is incomplete or changed.");
        return new(new[]{SurveyorS1Resource.LoadHilux(config,Path.Combine(Path.GetFullPath(convertedMapDirectory),"scenery_assembly.json"),actualLoadedMeshes)});
    }
    public static (SurveyorNativeRoute Bundle,SurveyorNativeCatalog Catalog) LoadBundle(string actualBundleDirectory)
        => LoadBundle(actualBundleDirectory, false);
    internal static (SurveyorNativeRoute Bundle,SurveyorNativeCatalog Catalog) LoadBundle(string actualBundleDirectory,bool routeOnly98)
    {
        string root=Path.GetFullPath(actualBundleDirectory);var catalog=new SurveyorNativeCatalog();
        // Admission comes from actual original configs, not a fabricated key or
        // matching displayed title. ImportDirectory verifies all bundle members.
        catalog.Admit(File.ReadAllBytes(Member(root,"route/config.chump")));
        catalog.Admit(File.ReadAllBytes(Member(root,"session/config.chump")));
        return (SurveyorNativeRoute.ImportDirectory(root,catalog,routeOnly98),catalog);
    }
}
#endif
