using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Atomic fresh-directory envelope. Native codecs see only native/;
/// authoring is explicit port overlay data, never invented native profile bytes.
/// Failure stages are retained and existing user directories are never replaced.</summary>
public static partial class SurveyorAuthoringStore93
{
    private const string ManifestName="surveyor93.json",DocumentName="authoring.json";
    [System.Text.Json.Serialization.JsonSourceGenerationOptions(
        GenerationMode=System.Text.Json.Serialization.JsonSourceGenerationMode.Metadata,WriteIndented=true,UseStringEnumConverter=true)]
    [System.Text.Json.Serialization.JsonSerializable(typeof(Manifest))]
    private sealed partial class StoreJson98 : System.Text.Json.Serialization.JsonSerializerContext;

    private sealed record Manifest(string Schema,string AuthoringSha256,Dictionary<string,string> NativeHashes);
    private static void NoLinks(string path)
    {
        for(var info=new DirectoryInfo(Path.GetFullPath(path));info is not null;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Authoring storage cannot traverse linked directories.");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Authoring storage cannot follow linked files.");
    }
    private static string FileHash(string path)
    {NoLinks(path);using var file=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();}
    private static Dictionary<string,string> ReadNativeMembers98(string root,bool hashContent)
    {
        var hashes=new Dictionary<string,string>(StringComparer.Ordinal);long total=0;
        void Walk(string dir)
        {
            NoLinks(dir);
            foreach(var path in Directory.EnumerateFileSystemEntries(dir).OrderBy(p=>p,StringComparer.Ordinal))
            {
                NoLinks(path);if(Directory.Exists(path)){Walk(path);continue;}
                long size=new FileInfo(path).Length;total=checked(total+size);
                if(size>128*1024*1024||total>512L*1024*1024||hashes.Count>=4096)throw new InvalidDataException("Native save exceeds bounded import extent.");
                hashes.Add(Path.GetRelativePath(root,path).Replace('\\','/'),hashContent?FileHash(path):"");
            }
        }
        Walk(root);return hashes;
    }
    private static byte[] SmallFile(string path)
    {NoLinks(path);if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("Oversized authoring metadata.");return File.ReadAllBytes(path);}
    public static bool IsEnvelope(string directory)=>File.Exists(Path.Combine(directory,ManifestName));
    public static string NativeDirectory(string directory)
    {string full=Path.GetFullPath(directory);if(!IsEnvelope(full))return full;_=Open(full);return Path.Combine(full,"native");}
    public static SurveyorAuthoringDocument93 Open(string directory)
        => OpenEnvelope98(directory).Document;

    internal static SurveyorAuthoringDocument93 OpenPinned98(string directory,string? expectedManifest)
        => ReadEnvelope98(directory,hashNative:true,expectedManifest:expectedManifest).Document;

    internal static SurveyorAuthoringDocument93 PreflightRecovery98(string directory)
        => ReadEnvelope98(directory,hashNative:false).Document;

    internal static (SurveyorAuthoringDocument93 Document, string NativeDirectory) OpenEnvelope98(string directory,
        string? expectedManifest = null) => ReadEnvelope98(directory,hashNative:true,expectedManifest:expectedManifest);

    internal static (SurveyorAuthoringDocument93 Document,string NativeDirectory,Dictionary<string,byte[]> Files,Dictionary<string,string> Hashes)
        OpenDriverEnvelope04(string directory,Func<string,Dictionary<string,byte[]>> readNative,string? expectedManifest=null)
    {
        var (manifest,bytes,nativeDirectory)=ReadEnvelopeHeader04(directory,expectedManifest);
        var files=readNative(nativeDirectory);
        var hashes=files.ToDictionary(pair=>pair.Key,pair=>SurveyorAuthoring93.Hash(pair.Value),StringComparer.Ordinal);
        RequireNativeMemberHashes04(manifest,hashes,hashNative:true);
        return (SurveyorAuthoring93.Decode(bytes),nativeDirectory,files,hashes);
    }

    private static (SurveyorAuthoringDocument93 Document, string NativeDirectory) ReadEnvelope98(string directory,bool hashNative,string? expectedManifest=null)
    {
        var (manifest,bytes,nativeDirectory)=ReadEnvelopeHeader04(directory,expectedManifest);
        RequireNativeMemberHashes04(manifest,ReadNativeMembers98(nativeDirectory,hashNative),hashNative);
        return (SurveyorAuthoring93.Decode(bytes),nativeDirectory);
    }

    private static (Manifest Manifest,byte[] Authoring,string NativeDirectory) ReadEnvelopeHeader04(string directory,string? expectedManifest=null)
    {
        string full=Path.GetFullPath(directory);NoLinks(full);
        byte[] manifestBytes=SmallFile(Path.Combine(full,ManifestName));
        if(expectedManifest is not null && SurveyorAuthoring93.Hash(manifestBytes)!=expectedManifest)
            throw new InvalidDataException("The saved editor envelope manifest changed before publication.");
        var manifest=JsonSerializer.Deserialize(manifestBytes,StoreJson98.Default.Manifest)??throw new InvalidDataException("Missing editor manifest.");
        if(manifest.Schema!="trainslabz-surveyor-envelope/1"||manifest.NativeHashes is null)throw new InvalidDataException("Unknown editor envelope.");
        byte[] bytes=SmallFile(Path.Combine(full,DocumentName));if(SurveyorAuthoring93.Hash(bytes)!=manifest.AuthoringSha256)throw new InvalidDataException("Authoring checksum changed.");
        return (manifest,bytes,Path.Combine(full,"native"));
    }

    private static void RequireNativeMemberHashes04(Manifest manifest,Dictionary<string,string> actual,bool hashNative)
    {
        if(actual.Count!=manifest.NativeHashes.Count||actual.Any(p=>!manifest.NativeHashes.TryGetValue(p.Key,out var hash)||
            hashNative&&hash!=p.Value))throw new InvalidDataException("Native and authoring cohorts differ; preserve the save.");
    }
    public static string SaveNew(string destination,SurveyorAuthoring93 authoring,Action<string> exportNative,bool markSaved=true)
        => SaveNewPinned98(destination,authoring,exportNative,markSaved,out _);

    internal static string SaveNewPinned98(string destination,SurveyorAuthoring93 authoring,Action<string> exportNative,
        bool markSaved,out string manifestSha256,SurveyorDirectStockJunctionRetirement98[]? stockRetirements=null,
        SurveyorStockJunctionMove98[]? stockMoves=null)
    {
        if(authoring.PreviewActive)throw new InvalidOperationException("Apply/cancel environment preview before saving.");
        byte[] live=authoring.Encode();
        var document=SurveyorAuthoring93.Decode(live);
        // The live native OBS history owns retirement and Undo. Serialize its
        // current receipt beside the native members in the same commit.
        var retired = stockRetirements is null ? document.StockJunctionRetirements98 :
            stockRetirements.Length == 0 ? null : stockRetirements;
        var moved = stockMoves is null ? document.StockJunctionMoves98 : stockMoves.Length == 0 ? null : stockMoves;
        byte[] bytes = ReferenceEquals(retired,document.StockJunctionRetirements98) && ReferenceEquals(moved,document.StockJunctionMoves98)
            ? live : JsonSerializer.SerializeToUtf8Bytes(document with
            { StockJunctionRetirements98=retired, StockJunctionMoves98=moved },SurveyorAuthoring93.Json);
        string full=Path.GetFullPath(destination),parent=Path.GetDirectoryName(full)??throw new ArgumentException("A save parent is required.");
        NoLinks(parent);if(File.Exists(full)||Directory.Exists(full))throw new IOException("Preserve existing save: "+full);
        if(!Directory.Exists(parent))throw new DirectoryNotFoundException(parent);
        string stage=Path.Combine(parent,".surveyor93-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);NoLinks(stage);
        exportNative(Path.Combine(stage,"native"));
        void Write(string name,byte[] data)
        {using var stream=new FileStream(Path.Combine(stage,name),FileMode.CreateNew,FileAccess.Write,FileShare.None);stream.Write(data);stream.Flush(true);}
        Write(DocumentName,bytes);var manifest=new Manifest("trainslabz-surveyor-envelope/1",SurveyorAuthoring93.Hash(bytes),ReadNativeMembers98(Path.Combine(stage,"native"),hashContent:true));
        byte[] manifestBytes=JsonSerializer.SerializeToUtf8Bytes(manifest,StoreJson98.Default.Manifest);
        Write(ManifestName,manifestBytes);
        manifestSha256=SurveyorAuthoring93.Hash(manifestBytes);
        _=ReadEnvelope98(stage,hashNative:true,expectedManifest:manifestSha256);
        if(!authoring.Encode().AsSpan().SequenceEqual(live))throw new InvalidOperationException("Authoring changed while exporting native content.");
        global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(stage, full);if(markSaved)authoring.MarkSaved(live);return full;
    }
}
